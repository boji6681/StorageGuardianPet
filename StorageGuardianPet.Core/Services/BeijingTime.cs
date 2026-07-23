// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 存储统计统一使用的固定北京时间。该时区恒为 UTC+8，不跟随 Windows 时区设置。
/// </summary>
public static class BeijingTime
{
    public static TimeSpan UtcOffset { get; } = TimeSpan.FromHours(8);

    public static DateTimeOffset Now => DateTimeOffset.UtcNow.ToOffset(UtcOffset);

    public static DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    public static DateTimeOffset Convert(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToOffset(UtcOffset);

    public static DateOnly GetDate(DateTimeOffset timestamp) =>
        DateOnly.FromDateTime(Convert(timestamp).DateTime);

    public static int GetHour(DateTimeOffset timestamp) => Convert(timestamp).Hour;
}
