// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 桌面宠物的可视状态。交互状态由窗口短暂接管，结束后恢复磁盘活动状态。
/// </summary>
public enum PetActionState
{
    Idle,
    Reading,
    Writing,
    Shy,
    Content,
    Angry,
    Warning,
    Dragging
}
