// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 线程安全的按日、按卷、按应用读写汇总器。
/// ETW 采集线程写入，命名管道线程读取快照。
/// </summary>
public sealed class DailyIoAggregator
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, VolumeBucket> _volumes =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Dictionary<string, VolumeBucket>> _hourlyVolumes = [];
    private DateOnly _localDate;

    public DailyIoAggregator(DateOnly? initialDate = null)
    {
        _localDate = initialDate ?? BeijingTime.Today;
    }

    public void Record(
        string volumeId,
        ProcessDescriptor process,
        long readBytes,
        long writeBytes,
        DateTimeOffset timestamp)
    {
        if (string.IsNullOrWhiteSpace(volumeId) || readBytes < 0 || writeBytes < 0)
        {
            return;
        }

        if (readBytes == 0 && writeBytes == 0)
        {
            return;
        }

        var normalizedVolumeId = NormalizeVolumeId(volumeId);
        var eventDate = BeijingTime.GetDate(timestamp);

        lock (_syncRoot)
        {
            ResetIfDateChanged(eventDate);

            AddToBuckets(_volumes, normalizedVolumeId, process, readBytes, writeBytes);

            var eventHour = BeijingTime.GetHour(timestamp);
            if (!_hourlyVolumes.TryGetValue(eventHour, out var hourlyVolumes))
            {
                hourlyVolumes = new Dictionary<string, VolumeBucket>(StringComparer.OrdinalIgnoreCase);
                _hourlyVolumes[eventHour] = hourlyVolumes;
            }

            AddToBuckets(hourlyVolumes, normalizedVolumeId, process, readBytes, writeBytes);
        }
    }

    public MonitorSnapshot CreateSnapshot(bool isMonitoring, string statusCode, string statusMessage)
    {
        lock (_syncRoot)
        {
            ResetIfDateChanged(BeijingTime.Today);

            var volumes = _volumes
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .Select(item => CreateVolumeSnapshot(item.Key, item.Value, includeAllApplications: false))
                .ToArray();

            return new MonitorSnapshot(
                BeijingTime.Now,
                _localDate,
                isMonitoring,
                statusCode,
                statusMessage,
                volumes);
        }
    }

    /// <summary>
    /// 创建数据库专用完整快照。与界面快照不同，此快照不会只截取排行前五。
    /// </summary>
    public MonitorSnapshot CreatePersistenceSnapshot(
        bool isMonitoring,
        string statusCode,
        string statusMessage)
    {
        lock (_syncRoot)
        {
            ResetIfDateChanged(BeijingTime.Today);
            return new MonitorSnapshot(
                BeijingTime.Now,
                _localDate,
                isMonitoring,
                statusCode,
                statusMessage,
                _volumes
                    .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(item => CreateVolumeSnapshot(
                        item.Key,
                        item.Value,
                        includeAllApplications: true))
                    .ToArray());
        }
    }

    public IReadOnlyList<HourlyVolumeSnapshot> CreateHourlySnapshots()
    {
        lock (_syncRoot)
        {
            ResetIfDateChanged(BeijingTime.Today);
            return _hourlyVolumes
                .OrderBy(item => item.Key)
                .SelectMany(hour => hour.Value
                    .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(volume => new HourlyVolumeSnapshot(
                        _localDate,
                        hour.Key,
                        volume.Key,
                        volume.Value.ReadBytes,
                        volume.Value.WriteBytes,
                        CreateApplicationSnapshots(volume.Value, includeAllApplications: true))))
                .ToArray();
        }
    }

    /// <summary>
    /// 服务重启时恢复 SQLite 中当天的累计值，避免读写统计归零。
    /// </summary>
    public void Restore(MonitorSnapshot snapshot)
    {
        lock (_syncRoot)
        {
            _volumes.Clear();
            _hourlyVolumes.Clear();
            _localDate = snapshot.LocalDate;

            foreach (var restoredVolume in snapshot.Volumes)
            {
                var volume = new VolumeBucket
                {
                    ReadBytes = Math.Max(0, restoredVolume.ReadBytes),
                    WriteBytes = Math.Max(0, restoredVolume.WriteBytes)
                };

                foreach (var restoredApplication in restoredVolume.Applications)
                {
                    var descriptor = new ProcessDescriptor(
                        restoredApplication.ApplicationKey,
                        restoredApplication.ApplicationName,
                        restoredApplication.ProcessFileName,
                        restoredApplication.ExecutablePath);
                    volume.Applications[restoredApplication.ApplicationKey] = new ApplicationBucket(descriptor)
                    {
                        ReadBytes = Math.Max(0, restoredApplication.ReadBytes),
                        WriteBytes = Math.Max(0, restoredApplication.WriteBytes)
                    };
                }

                _volumes[NormalizeVolumeId(restoredVolume.VolumeId)] = volume;
            }
        }
    }

    /// <summary>
    /// 服务重启时恢复当天已经保存的小时桶，后续事件可继续在原小时累计。
    /// </summary>
    public void RestoreHourly(IReadOnlyList<HourlyVolumeSnapshot> snapshots)
    {
        lock (_syncRoot)
        {
            foreach (var restoredVolume in snapshots.Where(item => item.Date == _localDate))
            {
                var hour = Math.Clamp(restoredVolume.Hour, 0, 23);
                if (!_hourlyVolumes.TryGetValue(hour, out var volumes))
                {
                    volumes = new Dictionary<string, VolumeBucket>(StringComparer.OrdinalIgnoreCase);
                    _hourlyVolumes[hour] = volumes;
                }

                var volume = new VolumeBucket
                {
                    ReadBytes = Math.Max(0, restoredVolume.ReadBytes),
                    WriteBytes = Math.Max(0, restoredVolume.WriteBytes)
                };
                foreach (var restoredApplication in restoredVolume.Applications)
                {
                    var descriptor = new ProcessDescriptor(
                        restoredApplication.ApplicationKey,
                        restoredApplication.ApplicationName,
                        restoredApplication.ProcessFileName,
                        restoredApplication.ExecutablePath);
                    volume.Applications[restoredApplication.ApplicationKey] = new ApplicationBucket(descriptor)
                    {
                        ReadBytes = Math.Max(0, restoredApplication.ReadBytes),
                        WriteBytes = Math.Max(0, restoredApplication.WriteBytes)
                    };
                }

                volumes[NormalizeVolumeId(restoredVolume.VolumeId)] = volume;
            }
        }
    }

    private static VolumeIoSnapshot CreateVolumeSnapshot(
        string volumeId,
        VolumeBucket bucket,
        bool includeAllApplications)
    {
        return new VolumeIoSnapshot(
            volumeId,
            bucket.ReadBytes,
            bucket.WriteBytes,
            CreateApplicationSnapshots(bucket, includeAllApplications));
    }

    private static IReadOnlyList<ApplicationIoSnapshot> CreateApplicationSnapshots(
        VolumeBucket bucket,
        bool includeAllApplications)
    {
        if (includeAllApplications)
        {
            return bucket.Applications.Values
                .OrderBy(item => item.Descriptor.ApplicationName, StringComparer.OrdinalIgnoreCase)
                .Select(CreateApplicationSnapshot)
                .ToArray();
        }

        // 界面通信只保留读、写前五名的并集，避免传输无限增长的数据。
        var topReads = bucket.Applications.Values
            .OrderByDescending(item => item.ReadBytes)
            .Take(5);
        var topWrites = bucket.Applications.Values
            .OrderByDescending(item => item.WriteBytes)
            .Take(5);
        var topApplications = topReads
            .Concat(topWrites)
            .DistinctBy(item => item.Descriptor.ApplicationKey, StringComparer.OrdinalIgnoreCase)
            .Select(CreateApplicationSnapshot)
            .ToArray();
        return topApplications;
    }

    private static ApplicationIoSnapshot CreateApplicationSnapshot(ApplicationBucket item) =>
        new(
            item.Descriptor.ApplicationKey,
            item.Descriptor.ApplicationName,
            item.Descriptor.ProcessFileName,
            item.Descriptor.ExecutablePath,
            item.ReadBytes,
            item.WriteBytes);

    private static void AddToBuckets(
        IDictionary<string, VolumeBucket> volumes,
        string volumeId,
        ProcessDescriptor process,
        long readBytes,
        long writeBytes)
    {
        if (!volumes.TryGetValue(volumeId, out var volume))
        {
            volume = new VolumeBucket();
            volumes.Add(volumeId, volume);
        }

        volume.ReadBytes += readBytes;
        volume.WriteBytes += writeBytes;

        var applicationKey = string.IsNullOrWhiteSpace(process.ApplicationKey)
            ? process.ProcessFileName
            : process.ApplicationKey;
        if (!volume.Applications.TryGetValue(applicationKey, out var application))
        {
            application = new ApplicationBucket(process);
            volume.Applications.Add(applicationKey, application);
        }

        application.ReadBytes += readBytes;
        application.WriteBytes += writeBytes;
    }

    private void ResetIfDateChanged(DateOnly date)
    {
        if (date == _localDate)
        {
            return;
        }

        _volumes.Clear();
        _hourlyVolumes.Clear();
        _localDate = date;
    }

    private static string NormalizeVolumeId(string volumeId)
    {
        var trimmed = volumeId.Trim().TrimEnd('\\').ToUpperInvariant();
        return trimmed.Length == 1 ? trimmed + ":" : trimmed;
    }

    private sealed class VolumeBucket
    {
        public long ReadBytes { get; set; }

        public long WriteBytes { get; set; }

        public Dictionary<string, ApplicationBucket> Applications { get; } =
            new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class ApplicationBucket(ProcessDescriptor descriptor)
    {
        public ProcessDescriptor Descriptor { get; } = descriptor;

        public long ReadBytes { get; set; }

        public long WriteBytes { get; set; }
    }
}
