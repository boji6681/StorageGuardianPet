// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// ATA SMART READ DATA/THRESHOLDS 中经过保守解释的通用字段。
/// 厂商未标准化的数据保持为空，不用默认值冒充真实数据。
/// </summary>
public sealed record AtaSmartSnapshot(
    int? TemperatureCelsius,
    int? WearPercent,
    long? PowerOnHours,
    long? PowerCycleCount,
    long? HostReadsRawUnits,
    long? HostWritesRawUnits,
    DiskHealthState HealthState,
    string? HealthDetail,
    long? HostCounterUnitBytes = null,
    string? MatchedRuleId = null,
    DiskEvidenceConfidence InterpretationConfidence = DiskEvidenceConfidence.Unverified,
    string? InterpretationSource = null,
    string? InterpretationReferenceUrl = null,
    bool HasUnverifiedVendorCounters = false);
