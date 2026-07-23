// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 集中定义写入异常阈值，避免桌宠、托盘和后续日报使用不同规则。
/// </summary>
public static class StorageWarningEvaluator
{
    public const long DailyWriteWarningBytes = 100L * 1024 * 1024 * 1024;

    public static long GetDailyWriteBytes(MonitorSnapshot snapshot)
    {
        long total = 0;
        foreach (var volume in snapshot.Volumes)
        {
            var amount = Math.Max(0, volume.WriteBytes);
            if (total > long.MaxValue - amount)
            {
                return long.MaxValue;
            }

            total += amount;
        }

        return total;
    }

    public static bool IsDailyWriteWarning(MonitorSnapshot snapshot) =>
        GetDailyWriteBytes(snapshot) > DailyWriteWarningBytes;
}
