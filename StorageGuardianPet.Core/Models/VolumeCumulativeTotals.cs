// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 从首次启用 SQLite 统计以来，单个逻辑卷的累计逻辑 I/O。
/// </summary>
public sealed record VolumeCumulativeTotals(
    string VolumeId,
    long ReadBytes,
    long WriteBytes);
