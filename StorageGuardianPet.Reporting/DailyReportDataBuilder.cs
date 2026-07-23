// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Reporting;

public static class DailyReportDataBuilder
{
    public static DateOnly? FindLatestCompletedDate(
        IEnumerable<DailyVolumeHistory> history,
        DateOnly today) =>
        history
            .Where(item => item.Date < today)
            .Select(item => item.Date)
            .Distinct()
            .OrderByDescending(date => date)
            .Cast<DateOnly?>()
            .FirstOrDefault();

    public static DailyReportDocument Build(
        DateOnly reportDate,
        string machineName,
        DailyRuntimeHistory? runtime,
        IReadOnlyList<DailyVolumeHistory> allHistory,
        IReadOnlyList<DailyApplicationHistory> applications,
        DateTimeOffset generatedAt)
    {
        var cumulativeWrites = allHistory
            .Where(item => item.Date <= reportDate)
            .GroupBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Aggregate(0L, (total, item) => SafeAdd(total, item.WriteBytes)),
                StringComparer.OrdinalIgnoreCase);

        var volumes = allHistory
            .Where(item => item.Date == reportDate)
            .OrderBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
            .Select(item =>
            {
                cumulativeWrites.TryGetValue(item.VolumeId, out var cumulativeWrite);
                var deviceType = string.Join(
                    " · ",
                    new[] { item.BusType, item.MediaType }.Where(value => !string.IsNullOrWhiteSpace(value)));
                return new DailyReportVolume(
                    item.VolumeId,
                    item.DiskName ?? "--",
                    string.IsNullOrWhiteSpace(deviceType) ? "--" : deviceType,
                    Math.Max(0, item.ReadBytes),
                    Math.Max(0, item.WriteBytes),
                    cumulativeWrite,
                    item.TemperatureCelsius,
                    FormatHealth(item.HealthState, item.WearPercent),
                    item.PowerOnHours);
            })
            .ToArray();

        var reportApplications = applications
            .Where(item => item.Date == reportDate)
            .OrderBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(item => SafeAdd(item.ReadBytes, item.WriteBytes))
            .ThenBy(item => item.ApplicationName, StringComparer.OrdinalIgnoreCase)
            .Select(item => new DailyReportApplication(
                item.VolumeId,
                item.ApplicationName,
                item.ProcessFileName,
                Math.Max(0, item.ReadBytes),
                Math.Max(0, item.WriteBytes)))
            .ToArray();

        return new DailyReportDocument(
            reportDate,
            machineName,
            Math.Max(0, runtime?.RuntimeSeconds ?? 0),
            generatedAt,
            volumes,
            reportApplications);
    }

    private static string FormatHealth(DiskHealthState state, int? wearPercent)
    {
        var label = state switch
        {
            DiskHealthState.Healthy => "健康",
            DiskHealthState.Warning => "警告",
            DiskHealthState.Unhealthy => "异常",
            _ => "未知"
        };
        return wearPercent is >= 0 and <= 100
            ? $"{label} {100 - wearPercent.Value}%"
            : label;
    }

    private static long SafeAdd(long left, long right)
    {
        left = Math.Max(0, left);
        right = Math.Max(0, right);
        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }
}
