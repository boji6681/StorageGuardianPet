// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.MonitorService;

internal sealed class ProcessMetadataResolver
{
    private readonly ConcurrentDictionary<int, ProcessDescriptor> _cache = new();

    public void OnProcessStart(ProcessTraceData data)
    {
        var descriptor = ResolveFromEvent(data);
        // 进程启动事件到达得很早，此时 MainModule 可能尚不可读。
        // 不缓存不完整结果，让第一条 I/O 到达时再尝试解析完整路径和产品名。
        if (!string.IsNullOrWhiteSpace(descriptor.ExecutablePath))
        {
            _cache[data.ProcessID] = descriptor;
        }
    }

    public void OnProcessStop(ProcessTraceData data) => _cache.TryRemove(data.ProcessID, out _);

    public ProcessDescriptor Resolve(int processId, string? eventProcessName)
    {
        return _cache.GetOrAdd(processId, _ => ResolveLiveProcess(processId, eventProcessName));
    }

    private static ProcessDescriptor ResolveFromEvent(ProcessTraceData data)
    {
        var candidatePath = data.ImageFileName;
        if (!string.IsNullOrWhiteSpace(candidatePath) && Path.IsPathFullyQualified(candidatePath))
        {
            return CreateDescriptor(candidatePath, data.ProcessName);
        }

        return ResolveLiveProcess(data.ProcessID, data.ProcessName ?? candidatePath);
    }

    private static ProcessDescriptor ResolveLiveProcess(int processId, string? fallbackName)
    {
        if (processId is 0 or 4)
        {
            return new ProcessDescriptor("SYSTEM", "Windows 系统", "System", null);
        }

        try
        {
            using var process = Process.GetProcessById(processId);
            var path = process.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(path))
            {
                return CreateDescriptor(path, process.ProcessName);
            }

            fallbackName = process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // 进程可能已经退出或受保护，使用 ETW 自带名称继续统计。
        }

        var processFileName = EnsureExecutableSuffix(fallbackName, processId);
        return new ProcessDescriptor(
            processFileName.ToUpperInvariant(),
            Path.GetFileNameWithoutExtension(processFileName),
            processFileName,
            null);
    }

    private static ProcessDescriptor CreateDescriptor(string executablePath, string? fallbackName)
    {
        var processFileName = Path.GetFileName(executablePath);
        if (string.IsNullOrWhiteSpace(processFileName))
        {
            processFileName = EnsureExecutableSuffix(fallbackName, -1);
        }

        var applicationName = string.Empty;
        try
        {
            var versionInfo = FileVersionInfo.GetVersionInfo(executablePath);
            var productName = versionInfo.ProductName?.Trim() ?? string.Empty;
            var fileDescription = versionInfo.FileDescription?.Trim() ?? string.Empty;
            applicationName = productName.Contains("Operating System", StringComparison.OrdinalIgnoreCase) &&
                              !string.IsNullOrWhiteSpace(fileDescription)
                ? fileDescription
                : productName;
            if (string.IsNullOrWhiteSpace(applicationName))
            {
                applicationName = fileDescription;
            }
        }
        catch (Exception exception) when (exception is FileNotFoundException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            // 无版本信息时使用文件名。
        }

        if (string.IsNullOrWhiteSpace(applicationName))
        {
            applicationName = Path.GetFileNameWithoutExtension(processFileName);
        }

        var normalizedPath = Path.GetFullPath(executablePath).ToUpperInvariant();
        return new ProcessDescriptor(
            normalizedPath,
            applicationName,
            processFileName,
            executablePath);
    }

    private static string EnsureExecutableSuffix(string? name, int processId)
    {
        var safeName = string.IsNullOrWhiteSpace(name) ||
                       name.Contains('\uFFFD') ||
                       name.Any(char.IsControl)
            ? processId >= 0 ? $"未知进程-{processId}" : "未知进程"
            : name.Trim();
        return Path.HasExtension(safeName) ? safeName : safeName + ".exe";
    }
}
