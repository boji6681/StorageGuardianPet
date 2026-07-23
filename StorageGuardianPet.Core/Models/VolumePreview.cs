// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 用于悬停面板选择器的逻辑卷基础信息。
/// 实时读写量由后台监控服务单独提供。
/// </summary>
public sealed record VolumePreview(
    string Id,
    string SelectorLabel,
    string DisplayName,
    string CapacityText);
