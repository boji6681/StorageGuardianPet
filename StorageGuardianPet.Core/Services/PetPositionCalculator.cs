// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 负责把宠物限制在可见桌面范围内。该类不依赖 WPF，便于自动测试。
/// </summary>
public static class PetPositionCalculator
{
    public static PetPosition Clamp(
        PetPosition? candidate,
        double windowWidth,
        double windowHeight,
        double boundsLeft,
        double boundsTop,
        double boundsWidth,
        double boundsHeight,
        double margin = 8)
    {
        var safeWidth = Math.Max(1, windowWidth);
        var safeHeight = Math.Max(1, windowHeight);
        var safeBoundsWidth = Math.Max(safeWidth, boundsWidth);
        var safeBoundsHeight = Math.Max(safeHeight, boundsHeight);

        var minimumLeft = boundsLeft + margin;
        var minimumTop = boundsTop + margin;
        var maximumLeft = boundsLeft + safeBoundsWidth - safeWidth - margin;
        var maximumTop = boundsTop + safeBoundsHeight - safeHeight - margin;

        var requestedLeft = IsFinite(candidate?.Left)
            ? candidate!.Left
            : maximumLeft;
        var requestedTop = IsFinite(candidate?.Top)
            ? candidate!.Top
            : maximumTop;

        return new PetPosition(
            Math.Clamp(requestedLeft, minimumLeft, Math.Max(minimumLeft, maximumLeft)),
            Math.Clamp(requestedTop, minimumTop, Math.Max(minimumTop, maximumTop)));
    }

    private static bool IsFinite(double? value) =>
        value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value);
}
