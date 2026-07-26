// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 比较同一采样区间的应用逻辑读取与磁盘层实际读取。
/// 只给出保守估算，不把两种不同层级的计数解释成绝对精确的缓存命中率。
/// </summary>
public static class CacheReadEstimator
{
    public const long MinimumLogicalReadBytes = 128L * 1024 * 1024;
    public const double MinimumCacheDominatedRatio = 0.8d;

    public static bool TryEstimate(
        long logicalReadBytes,
        long physicalReadBytes,
        out double ratio)
    {
        ratio = 0;
        logicalReadBytes = Math.Max(0, logicalReadBytes);
        physicalReadBytes = Math.Max(0, physicalReadBytes);
        if (logicalReadBytes < MinimumLogicalReadBytes ||
            physicalReadBytes >= logicalReadBytes)
        {
            return false;
        }

        ratio = 1d - (double)physicalReadBytes / logicalReadBytes;
        return ratio >= MinimumCacheDominatedRatio;
    }
}
