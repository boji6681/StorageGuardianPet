// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// NVMe SMART/Health Information Log 中本程序需要的标准字段。
/// </summary>
public sealed record NvmeHealthLogSnapshot(
    byte CriticalWarning,
    int? TemperatureCelsius,
    int PercentageUsed,
    long DataUnitsRead,
    long DataUnitsWritten,
    long PowerCycles,
    long PowerOnHours,
    long MediaErrors);
