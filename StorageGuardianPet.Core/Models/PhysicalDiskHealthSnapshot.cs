// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 物理磁盘的 Windows Storage Management/SMART 可靠性快照。
/// 个别设备不提供的字段保持为 null，界面不会伪造数值。
/// </summary>
public sealed record PhysicalDiskHealthSnapshot(
    string DeviceId,
    string Model,
    string? SerialNumber,
    string MediaType,
    string BusType,
    DiskHealthState HealthState,
    int? TemperatureCelsius,
    int? TemperatureMaxCelsius,
    int? WearPercent,
    long? PowerOnHours,
    long? ReadErrorsTotal,
    long? WriteErrorsTotal,
    IReadOnlyList<string> VolumeIds,
    string? Manufacturer = null,
    string? FirmwareVersion = null,
    uint? SpindleSpeedRpm = null,
    long? PowerCycleCount = null,
    long? LifetimeReadBytes = null,
    long? LifetimeWriteBytes = null,
    string? CurrentTransferMode = null,
    string? MaximumTransferMode = null,
    string? InterfaceDescription = null,
    string? HealthDetail = null,
    IReadOnlyList<DiskFieldEvidence>? Evidence = null,
    string? MatchedRuleId = null,
    string? RulePackVersion = null,
    long? LifetimeReadDisplayGigabytes = null,
    long? LifetimeWriteDisplayGigabytes = null,
    IReadOnlyList<AtaSmartAttributeSnapshot>? RawSmartAttributes = null);
