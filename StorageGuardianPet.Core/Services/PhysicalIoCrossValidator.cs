// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 使用独立的 Windows PhysicalDisk 原始性能计数器，对 ETW DiskIO 的时间窗口增量进行交叉校验。
/// 性能计数器只作为可信度证据，正式统计仍以逐事件的 ETW DiskIO 为准。
/// </summary>
public sealed class PhysicalIoCrossValidator
{
    private const long DefaultMinimumActivityBytes = 4L * 1024 * 1024;
    private static readonly TimeSpan DefaultValidationWindow = TimeSpan.FromSeconds(20);
    private readonly TimeSpan _validationWindow;
    private readonly long _minimumActivityBytes;
    private Baseline? _baseline;
    private IoCrossValidationSnapshot _lastResult =
        IoCrossValidationSnapshot.WarmingUp("正在建立独立性能计数器基线");

    public PhysicalIoCrossValidator(
        TimeSpan? validationWindow = null,
        long minimumActivityBytes = DefaultMinimumActivityBytes)
    {
        _validationWindow = validationWindow ?? DefaultValidationWindow;
        _minimumActivityBytes = Math.Max(1, minimumActivityBytes);
    }

    public IoCrossValidationSnapshot Update(
        DateTimeOffset sampledAt,
        IReadOnlyList<PhysicalDiskIoSnapshot> etwCumulative,
        IReadOnlyList<PhysicalDiskCounterSample> counterCumulative)
    {
        ArgumentNullException.ThrowIfNull(etwCumulative);
        ArgumentNullException.ThrowIfNull(counterCumulative);

        if (counterCumulative.Count == 0)
        {
            _baseline = null;
            _lastResult = IoCrossValidationSnapshot.Unavailable(
                "Windows PhysicalDisk 性能计数器暂不可用，ETW 正式统计仍继续运行");
            return _lastResult;
        }

        var current = CreateBaseline(sampledAt, etwCumulative, counterCumulative);
        if (_baseline is null)
        {
            _baseline = current;
            _lastResult = IoCrossValidationSnapshot.WarmingUp(
                $"交叉校验预热中，约 {Math.Ceiling(_validationWindow.TotalSeconds)} 秒后生成首个结果");
            return _lastResult;
        }

        if (sampledAt - _baseline.SampledAt < _validationWindow)
        {
            return _lastResult;
        }

        var comparisons = new List<PhysicalDiskIoCounterComparison>();
        foreach (var diskNumber in current.Counters.Keys.Order())
        {
            if (!_baseline.Counters.TryGetValue(diskNumber, out var previousCounter) ||
                !current.Etw.TryGetValue(diskNumber, out var currentEtw) ||
                !_baseline.Etw.TryGetValue(diskNumber, out var previousEtw))
            {
                continue;
            }

            var currentCounter = current.Counters[diskNumber];
            if (!TryDelta(currentEtw.ReadBytes, previousEtw.ReadBytes, out var etwRead) ||
                !TryDelta(currentEtw.WriteBytes, previousEtw.WriteBytes, out var etwWrite) ||
                !TryDelta(currentCounter.ReadBytes, previousCounter.ReadBytes, out var counterRead) ||
                !TryDelta(currentCounter.WriteBytes, previousCounter.WriteBytes, out var counterWrite))
            {
                // 服务重启、计数器重建或设备重新插拔会让累计值回退，本窗口放弃比较并重新建基线。
                continue;
            }

            var etwTotal = SafeAdd(etwRead, etwWrite);
            var counterTotal = SafeAdd(counterRead, counterWrite);
            var difference = Math.Abs((double)etwTotal - counterTotal) /
                             Math.Max(1d, Math.Max(etwTotal, counterTotal));
            comparisons.Add(new PhysicalDiskIoCounterComparison(
                diskNumber,
                etwRead,
                etwWrite,
                counterRead,
                counterWrite,
                Math.Clamp(difference, 0d, 1d)));
        }

        _baseline = current;
        if (comparisons.Count == 0)
        {
            _lastResult = IoCrossValidationSnapshot.WarmingUp(
                "物理磁盘或计数器基线发生变化，正在重新建立校验窗口");
            return _lastResult;
        }

        var etwBytes = comparisons.Aggregate(
            0L,
            (total, item) => SafeAdd(total, SafeAdd(item.EtwReadBytes, item.EtwWriteBytes)));
        var counterBytes = comparisons.Aggregate(
            0L,
            (total, item) => SafeAdd(total, SafeAdd(item.CounterReadBytes, item.CounterWriteBytes)));
        if (Math.Max(etwBytes, counterBytes) < _minimumActivityBytes)
        {
            _lastResult = new IoCrossValidationSnapshot(
                "idle",
                "当前窗口磁盘活动不足 4 MB，等待足够读写量后再判断一致性",
                sampledAt,
                comparisons);
            return _lastResult;
        }

        var overallDifference = Math.Abs((double)etwBytes - counterBytes) /
                                Math.Max(1d, Math.Max(etwBytes, counterBytes));
        var status = overallDifference switch
        {
            <= 0.20 => "consistent",
            <= 0.50 => "review",
            _ => "mismatch"
        };
        var message = status switch
        {
            "consistent" => $"ETW 与独立 PhysicalDisk 计数器基本一致，窗口偏差约 {overallDifference:P0}",
            "review" => $"ETW 与独立计数器存在约 {overallDifference:P0} 偏差，将继续观察后续窗口",
            _ => $"ETW 与独立计数器偏差约 {overallDifference:P0}，请导出诊断并检查事件丢失或设备映射"
        };
        _lastResult = new IoCrossValidationSnapshot(status, message, sampledAt, comparisons);
        return _lastResult;
    }

    private static Baseline CreateBaseline(
        DateTimeOffset sampledAt,
        IEnumerable<PhysicalDiskIoSnapshot> etw,
        IEnumerable<PhysicalDiskCounterSample> counters)
    {
        var counterMap = counters
            .GroupBy(item => item.DiskNumber)
            .ToDictionary(
                item => item.Key,
                item => new IoTotal(
                    item.Max(value => Math.Max(0, value.ReadBytes)),
                    item.Max(value => Math.Max(0, value.WriteBytes))));
        var etwMap = etw
            .GroupBy(item => item.DiskNumber)
            .ToDictionary(
                item => item.Key,
                item => new IoTotal(
                    item.Max(value => Math.Max(0, value.ReadBytes)),
                    item.Max(value => Math.Max(0, value.WriteBytes))));

        // 没有产生 ETW 活动的物理盘仍需要零基线，后续窗口才能识别漏采。
        foreach (var diskNumber in counterMap.Keys)
        {
            etwMap.TryAdd(diskNumber, new IoTotal(0, 0));
        }

        return new Baseline(sampledAt, etwMap, counterMap);
    }

    private static bool TryDelta(long current, long previous, out long delta)
    {
        if (current < previous)
        {
            delta = 0;
            return false;
        }

        delta = current - previous;
        return true;
    }

    private static long SafeAdd(long left, long right) =>
        left > long.MaxValue - right ? long.MaxValue : left + right;

    private sealed record Baseline(
        DateTimeOffset SampledAt,
        IReadOnlyDictionary<int, IoTotal> Etw,
        IReadOnlyDictionary<int, IoTotal> Counters);

    private sealed record IoTotal(long ReadBytes, long WriteBytes);
}
