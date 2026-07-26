// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Globalization;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 按 CrystalDiskInfo 等硬盘工具的兼容口径显示设备寿命累计读写量。
/// 这与应用实时统计使用的二进制容量格式刻意分开。
/// </summary>
public static class DiskLifetimeFormatter
{
    private const decimal ToolMegabyte = 1_048_576m;
    private const decimal ToolGigabyte = 1_073_741_824m;

    public static string Format(long? bytes)
    {
        if (bytes is null || bytes < 0)
        {
            return "--";
        }

        if (bytes < ToolGigabyte)
        {
            var megabytes = bytes.Value / ToolMegabyte;
            return $"{megabytes.ToString(megabytes >= 100 ? "N0" : "N1", CultureInfo.CurrentCulture)} MB";
        }

        var gigabytes = bytes.Value / ToolGigabyte;
        return $"{gigabytes.ToString("N0", CultureInfo.CurrentCulture)} GB";
    }

    /// <summary>
    /// 仅用于规则已经确认“原始 SMART 数值就是十进制 GB”的设备。
    /// 不再把该数值当成字节除以 1024³。
    /// </summary>
    public static string FormatRawGigabytes(long? gigabytes) =>
        gigabytes is null or < 0
            ? "--"
            : $"{gigabytes.Value.ToString("N0", CultureInfo.CurrentCulture)} GB";
}
