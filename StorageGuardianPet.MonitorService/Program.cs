// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.ServiceProcess;
using System.Text.Json;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.SmartReader;

namespace StorageGuardianPet.MonitorService;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var storageLayout = ResolveStorageLayout(args);
        storageLayout.EnsureDirectories();
        ServiceLogger.Configure(storageLayout.MonitorLogDirectory);

        if (args.Any(argument => string.Equals(argument, "--snapshot", StringComparison.OrdinalIgnoreCase)))
        {
            var snapshot = await new MonitorPipeClient().GetSnapshotAsync(TimeSpan.FromSeconds(2));
            Console.WriteLine(JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            return snapshot.IsMonitoring ? 0 : 2;
        }

        var historyArgument = args.FirstOrDefault(argument =>
            argument.StartsWith("--history=", StringComparison.OrdinalIgnoreCase));
        if (historyArgument is not null &&
            int.TryParse(historyArgument.Split('=', 2).ElementAtOrDefault(1), out var historyDays))
        {
            var history = await new MonitorPipeClient().GetHistoryAsync(historyDays);
            Console.WriteLine(JsonSerializer.Serialize(history, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            return 0;
        }

        if (args.Any(argument => string.Equals(
                argument,
                "--smart",
                StringComparison.OrdinalIgnoreCase)))
        {
            var disks = new WindowsSmartReader().ReadAll();
            Console.WriteLine(JsonSerializer.Serialize(disks, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            return disks.Count > 0 ? 0 : 3;
        }

        if (args.Any(argument => string.Equals(argument, "--console", StringComparison.OrdinalIgnoreCase)))
        {
            return await RunConsoleAsync(args, storageLayout);
        }

        ServiceBase.Run(new MonitorWindowsService(storageLayout));
        return 0;
    }

    private static async Task<int> RunConsoleAsync(
        IReadOnlyList<string> args,
        PortableStorageLayout storageLayout)
    {
        await using var runtime = new MonitorRuntime(storageLayout.DatabasePath);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stopped.TrySetResult();
        };

        Console.WriteLine("硬盘桌面助手监控服务（控制台诊断模式）");
        Console.WriteLine("按 Ctrl+C 停止。日志目录：" + ServiceLogger.LogDirectory);
        await runtime.StartAsync();
        Console.WriteLine(runtime.StatusMessage);

        var durationArgument = args.FirstOrDefault(argument =>
            argument.StartsWith("--duration-seconds=", StringComparison.OrdinalIgnoreCase));
        if (durationArgument is not null &&
            int.TryParse(durationArgument.Split('=', 2).ElementAtOrDefault(1), out var durationSeconds) &&
            durationSeconds > 0)
        {
            await Task.WhenAny(stopped.Task, Task.Delay(TimeSpan.FromSeconds(durationSeconds)));
        }
        else
        {
            await stopped.Task;
        }

        return 0;
    }

    private static PortableStorageLayout ResolveStorageLayout(IReadOnlyList<string> args)
    {
        var rootArgument = args.FirstOrDefault(argument =>
            argument.StartsWith("--portable-root=", StringComparison.OrdinalIgnoreCase));
        var configuredRoot = rootArgument?.Split('=', 2).ElementAtOrDefault(1)?.Trim().Trim('"');
        return !string.IsNullOrWhiteSpace(configuredRoot)
            ? new PortableStorageLayout(configuredRoot)
            : PortableStorageLayout.FromMonitorServiceExecutable(Environment.ProcessPath);
    }
}
