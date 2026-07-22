namespace StorageGuardianPet.Core.Models;

/// <summary>
/// SQLite 中保存的每小时、每卷、每应用读写记录。
/// </summary>
public sealed record HourlyApplicationHistory(
    DateOnly Date,
    int Hour,
    string VolumeId,
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath,
    long ReadBytes,
    long WriteBytes,
    DateTimeOffset UpdatedAt);
