// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 将健康状态和 SSD 剩余寿命按互不混淆的规则显示。
/// </summary>
public static class DiskHealthDisplayFormatter
{
    public static string Format(
        DiskHealthState healthState,
        string? mediaType,
        int? wearPercent)
    {
        if (healthState == DiskHealthState.Healthy &&
            string.Equals(mediaType, "SSD", StringComparison.OrdinalIgnoreCase) &&
            wearPercent is >= 0)
        {
            return $"寿命 {Math.Max(0, 100 - wearPercent.Value)}%";
        }

        return healthState switch
        {
            DiskHealthState.Healthy => "健康",
            DiskHealthState.Warning => "警告",
            DiskHealthState.Unhealthy => "异常",
            _ => "状态待确认"
        };
    }
}
