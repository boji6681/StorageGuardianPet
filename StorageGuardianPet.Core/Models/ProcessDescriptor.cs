// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 用于把多个进程实例合并到同一应用的稳定描述。
/// </summary>
public sealed record ProcessDescriptor(
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath);
