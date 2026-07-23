// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Globalization;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 按硬盘工具常用的十进制容量口径显示设备寿命累计读写量。
/// 这与应用实时统计使用的二进制容量格式刻意分开。
/// </summary>
public static class DiskLifetimeFormatter
{
    private const decimal DecimalMegabyte = 1_000_000m;
    private const decimal DecimalGigabyte = 1_000_000_000m;

    public static string Format(long? bytes)
    {
        if (bytes is null || bytes < 0)
        {
            return "--";
        }

        if (bytes < DecimalGigabyte)
        {
            var megabytes = bytes.Value / DecimalMegabyte;
            return $"{megabytes.ToString(megabytes >= 100 ? "N0" : "N1", CultureInfo.CurrentCulture)} MB";
        }

        var gigabytes = bytes.Value / DecimalGigabyte;
        return $"{gigabytes.ToString("N0", CultureInfo.CurrentCulture)} GB";
    }
}
