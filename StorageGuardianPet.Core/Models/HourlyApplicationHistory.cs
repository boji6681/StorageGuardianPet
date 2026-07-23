// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// SQLite 中保存的每小时、每卷、每应用读写记录。
/// </summary>
public sealed record HourlyApplicationHistory(
    DateOnly Date,
    int Hour,
    string VolumeId,
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath,
    long ReadBytes,
    long WriteBytes,
    DateTimeOffset UpdatedAt);
