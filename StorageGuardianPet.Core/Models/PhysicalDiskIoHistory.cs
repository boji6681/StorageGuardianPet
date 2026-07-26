// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// SQLite 中保存的单日物理磁盘实际 I/O 历史。
/// </summary>
public sealed record DailyPhysicalDiskIoHistory(
    DateOnly Date,
    int DiskNumber,
    string? DiskName,
    long ReadBytes,
    long WriteBytes,
    DateTimeOffset UpdatedAt);

/// <summary>
/// SQLite 中保存的单小时物理磁盘实际 I/O 历史。
/// </summary>
public sealed record HourlyPhysicalDiskIoHistory(
    DateOnly Date,
    int Hour,
    int DiskNumber,
    string? DiskName,
    long ReadBytes,
    long WriteBytes,
    DateTimeOffset UpdatedAt);
