// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 监控服务在某个北京时间自然日内实际工作的累计时长。
/// </summary>
public sealed record DailyRuntimeHistory(
    DateOnly Date,
    long RuntimeSeconds,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);
