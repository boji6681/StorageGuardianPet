// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 后台采集链路的实时健康状态。该信息只用于判断统计是否可信，
/// 不会把性能计数器的近似采样值写入正式历史数据。
/// </summary>
public sealed record IoMonitorHealthSnapshot(
    DateTimeOffset StartedAt,
    long LogicalReadEvents,
    long LogicalWriteEvents,
    long UnmappedLogicalEvents,
    long PhysicalReadEvents,
    long PhysicalWriteEvents,
    int EtwEventsLost,
    int SessionBufferMegabytes,
    string CrossValidationStatus,
    string CrossValidationMessage,
    DateTimeOffset? LastValidatedAt,
    IReadOnlyList<PhysicalDiskIoCounterComparison> DiskComparisons);

/// <summary>
/// 同一时间窗口内，ETW DiskIO 与 Windows PhysicalDisk 原始性能计数器的差异。
/// 两者都位于 Windows 存储栈，不代表 SSD 控制器内部 NAND 写入量。
/// </summary>
public sealed record PhysicalDiskIoCounterComparison(
    int DiskNumber,
    long EtwReadBytes,
    long EtwWriteBytes,
    long CounterReadBytes,
    long CounterWriteBytes,
    double DifferenceRatio);

/// <summary>
/// Windows PhysicalDisk 原始累计计数器的单次快照。
/// </summary>
public sealed record PhysicalDiskCounterSample(
    int DiskNumber,
    long ReadBytes,
    long WriteBytes);

/// <summary>
/// 物理磁盘交叉校验器返回的结果。
/// </summary>
public sealed record IoCrossValidationSnapshot(
    string Status,
    string Message,
    DateTimeOffset? ValidatedAt,
    IReadOnlyList<PhysicalDiskIoCounterComparison> DiskComparisons)
{
    public static IoCrossValidationSnapshot WarmingUp(string message) =>
        new("warming_up", message, null, Array.Empty<PhysicalDiskIoCounterComparison>());

    public static IoCrossValidationSnapshot Unavailable(string message) =>
        new("unavailable", message, null, Array.Empty<PhysicalDiskIoCounterComparison>());
}
