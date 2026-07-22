namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 从首次启用 SQLite 统计以来，单个逻辑卷的累计逻辑 I/O。
/// </summary>
public sealed record VolumeCumulativeTotals(
    string VolumeId,
    long ReadBytes,
    long WriteBytes);
