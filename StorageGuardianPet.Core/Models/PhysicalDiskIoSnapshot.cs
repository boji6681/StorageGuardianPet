// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// Windows 磁盘层按物理磁盘统计的当日实际 I/O。
/// 该数值来自内核 DiskIO 事件，不等同于 SSD 内部 NAND 写入量。
/// </summary>
public sealed record PhysicalDiskIoSnapshot(
    DateOnly Date,
    int DiskNumber,
    long ReadBytes,
    long WriteBytes,
    string? DiskName = null);

/// <summary>
/// Windows 磁盘层按小时、按物理磁盘统计的实际 I/O。
/// </summary>
public sealed record HourlyPhysicalDiskIoSnapshot(
    DateOnly Date,
    int Hour,
    int DiskNumber,
    long ReadBytes,
    long WriteBytes);
