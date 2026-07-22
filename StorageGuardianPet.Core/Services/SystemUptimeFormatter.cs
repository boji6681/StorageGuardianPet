namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 获取并格式化 Windows 本次启动后的运行时长。
/// </summary>
public static class SystemUptimeFormatter
{
    public static TimeSpan GetCurrent() =>
        TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64));

    public static string Format(TimeSpan uptime)
    {
        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        var whole = new TimeSpan(uptime.Days, uptime.Hours, uptime.Minutes, uptime.Seconds);
        return whole.Days > 0
            ? $"{whole.Days}天{whole.Hours}小时{whole.Minutes}分{whole.Seconds}秒"
            : $"{whole.Hours}小时{whole.Minutes}分{whole.Seconds}秒";
    }
}
