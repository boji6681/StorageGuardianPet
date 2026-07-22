namespace StorageGuardianPet.Core.Models;

/// <summary>
/// NVMe SMART/Health Information Log 中本程序需要的标准字段。
/// </summary>
public sealed record NvmeHealthLogSnapshot(
    byte CriticalWarning,
    int? TemperatureCelsius,
    int PercentageUsed,
    long PowerOnHours,
    long MediaErrors);
