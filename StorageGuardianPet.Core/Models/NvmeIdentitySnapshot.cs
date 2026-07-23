// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// NVMe Identify Controller 中由设备厂商直接提供的身份字段。
/// </summary>
public sealed record NvmeIdentitySnapshot(
    string? SerialNumber,
    string? Model,
    string? FirmwareVersion);
