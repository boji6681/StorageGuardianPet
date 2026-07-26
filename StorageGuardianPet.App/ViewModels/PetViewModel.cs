// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.ViewModels;

/// <summary>
/// 桌宠悬停面板视图模型。基础卷信息来自当前用户进程，真实 I/O 来自后台服务。
/// </summary>
public sealed class PetViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SystemPreviewService _systemPreviewService;
    private readonly MonitorPipeClient _monitorClient;
    private readonly PetDiskActivityDetector _petActivityDetector = new();
    private readonly DispatcherTimer _clockTimer;
    private readonly CancellationTokenSource _stopping = new();
    private int _tickCount;
    private int _snapshotRequestRunning;
    private int _volumeRefreshRunning;
    private int _volumeRefreshPending;
    private string _currentTimeText = string.Empty;
    private string _computerUptimeText = string.Empty;
    private IReadOnlyList<VolumePreview> _volumes = Array.Empty<VolumePreview>();
    private VolumePreview? _selectedVolume;
    private string? _selectedVolumeId;
    private bool _applyingVolumeRefresh;
    private MonitorSnapshot _monitorSnapshot = MonitorSnapshot.Unavailable(
        "starting",
        "正在连接后台监控服务");
    private IReadOnlyList<ApplicationRankingItem> _rankingItems =
        Array.Empty<ApplicationRankingItem>();
    private bool _showReadRanking = true;
    private bool _isWriteWarning;
    private bool _isAutoStartEnabled;
    private string? _monitorIntegrationStatus;
    private string _petActivityText = "空闲";
    private IReadOnlyDictionary<int, double> _cacheReadEstimates =
        new Dictionary<int, double>();

    public PetViewModel(
        SystemPreviewService systemPreviewService,
        MonitorPipeClient monitorClient,
        bool isAutoStartEnabled)
    {
        _systemPreviewService = systemPreviewService;
        _monitorClient = monitorClient;
        MachineName = _systemPreviewService.MachineName;
        _isAutoStartEnabled = isAutoStartEnabled;

        RefreshSnapshot();
        _clockTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += OnClockTick;
        _clockTimer.Start();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<string>? WriteWarningActivated;

    public string MachineName { get; }

    public string CurrentTimeText
    {
        get => _currentTimeText;
        private set => SetField(ref _currentTimeText, value);
    }

    public string ComputerUptimeText
    {
        get => _computerUptimeText;
        private set => SetField(ref _computerUptimeText, value);
    }

    public IReadOnlyList<VolumePreview> Volumes
    {
        get => _volumes;
        private set
        {
            if (SetField(ref _volumes, value))
            {
                OnPropertyChanged(nameof(VolumeCountText));
            }
        }
    }

    public VolumePreview? SelectedVolume
    {
        get => _selectedVolume;
        set
        {
            if (!SetField(ref _selectedVolume, value))
            {
                return;
            }

            OnPropertyChanged(nameof(SelectedVolumeName));
            OnPropertyChanged(nameof(SelectedVolumeCapacityText));
            OnPropertyChanged(nameof(SelectedVolumeSelectorLabel));
            NotifySelectedDiskProperties();
            UpdateSelectedVolumeStatistics();
        }
    }

    /// <summary>
    /// 选择器使用稳定盘符绑定，避免定时重建 VolumePreview 对象时丢失用户选择。
    /// </summary>
    public string? SelectedVolumeId
    {
        get => _selectedVolumeId;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim().TrimEnd('\\').ToUpperInvariant();
            if (_applyingVolumeRefresh && normalized is null)
            {
                return;
            }

            if (!SetField(ref _selectedVolumeId, normalized))
            {
                return;
            }

            SelectedVolume = Volumes.FirstOrDefault(item =>
                string.Equals(item.Id, normalized, StringComparison.OrdinalIgnoreCase));
        }
    }

    public IReadOnlyList<ApplicationRankingItem> RankingItems
    {
        get => _rankingItems;
        private set
        {
            if (!SetField(ref _rankingItems, value))
            {
                return;
            }

            OnPropertyChanged(nameof(RankingListVisibility));
            OnPropertyChanged(nameof(RankingEmptyVisibility));
        }
    }

    public string VolumeCountText => $"{Volumes.Count} 个可用卷";

    public string SelectedVolumeName => SelectedVolume?.DisplayName ?? "没有检测到可用磁盘";

    public string SelectedVolumeCapacityText =>
        SelectedVolume?.CapacityText ?? "插入磁盘后将在这里显示容量信息";

    public string SelectedVolumeSelectorLabel => SelectedVolume?.SelectorLabel ?? "--";

    public string SelectedPhysicalDiskText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "物理磁盘信息正在读取或设备未提供";
            }

            var powerOn = disk.PowerOnHours is long hours
                ? $"通电 {hours:N0} 小时"
                : "通电时间未提供";
            return $"{disk.Model} · {powerOn}";
        }
    }

    public string SelectedDiskConnectionText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            return disk is null
                ? "类型 --"
                : $"{disk.InterfaceDescription ?? disk.BusType} · {disk.MediaType}";
        }
    }

    public string SelectedDiskTemperatureText =>
        FindSelectedIoVolume()?.PhysicalDisk?.TemperatureCelsius is int temperature
            ? $"{temperature}°C"
            : "温度 --";

    public string SelectedDiskHealthText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "健康 --";
            }

            return DiskHealthDisplayFormatter.Format(
                disk.HealthState,
                disk.MediaType,
                disk.WearPercent);
        }
    }

    public string SelectedDiskHealthDetailText =>
        BuildSelectedDiskHealthDetail();

    public string SelectedDiskStatusText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            return disk is null
                ? "状态待确认"
                : DiskHealthDisplayFormatter.Format(disk.HealthState, null, null);
        }
    }

    public string SelectedDiskLifeText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "--";
            }

            if (!string.Equals(disk.MediaType, "SSD", StringComparison.OrdinalIgnoreCase))
            {
                return "不适用";
            }

            return disk.WearPercent is int used
                ? $"{Math.Max(0, 100 - used)}%"
                : FormatMissingDiskField(disk, DiskEvidenceFields.LifeRemaining);
        }
    }

    public Visibility SelectedDiskLifeVisibility =>
        string.Equals(
            FindSelectedIoVolume()?.PhysicalDisk?.MediaType,
            "SSD",
            StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;

    public string SelectedDiskBrandText =>
        FindSelectedIoVolume()?.PhysicalDisk?.Manufacturer ?? "--";

    public string SelectedDiskModelText =>
        FindSelectedIoVolume()?.PhysicalDisk?.Model ?? "--";

    public string SelectedDiskFirmwareText =>
        FindSelectedIoVolume()?.PhysicalDisk?.FirmwareVersion ?? "--";

    public string SelectedDiskSerialNumberText =>
        FindSelectedIoVolume()?.PhysicalDisk is { } disk
            ? disk.SerialNumber ?? FormatMissingDiskField(disk, DiskEvidenceFields.Identity)
            : "--";

    public string SelectedDiskInterfaceText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (!string.IsNullOrWhiteSpace(disk?.InterfaceDescription))
            {
                return disk.InterfaceDescription;
            }

            var busType = disk?.BusType;
            return busType switch
            {
                "NVMe" => "NVM Express",
                "SATA" or "ATA" => "Serial ATA",
                null => "--",
                _ => busType
            };
        }
    }

    public string SelectedDiskTransferModeText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "--";
            }

            return disk.CurrentTransferMode is null && disk.MaximumTransferMode is null
                ? FormatMissingDiskField(disk, DiskEvidenceFields.TransferMode)
                : $"{disk.CurrentTransferMode ?? "--"} | {disk.MaximumTransferMode ?? "--"}";
        }
    }

    public string SelectedDiskRotationRateText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "--";
            }

            if (disk.SpindleSpeedRpm is uint rpm)
            {
                return $"{rpm:N0} RPM";
            }

            return string.Equals(disk.MediaType, "SSD", StringComparison.OrdinalIgnoreCase)
                ? "SSD"
                : FormatMissingDiskField(disk, DiskEvidenceFields.RotationRate);
        }
    }

    public string SelectedDiskLifetimeReadText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            return disk?.LifetimeReadDisplayGigabytes is long rawGigabytes
                ? DiskLifetimeFormatter.FormatRawGigabytes(rawGigabytes)
                : disk?.LifetimeReadBytes is long bytes
                ? DiskLifetimeFormatter.Format(bytes)
                : disk is null
                    ? "--"
                    : FormatMissingDiskField(disk, DiskEvidenceFields.LifetimeRead);
        }
    }

    public string SelectedDiskLifetimeWriteText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            return disk?.LifetimeWriteDisplayGigabytes is long rawGigabytes
                ? DiskLifetimeFormatter.FormatRawGigabytes(rawGigabytes)
                : disk?.LifetimeWriteBytes is long bytes
                ? DiskLifetimeFormatter.Format(bytes)
                : disk is null
                    ? "--"
                    : FormatMissingDiskField(disk, DiskEvidenceFields.LifetimeWrite);
        }
    }

    public string SelectedDiskPowerCycleText =>
        FindSelectedIoVolume()?.PhysicalDisk is { } cycleDisk
            ? cycleDisk.PowerCycleCount is long count
                ? $"{count:N0} 次"
                : FormatMissingDiskField(cycleDisk, DiskEvidenceFields.PowerCycles)
            : "--";

    public string SelectedDiskPowerOnHoursText =>
        FindSelectedIoVolume()?.PhysicalDisk is { } hourDisk
            ? hourDisk.PowerOnHours is long hours
                ? $"{hours:N0} 小时"
                : FormatMissingDiskField(hourDisk, DiskEvidenceFields.PowerOnHours)
            : "--";

    public string SelectedDiskEvidenceSummaryText =>
        DiskEvidenceFormatter.FormatSummary(FindSelectedIoVolume()?.PhysicalDisk?.Evidence);

    public string SelectedDiskEvidenceIssueText =>
        DiskEvidenceFormatter.FormatIssues(FindSelectedIoVolume()?.PhysicalDisk?.Evidence);

    public string SelectedDiskRuleText
    {
        get
        {
            var disk = FindSelectedIoVolume()?.PhysicalDisk;
            if (disk is null)
            {
                return "规则：尚未收到设备快照";
            }

            if (string.Equals(disk.BusType, "NVMe", StringComparison.OrdinalIgnoreCase))
            {
                return "规则：NVMe 标准协议解析（不依赖 SATA 厂商属性表）";
            }

            return disk.MatchedRuleId is not null
                ? $"规则：{disk.MatchedRuleId} · 规则包 {disk.RulePackVersion ?? "未知"}"
                : $"规则：未匹配厂商解释规则 · 规则包 {disk.RulePackVersion ?? "未知"}";
        }
    }

    /// <summary>
    /// 将当前设备的身份、来源证据和原始 SMART 属性写入便携目录。
    /// 完整序列号不会写入文件，便于用户安全地提交规则样本。
    /// </summary>
    public string ExportSelectedDiskDiagnostics()
    {
        var volume = FindSelectedIoVolume() ??
                     throw new InvalidOperationException("尚未收到所选盘符的监控快照。");
        var disk = volume.PhysicalDisk ??
                   throw new InvalidOperationException("所选盘符暂时没有物理硬盘信息。");
        var layout = PortableStorageLayout.FromApplicationDirectory(AppContext.BaseDirectory);
        layout.EnsureDirectories();
        var safeDeviceId = string.Concat(
            disk.DeviceId.Select(character =>
                Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
        var fileName = $"disk-{safeDeviceId}-{BeijingTime.Now:yyyyMMdd-HHmmss}.json";
        var path = Path.Combine(layout.DiagnosticLogDirectory, fileName);
        File.WriteAllText(
            path,
            DiskDiagnosticDocumentBuilder.CreateJson(disk, volume.VolumeId, _monitorSnapshot.IoHealth),
            new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    public string TodayReadText
    {
        get
        {
            var volume = FindSelectedIoVolume();
            return _monitorSnapshot.IsMonitoring ? ByteSizeFormatter.Format(volume?.ReadBytes ?? 0) : "--";
        }
    }

    public string TodayWriteText
    {
        get
        {
            var volume = FindSelectedIoVolume();
            return _monitorSnapshot.IsMonitoring ? ByteSizeFormatter.Format(volume?.WriteBytes ?? 0) : "--";
        }
    }

    public string CumulativeReadText
    {
        get
        {
            var volume = FindSelectedIoVolume();
            return _monitorSnapshot.IsMonitoring
                ? ByteSizeFormatter.Format(volume?.CumulativeReadBytes ?? 0)
                : "--";
        }
    }

    public string CumulativeWriteText
    {
        get
        {
            var volume = FindSelectedIoVolume();
            return _monitorSnapshot.IsMonitoring
                ? ByteSizeFormatter.Format(volume?.CumulativeWriteBytes ?? 0)
                : "--";
        }
    }

    public string TodayPhysicalReadText
    {
        get
        {
            var disk = FindSelectedPhysicalIo();
            return _monitorSnapshot.IsMonitoring && disk is not null
                ? ByteSizeFormatter.Format(disk.ReadBytes)
                : "--";
        }
    }

    public string TodayPhysicalWriteText
    {
        get
        {
            var disk = FindSelectedPhysicalIo();
            return _monitorSnapshot.IsMonitoring && disk is not null
                ? ByteSizeFormatter.Format(disk.WriteBytes)
                : "--";
        }
    }

    public string PhysicalIoToolTipText =>
        "来自 Windows 内核 DiskIO 事件，表示到达物理磁盘驱动栈的实际 I/O；" +
        "它不等同于 SSD 内部 NAND 写入量，也不会按应用强行归属。" +
        Environment.NewLine + IoReliabilityToolTipText;

    public string IoReliabilityText
    {
        get
        {
            var health = _monitorSnapshot.IoHealth;
            if (!_monitorSnapshot.IsMonitoring)
            {
                return "采集校验：等待监控服务";
            }

            if (_monitorSnapshot.ProtocolVersion < MonitorProtocol.CurrentVersion ||
                string.IsNullOrWhiteSpace(_monitorSnapshot.ServiceVersion))
            {
                return "采集校验：监控服务版本过旧";
            }

            if (health is null)
            {
                return "采集校验：健康数据未就绪";
            }

            if (health.EtwEventsLost > 0)
            {
                return $"采集校验：ETW 丢失 {health.EtwEventsLost:N0} 个事件";
            }

            return health.CrossValidationStatus switch
            {
                "consistent" => "采集校验：正常",
                "idle" => "采集校验：等待磁盘活动",
                "warming_up" => "采集校验：预热中",
                "review" => "采集校验：持续观察",
                "mismatch" => "采集校验：发现较大偏差",
                _ => "采集校验：独立计数器不可用"
            };
        }
    }

    public string IoReliabilityToolTipText
    {
        get
        {
            var health = _monitorSnapshot.IoHealth;
            if (_monitorSnapshot.IsMonitoring &&
                (_monitorSnapshot.ProtocolVersion < MonitorProtocol.CurrentVersion ||
                 string.IsNullOrWhiteSpace(_monitorSnapshot.ServiceVersion)))
            {
                return "检测到旧版后台监控服务，主程序将自动请求管理员权限完成升级。";
            }

            if (health is null)
            {
                return "尚未收到采集健康信息。";
            }

            return $"{health.CrossValidationMessage}；" +
                   $"ETW 逻辑事件 {health.LogicalReadEvents + health.LogicalWriteEvents:N0} 个，" +
                   $"物理事件 {health.PhysicalReadEvents + health.PhysicalWriteEvents:N0} 个，" +
                   $"丢失 {health.EtwEventsLost:N0} 个。";
        }
    }

    public Visibility CacheReadHintVisibility =>
        TryGetCacheReadEstimate(out _) ? Visibility.Visible : Visibility.Collapsed;

    public string CacheReadHintText
    {
        get
        {
            return TryGetCacheReadEstimate(out var ratio)
                ? $"缓存型高读取：估算约 {ratio:P0} 未形成磁盘层读取"
                : string.Empty;
        }
    }

    public string RankingModeText =>
        _showReadRanking ? "逻辑读取 Top 5" : "逻辑写入 Top 5";

    public bool IsAutoStartEnabled => _isAutoStartEnabled;

    public string AutoStartButtonText => _isAutoStartEnabled ? "自启 已开" : "开机自启";

    public bool IsWriteWarning => _isWriteWarning;

    public Visibility WriteWarningVisibility =>
        _isWriteWarning ? Visibility.Visible : Visibility.Collapsed;

    public string WriteWarningText =>
        $"今日{(StorageWarningEvaluator.UsesPhysicalDiskIo(_monitorSnapshot) ? "硬盘实际" : "逻辑")}写入异常：" +
        ByteSizeFormatter.Format(StorageWarningEvaluator.GetDailyWriteBytes(_monitorSnapshot));

    public string PetActivityText => _petActivityText;

    public Visibility PetActivityVisibility =>
        _isWriteWarning ? Visibility.Collapsed : Visibility.Visible;

    public string PetToolTipText => _isWriteWarning
        ? WriteWarningText + " · 悬停查看详情"
        : string.Equals(_petActivityText, "空闲", StringComparison.Ordinal)
            ? "拖动改变位置 · 悬停查看状态 · 右键切换主题"
            : _petActivityText + " · 悬停查看当前硬盘详情";

    public string RankingEmptyDescription
    {
        get
        {
            if (!_monitorSnapshot.IsMonitoring)
            {
                return EffectiveMonitorStatus;
            }

            return $"正在等待 {SelectedVolumeSelectorLabel} 产生新的" +
                   $"{(_showReadRanking ? "逻辑读取" : "逻辑写入")}活动";
        }
    }

    public string MonitorStatusText => EffectiveMonitorStatus;

    /// <summary>
    /// 正常监控时隐藏底部状态条；只有自动配置、离线或错误时才显示。
    /// </summary>
    public Visibility MonitorStatusVisibility =>
        _monitorSnapshot.IsMonitoring ? Visibility.Collapsed : Visibility.Visible;

    private string EffectiveMonitorStatus => _monitorSnapshot.IsMonitoring
        ? _monitorSnapshot.StatusMessage
        : _monitorIntegrationStatus ?? _monitorSnapshot.StatusMessage;

    public Visibility RankingListVisibility =>
        RankingItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility RankingEmptyVisibility =>
        RankingItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public void RefreshSnapshot()
    {
        CurrentTimeText = BeijingTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        ComputerUptimeText = "开机 " + SystemUptimeFormatter.Format(SystemUptimeFormatter.GetCurrent());
        if (Volumes.Count == 0)
        {
            ApplyRefreshedVolumes(_systemPreviewService.GetReadyVolumes());
        }
        else
        {
            _ = RefreshVolumesAsync();
        }
        _ = RefreshMonitorSnapshotAsync();
    }

    /// <summary>
    /// Windows 检测到磁盘插拔时立即刷新。若扫描正在进行，记录一次待处理刷新，
    /// 避免设备事件恰好到来时被并发保护直接丢弃。
    /// </summary>
    public void RequestVolumeRefresh()
    {
        Interlocked.Exchange(ref _volumeRefreshPending, 1);
        _ = RefreshVolumesAsync();
    }

    public void SetAutoStartEnabled(bool enabled)
    {
        if (_isAutoStartEnabled == enabled)
        {
            return;
        }

        _isAutoStartEnabled = enabled;
        OnPropertyChanged(nameof(IsAutoStartEnabled));
        OnPropertyChanged(nameof(AutoStartButtonText));
    }

    public void SetMonitorIntegrationStatus(string? message)
    {
        _monitorIntegrationStatus = string.IsNullOrWhiteSpace(message) ? null : message;
        OnPropertyChanged(nameof(MonitorStatusText));
        OnPropertyChanged(nameof(MonitorStatusVisibility));
        OnPropertyChanged(nameof(RankingEmptyDescription));
    }

    public void ShowReadRanking()
    {
        if (_showReadRanking)
        {
            return;
        }

        _showReadRanking = true;
        OnPropertyChanged(nameof(RankingModeText));
        UpdateSelectedVolumeStatistics();
    }

    public void SelectVolume(string volumeId)
    {
        if (string.IsNullOrWhiteSpace(volumeId))
        {
            return;
        }

        var normalized = volumeId.Trim().TrimEnd('\\').ToUpperInvariant();
        if (Volumes.Any(item => string.Equals(
                item.Id,
                normalized,
                StringComparison.OrdinalIgnoreCase)))
        {
            SelectedVolumeId = normalized;
        }
    }

    public void ShowWriteRanking()
    {
        if (!_showReadRanking)
        {
            return;
        }

        _showReadRanking = false;
        OnPropertyChanged(nameof(RankingModeText));
        UpdateSelectedVolumeStatistics();
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _clockTimer.Tick -= OnClockTick;
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        CurrentTimeText = BeijingTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        ComputerUptimeText = "开机 " + SystemUptimeFormatter.Format(SystemUptimeFormatter.GetCurrent());

        _tickCount++;
        if (_tickCount % 2 == 0)
        {
            _ = RefreshMonitorSnapshotAsync();
        }

        if (_tickCount % 10 == 0)
        {
            _ = RefreshVolumesAsync();
        }
    }

    private async Task RefreshMonitorSnapshotAsync()
    {
        if (Interlocked.Exchange(ref _snapshotRequestRunning, 1) != 0)
        {
            return;
        }

        try
        {
            var snapshot = await _monitorClient.GetSnapshotAsync(
                TimeSpan.FromMilliseconds(650),
                _stopping.Token);
            _cacheReadEstimates = BuildCacheReadEstimates(_monitorSnapshot, snapshot);
            _monitorSnapshot = snapshot;
            UpdateSelectedVolumeStatistics();
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // 应用退出时结束等待。
        }
        finally
        {
            Interlocked.Exchange(ref _snapshotRequestRunning, 0);
        }
    }

    private async Task RefreshVolumesAsync()
    {
        if (Interlocked.Exchange(ref _volumeRefreshRunning, 1) != 0)
        {
            Interlocked.Exchange(ref _volumeRefreshPending, 1);
            return;
        }

        try
        {
            Interlocked.Exchange(ref _volumeRefreshPending, 0);
            var refreshedVolumes = await Task.Run(
                _systemPreviewService.GetReadyVolumes,
                _stopping.Token);
            ApplyRefreshedVolumes(refreshedVolumes);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // 应用退出时停止后台卷扫描。
        }
        finally
        {
            Interlocked.Exchange(ref _volumeRefreshRunning, 0);
            if (!_stopping.IsCancellationRequested &&
                Interlocked.Exchange(ref _volumeRefreshPending, 0) != 0)
            {
                _ = RefreshVolumesAsync();
            }
        }
    }

    private void ApplyRefreshedVolumes(IReadOnlyList<VolumePreview> refreshedVolumes)
    {
        var preferredId = _selectedVolumeId;
        var selected = refreshedVolumes.FirstOrDefault(item =>
                           string.Equals(item.Id, preferredId, StringComparison.OrdinalIgnoreCase))
                       ?? refreshedVolumes.FirstOrDefault();

        _applyingVolumeRefresh = true;
        try
        {
            // 可用空间会频繁变化，但盘符按钮本身没有变化。此时保留原 ItemsSource，
            // 防止 ListBox 重建容器并吞掉正在进行的 C/D 点击。
            if (!VolumeSelectorComparer.HaveSameSelectors(Volumes, refreshedVolumes))
            {
                Volumes = refreshedVolumes;
            }

            if (!string.Equals(
                    _selectedVolumeId,
                    selected?.Id,
                    StringComparison.OrdinalIgnoreCase))
            {
                _selectedVolumeId = selected?.Id;
                OnPropertyChanged(nameof(SelectedVolumeId));
            }

            // 即使盘符未变，也要换成新列表中的对象以刷新容量信息。
            SelectedVolume = selected;
        }
        finally
        {
            _applyingVolumeRefresh = false;
        }
    }

    private void UpdateSelectedVolumeStatistics()
    {
        var volume = FindSelectedIoVolume();
        UpdatePetActivity(volume);
        var applications = volume?.Applications ?? Array.Empty<ApplicationIoSnapshot>();
        var ranked = applications
            .Select(item => new
            {
                Snapshot = item,
                Amount = _showReadRanking ? item.ReadBytes : item.WriteBytes
            })
            .Where(item => item.Amount > 0)
            .OrderByDescending(item => item.Amount)
            .ThenBy(item => item.Snapshot.ApplicationName, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .Select((item, index) => new ApplicationRankingItem(
                index + 1,
                item.Snapshot.ApplicationName,
                item.Snapshot.ProcessFileName,
                ByteSizeFormatter.Format(item.Amount),
                item.Snapshot.ExecutablePath))
            .ToArray();

        RankingItems = ranked;
        UpdateWriteWarningState();
        OnPropertyChanged(nameof(TodayReadText));
        OnPropertyChanged(nameof(TodayWriteText));
        OnPropertyChanged(nameof(CumulativeReadText));
        OnPropertyChanged(nameof(CumulativeWriteText));
        OnPropertyChanged(nameof(TodayPhysicalReadText));
        OnPropertyChanged(nameof(TodayPhysicalWriteText));
        OnPropertyChanged(nameof(PhysicalIoToolTipText));
        OnPropertyChanged(nameof(IoReliabilityText));
        OnPropertyChanged(nameof(IoReliabilityToolTipText));
        OnPropertyChanged(nameof(CacheReadHintVisibility));
        OnPropertyChanged(nameof(CacheReadHintText));
        NotifySelectedDiskProperties();
        OnPropertyChanged(nameof(RankingEmptyDescription));
        OnPropertyChanged(nameof(MonitorStatusText));
        OnPropertyChanged(nameof(MonitorStatusVisibility));
        if (_isWriteWarning)
        {
            OnPropertyChanged(nameof(WriteWarningText));
            OnPropertyChanged(nameof(PetToolTipText));
        }
    }

    private void UpdatePetActivity(VolumeIoSnapshot? volume)
    {
        var activity = _petActivityDetector.Update(
            _monitorSnapshot.IsMonitoring,
            volume?.VolumeId,
            volume?.ReadBytes ?? 0,
            volume?.WriteBytes ?? 0);
        SetPetActivity(activity switch
        {
            PetDiskActivity.Reading => "读取中",
            PetDiskActivity.Writing => "写入中",
            _ => "空闲"
        });
    }

    private void SetPetActivity(string activityText)
    {
        if (string.Equals(_petActivityText, activityText, StringComparison.Ordinal))
        {
            return;
        }

        _petActivityText = activityText;
        OnPropertyChanged(nameof(PetActivityText));
        OnPropertyChanged(nameof(PetActivityVisibility));
        OnPropertyChanged(nameof(PetToolTipText));
    }

    private void UpdateWriteWarningState()
    {
        var warning = _monitorSnapshot.IsMonitoring &&
                      StorageWarningEvaluator.IsDailyWriteWarning(_monitorSnapshot);
        if (_isWriteWarning == warning)
        {
            return;
        }

        _isWriteWarning = warning;
        OnPropertyChanged(nameof(IsWriteWarning));
        OnPropertyChanged(nameof(WriteWarningVisibility));
        OnPropertyChanged(nameof(WriteWarningText));
        OnPropertyChanged(nameof(PetActivityVisibility));
        OnPropertyChanged(nameof(PetToolTipText));
        if (warning)
        {
            WriteWarningActivated?.Invoke(WriteWarningText);
        }
    }

    private void NotifySelectedDiskProperties()
    {
        OnPropertyChanged(nameof(SelectedPhysicalDiskText));
        OnPropertyChanged(nameof(SelectedDiskConnectionText));
        OnPropertyChanged(nameof(SelectedDiskTemperatureText));
        OnPropertyChanged(nameof(SelectedDiskHealthText));
        OnPropertyChanged(nameof(SelectedDiskHealthDetailText));
        OnPropertyChanged(nameof(SelectedDiskStatusText));
        OnPropertyChanged(nameof(SelectedDiskLifeText));
        OnPropertyChanged(nameof(SelectedDiskLifeVisibility));
        OnPropertyChanged(nameof(SelectedDiskBrandText));
        OnPropertyChanged(nameof(SelectedDiskModelText));
        OnPropertyChanged(nameof(SelectedDiskFirmwareText));
        OnPropertyChanged(nameof(SelectedDiskSerialNumberText));
        OnPropertyChanged(nameof(SelectedDiskInterfaceText));
        OnPropertyChanged(nameof(SelectedDiskTransferModeText));
        OnPropertyChanged(nameof(SelectedDiskRotationRateText));
        OnPropertyChanged(nameof(SelectedDiskLifetimeReadText));
        OnPropertyChanged(nameof(SelectedDiskLifetimeWriteText));
        OnPropertyChanged(nameof(SelectedDiskPowerCycleText));
        OnPropertyChanged(nameof(SelectedDiskPowerOnHoursText));
        OnPropertyChanged(nameof(SelectedDiskEvidenceSummaryText));
        OnPropertyChanged(nameof(SelectedDiskEvidenceIssueText));
        OnPropertyChanged(nameof(SelectedDiskRuleText));
    }

    private string BuildSelectedDiskHealthDetail()
    {
        var disk = FindSelectedIoVolume()?.PhysicalDisk;
        if (disk is null)
        {
            return "尚未收到硬盘健康快照。";
        }

        var healthEvidence = disk.Evidence?
            .FirstOrDefault(item => item.Field == DiskEvidenceFields.Health);
        var lifeEvidence = disk.Evidence?
            .FirstOrDefault(item => item.Field == DiskEvidenceFields.LifeRemaining);
        return string.Join(
            "；",
            new[] { disk.HealthDetail, healthEvidence?.Detail, lifeEvidence?.Detail }
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Distinct(StringComparer.Ordinal));
    }

    private static string FormatMissingDiskField(
        PhysicalDiskHealthSnapshot disk,
        string field)
    {
        var evidence = disk.Evidence?.FirstOrDefault(item => item.Field == field);
        return evidence?.Confidence == DiskEvidenceConfidence.Unverified
            ? "--（解释未验证）"
            : "--（设备未提供）";
    }

    private VolumeIoSnapshot? FindSelectedIoVolume()
    {
        var selectedId = SelectedVolume?.Id;
        return string.IsNullOrWhiteSpace(selectedId)
            ? null
            : _monitorSnapshot.Volumes.FirstOrDefault(
                item => string.Equals(item.VolumeId, selectedId, StringComparison.OrdinalIgnoreCase));
    }

    private PhysicalDiskIoSnapshot? FindSelectedPhysicalIo()
    {
        var deviceId = FindSelectedIoVolume()?.PhysicalDisk?.DeviceId;
        if (!int.TryParse(deviceId, out var diskNumber) || diskNumber < 0)
        {
            return null;
        }

        return _monitorSnapshot.PhysicalDisks?.FirstOrDefault(
            item => item.DiskNumber == diskNumber);
    }

    private bool TryGetCacheReadEstimate(out double ratio)
    {
        ratio = 0;
        var deviceId = FindSelectedIoVolume()?.PhysicalDisk?.DeviceId;
        return int.TryParse(deviceId, out var diskNumber) &&
               _cacheReadEstimates.TryGetValue(diskNumber, out ratio);
    }

    private static IReadOnlyDictionary<int, double> BuildCacheReadEstimates(
        MonitorSnapshot previous,
        MonitorSnapshot current)
    {
        if (!previous.IsMonitoring ||
            !current.IsMonitoring ||
            previous.LocalDate != current.LocalDate ||
            previous.PhysicalDisks is not { Count: > 0 } ||
            current.PhysicalDisks is not { Count: > 0 })
        {
            return new Dictionary<int, double>();
        }

        var result = new Dictionary<int, double>();
        foreach (var currentPhysical in current.PhysicalDisks)
        {
            var previousPhysical = previous.PhysicalDisks.FirstOrDefault(
                item => item.DiskNumber == currentPhysical.DiskNumber);
            var disk = current.Volumes
                .Select(item => item.PhysicalDisk)
                .Where(item => item is not null)
                .DistinctBy(item => item!.DeviceId, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(item =>
                    int.TryParse(item!.DeviceId, out var number) &&
                    number == currentPhysical.DiskNumber);
            if (previousPhysical is null || disk is null)
            {
                continue;
            }

            var volumeIds = disk.VolumeIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var previousLogical = SumLogicalReads(previous.Volumes, volumeIds);
            var currentLogical = SumLogicalReads(current.Volumes, volumeIds);
            var logicalDelta = Math.Max(0, currentLogical - previousLogical);
            var physicalDelta = Math.Max(
                0,
                currentPhysical.ReadBytes - previousPhysical.ReadBytes);
            if (CacheReadEstimator.TryEstimate(logicalDelta, physicalDelta, out var ratio))
            {
                result[currentPhysical.DiskNumber] = ratio;
            }
        }

        return result;
    }

    private static long SumLogicalReads(
        IEnumerable<VolumeIoSnapshot> volumes,
        IReadOnlySet<string> volumeIds)
    {
        long total = 0;
        foreach (var volume in volumes.Where(item => volumeIds.Contains(item.VolumeId)))
        {
            var amount = Math.Max(0, volume.ReadBytes);
            total = total > long.MaxValue - amount ? long.MaxValue : total + amount;
        }

        return total;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
