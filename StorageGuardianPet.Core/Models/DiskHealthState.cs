// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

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
