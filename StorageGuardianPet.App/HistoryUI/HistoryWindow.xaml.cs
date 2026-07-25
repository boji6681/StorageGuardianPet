// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows;
using System.Windows.Controls;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.ViewModels;

namespace StorageGuardianPet.HistoryUI;

public partial class HistoryWindow : Window
{
    private const string AllVolumes = "全部硬盘";
    private readonly MonitorPipeClient _monitorClient;
    private readonly IReadOnlyList<string> _knownVolumeIds;
    private readonly CancellationTokenSource _stopping = new();
    private IReadOnlyList<HourlyApplicationHistory> _hourlyHistory =
        Array.Empty<HourlyApplicationHistory>();
    private bool _updatingFilters;

    public HistoryWindow(
        MonitorPipeClient monitorClient,
        IEnumerable<string>? knownVolumeIds = null)
    {
        _monitorClient = monitorClient;
        _knownVolumeIds = (knownVolumeIds ?? Array.Empty<string>())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim().TrimEnd('\\').ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        InitializeComponent();
        Loaded += HistoryWindow_Loaded;
        Closed += HistoryWindow_Closed;
    }

    private async void HistoryWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var dailyTask = _monitorClient.GetHistoryAsync(90, _stopping.Token);
            var hourlyTask = _monitorClient.GetHourlyApplicationHistoryAsync(90, _stopping.Token);
            var dailyPhysicalTask =
                _monitorClient.GetDailyPhysicalDiskHistoryAsync(90, _stopping.Token);
            var hourlyPhysicalTask =
                _monitorClient.GetHourlyPhysicalDiskHistoryAsync(90, _stopping.Token);
            var snapshotTask = _monitorClient.GetSnapshotAsync(
                TimeSpan.FromSeconds(3),
                _stopping.Token);
            await Task.WhenAll(
                dailyTask,
                hourlyTask,
                dailyPhysicalTask,
                hourlyPhysicalTask,
                snapshotTask);

            PopulateDailyHistory(await dailyTask);
            _hourlyHistory = await hourlyTask;
            InitializeHourlyFilters();
            PopulatePhysicalHistory(
                await dailyPhysicalTask,
                await hourlyPhysicalTask,
                (await snapshotTask).IoHealth);
        }
        catch (OperationCanceledException)
        {
            // 窗口关闭。
        }
        catch (Exception exception)
        {
            DailyStatusText.Text = "历史记录读取失败：" + exception.Message;
            HourlyStatusText.Text = "每小时应用明细读取失败：" + exception.Message;
            PhysicalStatusText.Text = "物理硬盘实际 I/O 历史读取失败：" + exception.Message;
        }
    }

    private void PopulateDailyHistory(IReadOnlyList<DailyVolumeHistory> history)
    {
        var rows = history
            .Select(item => new HistoryRow(
                item.Date.ToString("yyyy-MM-dd"),
                item.VolumeId,
                item.DiskName ?? "--",
                item.TemperatureCelsius is int temperature ? $"{temperature}°C" : "--",
                item.HealthState switch
                {
                    DiskHealthState.Healthy => "健康",
                    DiskHealthState.Warning => "警告",
                    DiskHealthState.Unhealthy => "异常",
                    _ => "未知"
                },
                ByteSizeFormatter.Format(item.ReadBytes),
                ByteSizeFormatter.Format(item.WriteBytes),
                ByteSizeFormatter.Format(item.ReadBytes + item.WriteBytes),
                BeijingTime.Convert(item.UpdatedAt).ToString("MM-dd HH:mm:ss")))
            .ToArray();

        DailyHistoryGrid.ItemsSource = rows;
        DailyStatusText.Text = rows.Length == 0
            ? "暂无每日汇总；监控组件运行约 5 秒后会自动写入第一条数据"
            : $"共 {rows.Length} 条每日逻辑卷记录 · 数据库每 5 秒自动保存";
    }

    private void PopulatePhysicalHistory(
        IReadOnlyList<DailyPhysicalDiskIoHistory> daily,
        IReadOnlyList<HourlyPhysicalDiskIoHistory> hourly,
        IoMonitorHealthSnapshot? health)
    {
        var dailyRows = daily
            .Select(item => new DailyPhysicalDiskIoRow(
                item.Date.ToString("yyyy-MM-dd"),
                $"磁盘 {item.DiskNumber}",
                item.DiskName ?? $"物理磁盘 {item.DiskNumber}",
                ByteSizeFormatter.Format(item.ReadBytes),
                ByteSizeFormatter.Format(item.WriteBytes),
                ByteSizeFormatter.Format(SafeAdd(item.ReadBytes, item.WriteBytes)),
                BeijingTime.Convert(item.UpdatedAt).ToString("MM-dd HH:mm:ss")))
            .ToArray();
        var hourlyRows = hourly
            .Select(item => new HourlyPhysicalDiskIoRow(
                item.Date.ToString("yyyy-MM-dd"),
                FormatHour(item.Hour),
                $"磁盘 {item.DiskNumber}",
                item.DiskName ?? $"物理磁盘 {item.DiskNumber}",
                ByteSizeFormatter.Format(item.ReadBytes),
                ByteSizeFormatter.Format(item.WriteBytes),
                ByteSizeFormatter.Format(SafeAdd(item.ReadBytes, item.WriteBytes))))
            .ToArray();

        DailyPhysicalGrid.ItemsSource = dailyRows;
        HourlyPhysicalGrid.ItemsSource = hourlyRows;
        var historyStatus = dailyRows.Length == 0
            ? "暂无物理硬盘实际 I/O；新版监控组件运行约 5 秒后开始保存"
            : $"最近 90 天：{dailyRows.Length} 条每日记录 · {hourlyRows.Length} 条每小时记录";
        PhysicalStatusText.Text = health is null
            ? historyStatus
            : historyStatus + " · " + FormatCollectionHealth(health);
    }

    private static string FormatCollectionHealth(IoMonitorHealthSnapshot health)
    {
        if (health.EtwEventsLost > 0)
        {
            return $"ETW 已丢失 {health.EtwEventsLost:N0} 个事件";
        }

        return health.CrossValidationStatus switch
        {
            "consistent" => "独立计数器校验正常",
            "idle" => "等待足够磁盘活动完成校验",
            "warming_up" => "独立计数器校验预热中",
            "review" => "独立计数器存在偏差，持续观察",
            "mismatch" => "独立计数器偏差较大，请导出诊断",
            _ => "独立计数器暂不可用"
        };
    }

    private void InitializeHourlyFilters()
    {
        _updatingFilters = true;
        try
        {
            var dates = _hourlyHistory
                .Select(item => item.Date.ToString("yyyy-MM-dd"))
                .Distinct()
                .OrderByDescending(item => item)
                .ToArray();
            DateFilter.ItemsSource = dates;
            DateFilter.SelectedIndex = dates.Length > 0 ? 0 : -1;
            RebuildHourOptions();
            RebuildVolumeOptions();
        }
        finally
        {
            _updatingFilters = false;
        }

        ApplyHourlyFilter();
    }

    private void HourlyFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingFilters)
        {
            return;
        }

        _updatingFilters = true;
        try
        {
            if (ReferenceEquals(sender, DateFilter))
            {
                RebuildHourOptions();
                RebuildVolumeOptions();
            }
            else if (ReferenceEquals(sender, HourFilter))
            {
                RebuildVolumeOptions();
            }
        }
        finally
        {
            _updatingFilters = false;
        }

        ApplyHourlyFilter();
    }

    private void RebuildHourOptions()
    {
        var date = ParseSelectedDate();
        var hours = date is null
            ? Array.Empty<int>()
            : _hourlyHistory
                .Where(item => item.Date == date.Value)
                .Select(item => item.Hour)
                .Distinct()
                .OrderByDescending(item => item)
                .ToArray();
        HourFilter.ItemsSource = hours.Select(FormatHour).ToArray();
        HourFilter.SelectedIndex = hours.Length > 0 ? 0 : -1;
    }

    private void RebuildVolumeOptions()
    {
        var date = ParseSelectedDate();
        var hour = ParseSelectedHour();
        // 盘符选择必须反映桌宠已识别到的完整磁盘列表，不能只显示这个小时有 I/O 的磁盘。
        var hourlyVolumes = date is null || hour is null
            ? Array.Empty<string>()
            : _hourlyHistory
                .Where(item => item.Date == date.Value && item.Hour == hour.Value)
                .Select(item => item.VolumeId)
                .ToArray();
        var volumes = VolumeFilterOptionsBuilder.Build(_knownVolumeIds, hourlyVolumes);
        VolumeFilter.ItemsSource = new[] { AllVolumes }.Concat(volumes).ToArray();
        VolumeFilter.SelectedIndex = 0;
    }

    private void ApplyHourlyFilter()
    {
        var date = ParseSelectedDate();
        var hour = ParseSelectedHour();
        var selectedVolume = VolumeFilter.SelectedItem as string;
        if (date is null || hour is null)
        {
            HourlyHistoryGrid.ItemsSource = Array.Empty<HourlyApplicationRow>();
            HourlyStatusText.Text =
                "暂无每小时应用记录；升级后的监控服务启动后将从当前小时开始记录";
            return;
        }

        var filtered = _hourlyHistory
            .Where(item => item.Date == date.Value && item.Hour == hour.Value)
            .Where(item => string.IsNullOrWhiteSpace(selectedVolume) ||
                           string.Equals(selectedVolume, AllVolumes, StringComparison.Ordinal) ||
                           string.Equals(item.VolumeId, selectedVolume, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.ReadBytes + item.WriteBytes)
            .ThenBy(item => item.ApplicationName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var rows = filtered
            .Select(item => new HourlyApplicationRow(
                item.Date.ToString("yyyy-MM-dd"),
                FormatHour(item.Hour),
                item.VolumeId,
                item.ApplicationName,
                item.ProcessFileName,
                ByteSizeFormatter.Format(item.ReadBytes),
                ByteSizeFormatter.Format(item.WriteBytes),
                ByteSizeFormatter.Format(item.ReadBytes + item.WriteBytes)))
            .ToArray();

        HourlyHistoryGrid.ItemsSource = rows;
        var totalRead = filtered.Sum(item => item.ReadBytes);
        var totalWrite = filtered.Sum(item => item.WriteBytes);
        HourlyStatusText.Text = rows.Length == 0
            ? "这个小时还没有应用读写记录"
            : $"{rows.Length} 个应用 · 读取 {ByteSizeFormatter.Format(totalRead)} · " +
              $"写入 {ByteSizeFormatter.Format(totalWrite)}";
    }

    private DateOnly? ParseSelectedDate() =>
        DateOnly.TryParse(DateFilter.SelectedItem as string, out var date) ? date : null;

    private int? ParseSelectedHour()
    {
        var text = HourFilter.SelectedItem as string;
        return text is not null && text.Length >= 2 && int.TryParse(text[..2], out var hour)
            ? hour
            : null;
    }

    private static string FormatHour(int hour) => $"{hour:00}:00 - {hour:00}:59";

    private static long SafeAdd(long left, long right)
    {
        left = Math.Max(0, left);
        right = Math.Max(0, right);
        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void HistoryWindow_Closed(object? sender, EventArgs e)
    {
        _stopping.Cancel();
        _stopping.Dispose();
        Loaded -= HistoryWindow_Loaded;
        Closed -= HistoryWindow_Closed;
    }
}
