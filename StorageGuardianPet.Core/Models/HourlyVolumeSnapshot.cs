// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 单个小时、单个逻辑卷的精确应用读写快照。
/// 小时由 ETW 事件发生时对应的北京时间确定。
/// </summary>
public sealed record HourlyVolumeSnapshot(
    DateOnly Date,
    int Hour,
    string VolumeId,
    long ReadBytes,
    long WriteBytes,
    IReadOnlyList<ApplicationIoSnapshot> Applications);
