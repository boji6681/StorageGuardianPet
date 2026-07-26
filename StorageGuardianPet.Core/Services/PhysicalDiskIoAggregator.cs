// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 线程安全的 Windows 磁盘层实际 I/O 汇总器。
/// 与应用逻辑 I/O 分开保存，避免把缓存命中的逻辑读取误认为硬盘介质读取。
/// </summary>
public sealed class PhysicalDiskIoAggregator
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<int, IoBucket> _disks = [];
    private readonly Dictionary<int, Dictionary<int, IoBucket>> _hourlyDisks = [];
    private DateOnly _localDate;

    public PhysicalDiskIoAggregator(DateOnly? initialDate = null)
    {
        _localDate = initialDate ?? BeijingTime.Today;
    }

    public void Record(
        int diskNumber,
        long readBytes,
        long writeBytes,
        DateTimeOffset timestamp)
    {
        if (diskNumber < 0 || readBytes < 0 || writeBytes < 0 ||
            readBytes == 0 && writeBytes == 0)
        {
            return;
        }

        var eventDate = BeijingTime.GetDate(timestamp);
        lock (_syncRoot)
        {
            ResetIfDateChanged(eventDate);
            Add(_disks, diskNumber, readBytes, writeBytes);

            var eventHour = BeijingTime.GetHour(timestamp);
            if (!_hourlyDisks.TryGetValue(eventHour, out var hourly))
            {
                hourly = [];
                _hourlyDisks[eventHour] = hourly;
            }

            Add(hourly, diskNumber, readBytes, writeBytes);
        }
    }

    public IReadOnlyList<PhysicalDiskIoSnapshot> CreateSnapshots()
    {
        lock (_syncRoot)
        {
            ResetIfDateChanged(BeijingTime.Today);
            return _disks
                .OrderBy(item => item.Key)
                .Select(item => new PhysicalDiskIoSnapshot(
                    _localDate,
                    item.Key,
                    item.Value.ReadBytes,
                    item.Value.WriteBytes))
                .ToArray();
        }
    }

    public IReadOnlyList<HourlyPhysicalDiskIoSnapshot> CreateHourlySnapshots()
    {
        lock (_syncRoot)
        {
            ResetIfDateChanged(BeijingTime.Today);
            return _hourlyDisks
                .OrderBy(item => item.Key)
                .SelectMany(hour => hour.Value
                    .OrderBy(item => item.Key)
                    .Select(disk => new HourlyPhysicalDiskIoSnapshot(
                        _localDate,
                        hour.Key,
                        disk.Key,
                        disk.Value.ReadBytes,
                        disk.Value.WriteBytes)))
                .ToArray();
        }
    }

    public void Restore(IReadOnlyList<PhysicalDiskIoSnapshot> snapshots)
    {
        lock (_syncRoot)
        {
            _disks.Clear();
            _hourlyDisks.Clear();
            var matching = snapshots.Where(item => item.Date == BeijingTime.Today).ToArray();
            _localDate = matching.FirstOrDefault()?.Date ?? BeijingTime.Today;
            foreach (var disk in matching)
            {
                _disks[disk.DiskNumber] = new IoBucket
                {
                    ReadBytes = Math.Max(0, disk.ReadBytes),
                    WriteBytes = Math.Max(0, disk.WriteBytes)
                };
            }
        }
    }

    public void RestoreHourly(IReadOnlyList<HourlyPhysicalDiskIoSnapshot> snapshots)
    {
        lock (_syncRoot)
        {
            foreach (var disk in snapshots.Where(item => item.Date == _localDate))
            {
                var hour = Math.Clamp(disk.Hour, 0, 23);
                if (!_hourlyDisks.TryGetValue(hour, out var hourly))
                {
                    hourly = [];
                    _hourlyDisks[hour] = hourly;
                }

                hourly[disk.DiskNumber] = new IoBucket
                {
                    ReadBytes = Math.Max(0, disk.ReadBytes),
                    WriteBytes = Math.Max(0, disk.WriteBytes)
                };
            }
        }
    }

    private static void Add(
        IDictionary<int, IoBucket> disks,
        int diskNumber,
        long readBytes,
        long writeBytes)
    {
        if (!disks.TryGetValue(diskNumber, out var bucket))
        {
            bucket = new IoBucket();
            disks[diskNumber] = bucket;
        }

        bucket.ReadBytes = SafeAdd(bucket.ReadBytes, readBytes);
        bucket.WriteBytes = SafeAdd(bucket.WriteBytes, writeBytes);
    }

    private void ResetIfDateChanged(DateOnly date)
    {
        if (date == _localDate)
        {
            return;
        }

        _disks.Clear();
        _hourlyDisks.Clear();
        _localDate = date;
    }

    private static long SafeAdd(long current, long increment) =>
        current > long.MaxValue - increment ? long.MaxValue : current + increment;

    private sealed class IoBucket
    {
        public long ReadBytes { get; set; }

        public long WriteBytes { get; set; }
    }
}
