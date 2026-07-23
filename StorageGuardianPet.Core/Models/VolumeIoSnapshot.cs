// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 单个逻辑卷的当日应用读写快照。
/// </summary>
public sealed record VolumeIoSnapshot(
    string VolumeId,
    long ReadBytes,
    long WriteBytes,
    IReadOnlyList<ApplicationIoSnapshot> Applications,
    long CumulativeReadBytes = 0,
    long CumulativeWriteBytes = 0,
    PhysicalDiskHealthSnapshot? PhysicalDisk = null);
