// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using Microsoft.Win32;

namespace StorageGuardianPet.Services;

/// <summary>
/// 管理当前 Windows 用户的桌宠登录自启设置。
/// </summary>
public sealed class AutoStartManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "StorageGuardianPet";
    private readonly string _executablePath;

    public AutoStartManager()
    {
        _executablePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("无法获取当前程序路径");
    }

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var configuredPath = key?.GetValue(ValueName) as string;
            return string.Equals(
                configuredPath?.Trim().Trim('"'),
                _executablePath,
                StringComparison.OrdinalIgnoreCase);
        }
    }

    public bool Toggle()
    {
        var enabled = !IsEnabled;
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("无法打开开机启动注册表项");

        if (enabled)
        {
            key.SetValue(ValueName, $"\"{_executablePath}\"", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        return enabled;
    }
}
