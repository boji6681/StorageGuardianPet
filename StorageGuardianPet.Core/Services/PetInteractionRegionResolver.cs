// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 将宠物图片上的坐标转换为稳定的互动区域。使用归一化坐标，切换 DPI 或主题后
/// 不需要重新计算像素热点。
/// </summary>
public static class PetInteractionRegionResolver
{
    public static PetInteractionRegion Resolve(
        double x,
        double y,
        double width,
        double height)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) ||
            !double.IsFinite(width) || !double.IsFinite(height) ||
            width <= 0 || height <= 0 || x < 0 || y < 0 || x > width || y > height)
        {
            return PetInteractionRegion.None;
        }

        var normalizedX = x / width;
        var normalizedY = y / height;
        if (normalizedY <= 0.34 &&
            (normalizedX <= 0.44 || normalizedX >= 0.56))
        {
            return PetInteractionRegion.Ears;
        }

        if (normalizedX >= 0.72 && normalizedY is >= 0.30 and <= 0.94)
        {
            return PetInteractionRegion.Tail;
        }

        if (normalizedY >= 0.76 && normalizedX is >= 0.17 and <= 0.72)
        {
            return PetInteractionRegion.Paws;
        }

        return normalizedX is >= 0.17 and <= 0.78 &&
               normalizedY is >= 0.28 and <= 0.88
            ? PetInteractionRegion.Body
            : PetInteractionRegion.None;
    }
}
