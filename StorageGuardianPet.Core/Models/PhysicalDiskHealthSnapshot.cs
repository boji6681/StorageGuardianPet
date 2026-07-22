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
    IReadOnlyList<string> VolumeIds);
