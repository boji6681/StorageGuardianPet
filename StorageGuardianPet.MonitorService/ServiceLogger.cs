// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.MonitorService;

internal static class ServiceLogger
{
    private static readonly object SyncRoot = new();
    private static string _logDirectory = PortableStorageLayout
        .FromMonitorServiceExecutable(Environment.ProcessPath)
        .MonitorLogDirectory;

    public static string LogDirectory => _logDirectory;

    public static void Configure(string logDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);
        _logDirectory = Path.GetFullPath(logDirectory);
    }

    public static void Write(string message, Exception? exception = null)
    {
        try
        {
            lock (SyncRoot)
            {
                Directory.CreateDirectory(LogDirectory);
                var now = global::StorageGuardianPet.Core.Services.BeijingTime.Now;
                var logPath = Path.Combine(LogDirectory, $"monitor-{now:yyyy-MM-dd}.log");
                File.AppendAllText(
                    logPath,
                    $"[{now:O}] {message}{Environment.NewLine}" +
                    (exception is null ? string.Empty : exception + Environment.NewLine));
            }
        }
        catch
        {
            // 日志失败不能中断监控服务。
        }
    }
}
