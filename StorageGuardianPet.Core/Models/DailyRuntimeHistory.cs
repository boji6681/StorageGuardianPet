namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 监控服务在某个北京时间自然日内实际工作的累计时长。
/// </summary>
public sealed record DailyRuntimeHistory(
    DateOnly Date,
    long RuntimeSeconds,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);
