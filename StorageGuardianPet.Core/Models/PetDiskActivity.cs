// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 桌宠需要表现的有效磁盘活动。低于阈值的系统后台噪声仍视为空闲。
/// </summary>
public enum PetDiskActivity
{
    Idle,
    Reading,
    Writing
}
