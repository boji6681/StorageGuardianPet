// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 定义便携版在主程序目录下使用的全部文件夹和文件位置。
/// </summary>
public sealed class PortableStorageLayout
{
    public PortableStorageLayout(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        RootDirectory = Path.GetFullPath(rootDirectory);
    }

    public string RootDirectory { get; }
    public string DataDirectory => Path.Combine(RootDirectory, "Data");
    public string DatabaseDirectory => Path.Combine(DataDirectory, "Database");
    public string SettingsDirectory => Path.Combine(DataDirectory, "Settings");
    public string ReportDirectory => Path.Combine(RootDirectory, "Reports", "Excel");
    public string AppLogDirectory => Path.Combine(RootDirectory, "Logs", "App");
    public string MonitorLogDirectory => Path.Combine(RootDirectory, "Logs", "Monitor");
    public string DiagnosticLogDirectory => Path.Combine(RootDirectory, "Logs", "Diagnostics");
    public string MonitorServiceDirectory => Path.Combine(RootDirectory, "Runtime", "Monitor");

    public string DatabasePath => Path.Combine(DatabaseDirectory, "storage-history.db");
    public string PetPositionPath => Path.Combine(SettingsDirectory, "pet-position.json");
    public string MailSettingsPath => Path.Combine(SettingsDirectory, "mail-settings.json");
    public string MailSendStatePath => Path.Combine(SettingsDirectory, "mail-send-state.json");
    public string MailPasswordPath => Path.Combine(SettingsDirectory, "smtp-password.dat");
    public string ThemeSettingsPath => Path.Combine(SettingsDirectory, "theme-settings.json");
    public string MonitorServicePath => Path.Combine(MonitorServiceDirectory, "硬盘桌面助手监控服务.exe");

    public static PortableStorageLayout FromApplicationDirectory(string? baseDirectory = null) =>
        new(string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory);

    public static PortableStorageLayout FromMonitorServiceExecutable(string? executablePath)
    {
        var serviceDirectory = string.IsNullOrWhiteSpace(executablePath)
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? AppContext.BaseDirectory;
        var monitorDirectory = new DirectoryInfo(serviceDirectory);
        if (string.Equals(monitorDirectory.Name, "Monitor", StringComparison.OrdinalIgnoreCase) &&
            monitorDirectory.Parent is { } runtimeDirectory &&
            string.Equals(runtimeDirectory.Name, "Runtime", StringComparison.OrdinalIgnoreCase) &&
            runtimeDirectory.Parent is { } rootDirectory)
        {
            return new PortableStorageLayout(rootDirectory.FullName);
        }

        return new PortableStorageLayout(serviceDirectory);
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DatabaseDirectory);
        Directory.CreateDirectory(SettingsDirectory);
        Directory.CreateDirectory(ReportDirectory);
        Directory.CreateDirectory(AppLogDirectory);
        Directory.CreateDirectory(MonitorLogDirectory);
        Directory.CreateDirectory(DiagnosticLogDirectory);
        Directory.CreateDirectory(MonitorServiceDirectory);
    }
}
