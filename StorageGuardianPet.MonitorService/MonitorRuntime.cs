// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Management;
using StorageGuardianPet.Core;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.Database;
using StorageGuardianPet.SmartReader;

namespace StorageGuardianPet.MonitorService;

internal sealed class MonitorRuntime : IAsyncDisposable
{
    private readonly DailyIoAggregator _aggregator = new();
    private readonly PhysicalDiskIoAggregator _physicalAggregator = new();
    private readonly SqliteStatisticsRepository _repository;
    private readonly WindowsSmartReader _smartReader = new();
    private readonly PhysicalDiskPerformanceCounterReader _performanceCounterReader = new();
    private readonly PhysicalIoCrossValidator _physicalIoCrossValidator = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly object _statusLock = new();
    private readonly object _diskHealthLock = new();
    private readonly object _cumulativeLock = new();
    private NamedPipeSnapshotServer? _pipeServer;
    private EtwDiskMonitor? _diskMonitor;
    private Task? _persistenceTask;
    private Task? _smartTask;
    private readonly object _ioValidationLock = new();
    private IoCrossValidationSnapshot _ioValidation =
        IoCrossValidationSnapshot.WarmingUp("正在建立独立性能计数器基线");
    private IReadOnlyList<PhysicalDiskHealthSnapshot> _diskHealth =
        Array.Empty<PhysicalDiskHealthSnapshot>();
    private IReadOnlyDictionary<string, VolumeCumulativeTotals> _previousTotals =
        new Dictionary<string, VolumeCumulativeTotals>(StringComparer.OrdinalIgnoreCase);
    private DateOnly _cumulativeBaselineDate;
    private DateOnly _runtimeSampleDate;
    private DateTimeOffset? _lastRuntimeSampleAt;
    private int _lastLoggedSmartDiskCount = -1;
    private bool _ioValidationUnavailableLogged;
    private bool _databaseAvailable;
    private bool _isMonitoring;
    private string _statusCode = "starting";
    private string _statusMessage = "监控服务正在启动";

    public MonitorRuntime(string databasePath)
    {
        _repository = new SqliteStatisticsRepository(databasePath);
    }

    public string StatusMessage
    {
        get
        {
            lock (_statusLock)
            {
                return _statusMessage;
            }
        }
    }

    public Task StartAsync()
    {
        try
        {
            _repository.Initialize();
            var restored = _repository.LoadToday();
            if (restored is not null)
            {
                _aggregator.Restore(restored);
                _aggregator.RestoreHourly(_repository.LoadHourly(restored.LocalDate));
                ServiceLogger.Write("已从 SQLite 恢复今日累计读写数据。");
            }

            var physicalToday = _repository.LoadPhysicalToday(BeijingTime.Today);
            _physicalAggregator.Restore(physicalToday);
            _physicalAggregator.RestoreHourly(
                _repository.LoadHourlyPhysical(BeijingTime.Today));
            if (physicalToday.Count > 0)
            {
                ServiceLogger.Write("已从 SQLite 恢复今日物理磁盘实际 I/O 数据。");
            }

            RefreshCumulativeBaseline(BeijingTime.Today);
            _databaseAvailable = true;
            RecordRuntimeSample();
        }
        catch (Exception exception)
        {
            _databaseAvailable = false;
            ServiceLogger.Write("SQLite 初始化失败，本次运行仍继续实时监控。", exception);
        }

        _pipeServer = new NamedPipeSnapshotServer(
            CreateSnapshot,
            GetHistory,
            GetHourlyApplicationHistory,
            GetRuntimeHistory,
            GetDailyApplicationHistory,
            GetDailyPhysicalDiskHistory,
            GetHourlyPhysicalDiskHistory);
        _pipeServer.Start(_stopping.Token);

        try
        {
            _diskMonitor = new EtwDiskMonitor(_aggregator, _physicalAggregator);
            _diskMonitor.Faulted += OnMonitorFaulted;
            _diskMonitor.Start();
            TryUpdateIoValidation();
            TryRefreshDiskHealth();
            SetStatus(
                true,
                "active",
                _databaseAvailable
                    ? "应用逻辑 I/O、硬盘实际 I/O 与 SMART 监控中 · 今日数据已自动保存"
                    : "应用逻辑 I/O、硬盘实际 I/O 与 SMART 监控中 · SQLite 暂不可用");
            ServiceLogger.Write("ETW 磁盘监控已启动。");
            _smartTask = Task.Run(() => SmartLoopAsync(_stopping.Token));
            if (_databaseAvailable)
            {
                _persistenceTask = Task.Run(() => PersistLoopAsync(_stopping.Token));
            }
        }
        catch (UnauthorizedAccessException exception)
        {
            SetStatus(false, "admin_required", "后台服务缺少 ETW 管理员权限，请重新安装服务");
            ServiceLogger.Write("启动 ETW 监控失败：权限不足。", exception);
        }
        catch (Exception exception)
        {
            SetStatus(false, "monitor_error", "后台采集启动失败，请查看监控服务日志");
            ServiceLogger.Write("启动 ETW 监控失败。", exception);
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _stopping.Cancel();

        if (_diskMonitor is not null)
        {
            _diskMonitor.Faulted -= OnMonitorFaulted;
            _diskMonitor.Dispose();
            _diskMonitor = null;
        }

        if (_databaseAvailable)
        {
            TrySaveSnapshot();
        }

        if (_persistenceTask is not null)
        {
            try
            {
                await _persistenceTask;
            }
            catch (OperationCanceledException)
            {
                // 正常停止定时保存。
            }

            _persistenceTask = null;
        }

        if (_smartTask is not null)
        {
            try
            {
                await _smartTask;
            }
            catch (OperationCanceledException)
            {
                // 正常停止 SMART 定时刷新。
            }

            _smartTask = null;
        }

        if (_pipeServer is not null)
        {
            await _pipeServer.DisposeAsync();
            _pipeServer = null;
        }

        _stopping.Dispose();
        ServiceLogger.Write("监控服务已停止。");
    }

    private MonitorSnapshot CreateSnapshot()
    {
        MonitorSnapshot dailySnapshot;
        lock (_statusLock)
        {
            dailySnapshot = _aggregator.CreateSnapshot(
                _isMonitoring,
                _statusCode,
                _statusMessage);
        }

        return EnrichSnapshot(dailySnapshot with
        {
            PhysicalDisks = _physicalAggregator.CreateSnapshots(),
            IoHealth = CreateIoHealthSnapshot()
        });
    }

    private IReadOnlyList<DailyVolumeHistory> GetHistory(int days)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<DailyVolumeHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetHistory(days);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取 SQLite 历史记录失败。", exception);
            return Array.Empty<DailyVolumeHistory>();
        }
    }

    private IReadOnlyList<HourlyApplicationHistory> GetHourlyApplicationHistory(int days)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<HourlyApplicationHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetHourlyApplicationHistory(days);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取 SQLite 每小时应用历史失败。", exception);
            return Array.Empty<HourlyApplicationHistory>();
        }
    }

    private IReadOnlyList<DailyRuntimeHistory> GetRuntimeHistory(int days)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<DailyRuntimeHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetRuntimeHistory(days);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取每日监控运行时长失败。", exception);
            return Array.Empty<DailyRuntimeHistory>();
        }
    }

    private IReadOnlyList<DailyApplicationHistory> GetDailyApplicationHistory(DateOnly date)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<DailyApplicationHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetDailyApplicationHistory(date);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取每日应用明细失败。", exception);
            return Array.Empty<DailyApplicationHistory>();
        }
    }

    private IReadOnlyList<DailyPhysicalDiskIoHistory> GetDailyPhysicalDiskHistory(int days)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<DailyPhysicalDiskIoHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetDailyPhysicalDiskHistory(days);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取每日物理磁盘实际 I/O 历史失败。", exception);
            return Array.Empty<DailyPhysicalDiskIoHistory>();
        }
    }

    private IReadOnlyList<HourlyPhysicalDiskIoHistory> GetHourlyPhysicalDiskHistory(int days)
    {
        if (!_databaseAvailable)
        {
            return Array.Empty<HourlyPhysicalDiskIoHistory>();
        }

        try
        {
            TrySaveSnapshot();
            return _repository.GetHourlyPhysicalDiskHistory(days);
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取每小时物理磁盘实际 I/O 历史失败。", exception);
            return Array.Empty<HourlyPhysicalDiskIoHistory>();
        }
    }

    private async Task PersistLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            TryUpdateIoValidation();
            TrySaveSnapshot();
        }
    }

    private async Task SmartLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            TryRefreshDiskHealth();
        }
    }

    private void TrySaveSnapshot()
    {
        try
        {
            MonitorSnapshot persistenceSnapshot;
            lock (_statusLock)
            {
                persistenceSnapshot = _aggregator.CreatePersistenceSnapshot(
                    _isMonitoring,
                    _statusCode,
                    _statusMessage);
            }

            _repository.SaveSnapshot(
                EnrichSnapshot(persistenceSnapshot with
                {
                    PhysicalDisks = _physicalAggregator.CreateSnapshots(),
                    IoHealth = CreateIoHealthSnapshot()
                }),
                _aggregator.CreateHourlySnapshots(),
                _physicalAggregator.CreateHourlySnapshots());
            RecordRuntimeSample();
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("保存 SQLite 统计快照失败。", exception);
        }
    }

    private void RecordRuntimeSample()
    {
        if (!_databaseAvailable)
        {
            return;
        }

        var now = BeijingTime.Now;
        var date = BeijingTime.GetDate(now);
        long incrementSeconds = 0;
        if (_lastRuntimeSampleAt is DateTimeOffset previous && _runtimeSampleDate == date)
        {
            // 正常保存间隔约 5 秒。超过 30 秒通常表示休眠或服务停顿，不计入监控工作时长。
            incrementSeconds = (long)Math.Clamp(
                (now - previous).TotalSeconds,
                0,
                30);
        }

        _repository.AddRuntimeSample(date, now, incrementSeconds);
        _runtimeSampleDate = date;
        _lastRuntimeSampleAt = now;
    }

    private void OnMonitorFaulted(object? sender, Exception exception)
    {
        SetStatus(false, "monitor_error", "后台采集意外停止，请查看监控服务日志");
        ServiceLogger.Write("ETW 采集线程意外停止。", exception);
    }

    private IoMonitorHealthSnapshot? CreateIoHealthSnapshot()
    {
        var monitor = _diskMonitor;
        if (monitor is null)
        {
            return null;
        }

        IoCrossValidationSnapshot validation;
        lock (_ioValidationLock)
        {
            validation = _ioValidation;
        }

        return monitor.CreateHealthSnapshot(validation);
    }

    private void TryUpdateIoValidation()
    {
        try
        {
            var result = _physicalIoCrossValidator.Update(
                BeijingTime.Now,
                _physicalAggregator.CreateSnapshots(),
                _performanceCounterReader.Read());
            lock (_ioValidationLock)
            {
                _ioValidation = result;
            }

            _ioValidationUnavailableLogged = false;
        }
        catch (Exception exception) when (
            exception is ManagementException or UnauthorizedAccessException or InvalidOperationException)
        {
            lock (_ioValidationLock)
            {
                _ioValidation = IoCrossValidationSnapshot.Unavailable(
                    "Windows PhysicalDisk 性能计数器读取失败，ETW 正式统计仍继续运行");
            }

            if (!_ioValidationUnavailableLogged)
            {
                ServiceLogger.Write("物理磁盘交叉校验暂不可用；后续将继续自动重试。", exception);
                _ioValidationUnavailableLogged = true;
            }
        }
    }

    private MonitorSnapshot EnrichSnapshot(MonitorSnapshot snapshot)
    {
        EnsureCumulativeBaseline(snapshot.LocalDate);

        IReadOnlyList<PhysicalDiskHealthSnapshot> health;
        lock (_diskHealthLock)
        {
            health = _diskHealth;
        }

        IReadOnlyDictionary<string, VolumeCumulativeTotals> previousTotals;
        lock (_cumulativeLock)
        {
            previousTotals = _previousTotals;
        }

        var volumes = snapshot.Volumes.ToDictionary(
            item => item.VolumeId,
            item => item,
            StringComparer.OrdinalIgnoreCase);
        foreach (var disk in health)
        {
            foreach (var volumeId in disk.VolumeIds)
            {
                volumes.TryAdd(
                    volumeId,
                    new VolumeIoSnapshot(
                        volumeId,
                        0,
                        0,
                        Array.Empty<ApplicationIoSnapshot>()));
            }
        }

        var enriched = volumes.Values
            .Select(volume =>
            {
                previousTotals.TryGetValue(volume.VolumeId, out var previous);
                var disk = health.FirstOrDefault(item => item.VolumeIds.Any(volumeId =>
                    string.Equals(volumeId, volume.VolumeId, StringComparison.OrdinalIgnoreCase)));
                return volume with
                {
                    CumulativeReadBytes = SafeAdd(previous?.ReadBytes ?? 0, volume.ReadBytes),
                    CumulativeWriteBytes = SafeAdd(previous?.WriteBytes ?? 0, volume.WriteBytes),
                    PhysicalDisk = disk
                };
            })
            .OrderBy(item => item.VolumeId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var physicalDisks = (snapshot.PhysicalDisks ?? Array.Empty<PhysicalDiskIoSnapshot>())
            .Select(item =>
            {
                var disk = health.FirstOrDefault(candidate =>
                    TryParseDiskNumber(candidate.DeviceId) == item.DiskNumber);
                return item with { DiskName = disk?.Model ?? item.DiskName };
            })
            .OrderBy(item => item.DiskNumber)
            .ToArray();

        return snapshot with
        {
            Volumes = enriched,
            PhysicalDisks = physicalDisks,
            ProtocolVersion = MonitorProtocol.CurrentVersion,
            ServiceVersion = ProjectIdentity.Version
        };
    }

    private void TryRefreshDiskHealth()
    {
        try
        {
            var health = _smartReader.ReadAll();
            lock (_diskHealthLock)
            {
                _diskHealth = health;
            }

            if (_lastLoggedSmartDiskCount != health.Count)
            {
                _lastLoggedSmartDiskCount = health.Count;
                ServiceLogger.Write($"SMART/健康信息已刷新：{health.Count} 块物理磁盘。");
            }
        }
        catch (Exception exception)
        {
            ServiceLogger.Write("读取 SMART/健康信息失败，实时 I/O 监控仍继续运行。", exception);
        }
    }

    private void EnsureCumulativeBaseline(DateOnly date)
    {
        if (!_databaseAvailable)
        {
            return;
        }

        lock (_cumulativeLock)
        {
            if (_cumulativeBaselineDate == date)
            {
                return;
            }

            _previousTotals = _repository.GetCumulativeTotalsBefore(date)
                .ToDictionary(
                    item => item.VolumeId,
                    item => item,
                    StringComparer.OrdinalIgnoreCase);
            _cumulativeBaselineDate = date;
        }
    }

    private void RefreshCumulativeBaseline(DateOnly date)
    {
        lock (_cumulativeLock)
        {
            _previousTotals = _repository.GetCumulativeTotalsBefore(date)
                .ToDictionary(
                    item => item.VolumeId,
                    item => item,
                    StringComparer.OrdinalIgnoreCase);
            _cumulativeBaselineDate = date;
        }
    }

    private static long SafeAdd(long left, long right)
    {
        left = Math.Max(0, left);
        right = Math.Max(0, right);
        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }

    private static int? TryParseDiskNumber(string? deviceId) =>
        int.TryParse(deviceId, out var diskNumber) && diskNumber >= 0
            ? diskNumber
            : null;

    private void SetStatus(bool isMonitoring, string code, string message)
    {
        lock (_statusLock)
        {
            _isMonitoring = isMonitoring;
            _statusCode = code;
            _statusMessage = message;
        }
    }
}
