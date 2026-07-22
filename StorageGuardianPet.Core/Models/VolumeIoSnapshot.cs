namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 单个逻辑卷的当日应用读写快照。
/// </summary>
public sealed record VolumeIoSnapshot(
    string VolumeId,
    long ReadBytes,
    long WriteBytes,
    IReadOnlyList<ApplicationIoSnapshot> Applications,
    long CumulativeReadBytes = 0,
    long CumulativeWriteBytes = 0,
    PhysicalDiskHealthSnapshot? PhysicalDisk = null);
