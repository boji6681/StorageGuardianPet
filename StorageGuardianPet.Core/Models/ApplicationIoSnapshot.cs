// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 单个应用在指定逻辑卷上的当日读写统计。
/// 同一可执行文件启动的多个进程会合并为一条记录。
/// </summary>
public sealed record ApplicationIoSnapshot(
    string ApplicationKey,
    string ApplicationName,
    string ProcessFileName,
    string? ExecutablePath,
    long ReadBytes,
    long WriteBytes);
