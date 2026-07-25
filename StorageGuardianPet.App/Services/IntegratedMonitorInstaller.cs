// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.Services;

public sealed record MonitorInstallResult(bool Success, bool Cancelled, string Message);

/// <summary>
/// 把内嵌监控服务部署到主目录 Runtime\Monitor。普通启动只负责发起 UAC，
/// 服务文件、数据库和日志全部保留在便携版主目录中。
/// </summary>
public sealed class IntegratedMonitorInstaller
{
    public const string InstallArgument = "--install-monitor-service";
    private const string ServiceName = "StorageGuardianPetMonitor";
    private const string EmbeddedResourceName = "StorageGuardianPet.Embedded.MonitorService";
    private const string ExpectedVersion = "0.12.0";

    public static string InstalledServicePath => CurrentLayout.MonitorServicePath;

    private static PortableStorageLayout CurrentLayout =>
        PortableStorageLayout.FromApplicationDirectory(AppContext.BaseDirectory);

    public async Task<MonitorInstallResult> EnsureInstalledAsync(
        CancellationToken cancellationToken = default)
    {
        var client = new MonitorPipeClient();
        var snapshot = await client.GetSnapshotAsync(
            TimeSpan.FromMilliseconds(450),
            cancellationToken);

        if (snapshot.IsMonitoring && IsExpectedVersionInstalled())
        {
            return new MonitorInstallResult(true, false, "监控组件已运行");
        }

        // 登录 Windows 时服务可能仍处于启动阶段，先短暂等待，避免不必要的 UAC。
        if (IsExpectedVersionInstalled())
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await Task.Delay(500, cancellationToken);
                snapshot = await client.GetSnapshotAsync(TimeSpan.FromMilliseconds(700), cancellationToken);
                if (snapshot.IsMonitoring)
                {
                    return new MonitorInstallResult(true, false, "监控组件已运行");
                }
            }
        }

        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return new MonitorInstallResult(false, false, "无法获取当前程序路径");
        }

        try
        {
            var startInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add(InstallArgument);

            using var installer = Process.Start(startInfo);
            if (installer is null)
            {
                return new MonitorInstallResult(false, false, "无法启动监控组件安装进程");
            }

            await installer.WaitForExitAsync(cancellationToken);
            if (installer.ExitCode != 0)
            {
                return new MonitorInstallResult(
                    false,
                    false,
                    $"监控组件配置失败（错误码 {installer.ExitCode}）");
            }
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return new MonitorInstallResult(false, true, "已取消权限确认，监控数据暂不可用");
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return new MonitorInstallResult(false, false, "无法配置监控组件：" + exception.Message);
        }

        var deadline = DateTimeOffset.Now.AddSeconds(15);
        while (DateTimeOffset.Now < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            snapshot = await client.GetSnapshotAsync(TimeSpan.FromMilliseconds(700), cancellationToken);
            if (snapshot.IsMonitoring)
            {
                return new MonitorInstallResult(true, false, "监控组件已自动安装并启动");
            }

            await Task.Delay(500, cancellationToken);
        }

        return new MonitorInstallResult(false, false, "监控组件已经安装，但启动通信超时");
    }

    public static int InstallFromEmbeddedResource()
    {
        try
        {
            var layout = CurrentLayout;
            layout.EnsureDirectories();
            var destination = InstalledServicePath;
            var directory = Path.GetDirectoryName(destination)
                ?? throw new InvalidOperationException("监控组件目录无效");
            Directory.CreateDirectory(directory);

            var temporaryPath = destination + ".new";
            using (var resource = Assembly.GetExecutingAssembly()
                       .GetManifestResourceStream(EmbeddedResourceName)
                   ?? throw new InvalidOperationException("程序内未找到监控组件资源"))
            using (var output = new FileStream(
                       temporaryPath,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None))
            {
                resource.CopyTo(output);
                output.Flush(flushToDisk: true);
            }

            StopAndDeleteExistingService();
            var legacyMachineDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "StorageGuardianPet");
            var migration = PortableStorageMigrator.MigrateMachineData(
                layout,
                legacyMachineDirectory);
            RemoveLegacyServiceExecutable(legacyMachineDirectory, destination);
            ReplaceServiceExecutable(temporaryPath, destination);

            RunScRequired([
                "create", ServiceName,
                "binPath=", $"\"{destination}\"",
                "start=", "auto",
                "obj=", "LocalSystem",
                "DisplayName=", "硬盘桌面助手监控服务"
            ]);
            RunScOptional([
                "description", ServiceName,
                "采集应用逻辑 I/O、磁盘层 I/O，并使用独立性能计数器进行可信度校验。"
            ]);
            RunScOptional([
                "failure", ServiceName,
                "reset=", "86400",
                "actions=", "restart/5000/restart/15000/restart/30000"
            ]);
            RunScRequired(["start", ServiceName]);
            WriteInstallLog(
                $"内嵌监控组件 0.12.0 已安装并启动。旧数据迁移 {migration.MigratedFileCount} 个文件。" +
                (migration.Warnings.Count == 0
                    ? string.Empty
                    : Environment.NewLine + string.Join(Environment.NewLine, migration.Warnings)));
            return 0;
        }
        catch (Exception exception)
        {
            WriteInstallLog("内嵌监控组件安装失败。" + Environment.NewLine + exception);
            return 1;
        }
    }

    private static bool IsExpectedVersionInstalled()
    {
        try
        {
            return File.Exists(InstalledServicePath) &&
                   string.Equals(
                       FileVersionInfo.GetVersionInfo(InstalledServicePath).FileVersion,
                       ExpectedVersion,
                       StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void StopAndDeleteExistingService()
    {
        RunScOptional(["stop", ServiceName]);
        Thread.Sleep(1200);
        RunScOptional(["delete", ServiceName]);

        var deadline = DateTimeOffset.Now.AddSeconds(8);
        while (DateTimeOffset.Now < deadline)
        {
            var query = RunSc(["query", ServiceName]);
            if (query.ExitCode != 0)
            {
                return;
            }

            Thread.Sleep(350);
        }

        throw new InvalidOperationException("旧监控服务未能及时停止");
    }

    private static void ReplaceServiceExecutable(string temporaryPath, string destination)
    {
        var deadline = DateTimeOffset.Now.AddSeconds(8);
        while (true)
        {
            try
            {
                File.Move(temporaryPath, destination, overwrite: true);
                return;
            }
            catch (IOException) when (DateTimeOffset.Now < deadline)
            {
                Thread.Sleep(350);
            }
        }
    }

    private static void RemoveLegacyServiceExecutable(
        string legacyMachineDirectory,
        string newDestination)
    {
        var legacyServiceDirectory = Path.Combine(legacyMachineDirectory, "Monitor");
        var legacyServicePath = Path.Combine(legacyServiceDirectory, "硬盘桌面助手监控服务.exe");
        if (string.Equals(legacyServicePath, newDestination, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            if (File.Exists(legacyServicePath))
            {
                File.Delete(legacyServicePath);
            }

            var temporaryPath = legacyServicePath + ".new";
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }

            if (Directory.Exists(legacyServiceDirectory) &&
                !Directory.EnumerateFileSystemEntries(legacyServiceDirectory).Any())
            {
                Directory.Delete(legacyServiceDirectory);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            WriteInstallLog("旧 ProgramData 监控组件清理失败，将保留旧文件：" + exception.Message);
        }
    }

    private static void RunScRequired(IReadOnlyList<string> arguments)
    {
        var result = RunSc(arguments);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"sc.exe {arguments[0]} 失败（{result.ExitCode}）：{result.Output}");
        }
    }

    private static void RunScOptional(IReadOnlyList<string> arguments) => RunSc(arguments);

    private static (int ExitCode, string Output) RunSc(IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo("sc.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("无法启动 sc.exe");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, (output + Environment.NewLine + error).Trim());
    }

    private static void WriteInstallLog(string message)
    {
        try
        {
            var directory = CurrentLayout.MonitorLogDirectory;
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "integrated-installer.log"),
                $"[{BeijingTime.Now:O}] {message}{Environment.NewLine}");
        }
        catch
        {
            // 安装结果不能因日志失败而改变。
        }
    }
}
