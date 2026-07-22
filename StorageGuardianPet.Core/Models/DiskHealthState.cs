namespace StorageGuardianPet.Core.Models;

/// <summary>
/// Windows 存储管理接口返回的物理磁盘总体健康状态。
/// </summary>
public enum DiskHealthState
{
    Unknown = 0,
    Healthy = 1,
    Warning = 2,
    Unhealthy = 3
}
