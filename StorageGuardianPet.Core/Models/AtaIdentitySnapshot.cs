// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// ATA IDENTIFY DEVICE 返回的设备本体身份和链路能力。
/// </summary>
public sealed record AtaIdentitySnapshot(
    string? SerialNumber,
    string? Model,
    string? FirmwareVersion,
    bool? IsSolidState,
    uint? SpindleSpeedRpm,
    string? CurrentTransferMode,
    string? MaximumTransferMode,
    bool SmartSupported);
