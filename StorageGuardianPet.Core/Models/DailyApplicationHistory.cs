namespace StorageGuardianPet.Core.Models;

/// <summary>
/// SQLite 中保存的每日、每卷、每应用读写累计。
/// </summary>
public sealed record DailyApplicationHistory(
    DateOnly Date,
    string VolumeId,
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath,
    long ReadBytes,
    long WriteBytes);
