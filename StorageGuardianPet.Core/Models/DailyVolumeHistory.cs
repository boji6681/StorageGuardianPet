namespace StorageGuardianPet.Core.Models;

/// <summary>
/// SQLite 中保存的单日、单卷累计读写记录。
/// </summary>
public sealed record DailyVolumeHistory(
    DateOnly Date,
    string VolumeId,
    long ReadBytes,
    long WriteBytes,
    DateTimeOffset UpdatedAt,
    string? DiskName = null,
    int? TemperatureCelsius = null,
    DiskHealthState HealthState = DiskHealthState.Unknown,
    string? MediaType = null,
    string? BusType = null,
    int? WearPercent = null,
    long? PowerOnHours = null);
