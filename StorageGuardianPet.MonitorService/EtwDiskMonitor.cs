// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.MonitorService;

/// <summary>
/// 使用 Windows 内核 ETW 同时捕获两种不同口径：
/// FileIO 用于应用请求的逻辑 I/O；DiskIO 用于到达 Windows 磁盘层的实际 I/O。
/// DiskIO 不归属到应用，避免缓存管理器完成事件被错误算到 System 或某个进程。
/// </summary>
internal sealed class EtwDiskMonitor : IDisposable
{
    private const string SessionName = "StorageGuardianPet-Kernel-Disk-Monitor";
    private const int SessionBufferMegabytes = 64;
    private readonly DailyIoAggregator _aggregator;
    private readonly PhysicalDiskIoAggregator _physicalAggregator;
    private readonly VolumePathResolver _volumeResolver = new();
    private readonly ProcessMetadataResolver _processResolver = new();
    private TraceEventSession? _session;
    private Task? _processingTask;
    private readonly DateTimeOffset _startedAt = BeijingTime.Now;
    private long _logicalReadEvents;
    private long _logicalWriteEvents;
    private long _unmappedLogicalEvents;
    private long _physicalReadEvents;
    private long _physicalWriteEvents;

    public EtwDiskMonitor(
        DailyIoAggregator aggregator,
        PhysicalDiskIoAggregator physicalAggregator)
    {
        _aggregator = aggregator;
        _physicalAggregator = physicalAggregator;
    }

    public event EventHandler<Exception>? Faulted;

    public void Start()
    {
        if (_session is not null)
        {
            return;
        }

        var session = new TraceEventSession(SessionName)
        {
            StopOnDispose = true,
            // FileIO 在构建、浏览器和解压等场景中事件密度很高，使用有界的 64 MB
            // 实时缓冲区降低突发负载丢事件概率，同时避免长期服务无限占用内存。
            BufferSizeMB = SessionBufferMegabytes,
            BufferQuantumKB = 64
        };

        try
        {
            session.EnableKernelProvider(
                KernelTraceEventParser.Keywords.DiskIO |
                KernelTraceEventParser.Keywords.DiskFileIO |
                KernelTraceEventParser.Keywords.FileIO |
                KernelTraceEventParser.Keywords.FileIOInit |
                KernelTraceEventParser.Keywords.Process);

            session.Source.Kernel.ProcessStartGroup += _processResolver.OnProcessStart;
            session.Source.Kernel.ProcessEndGroup += _processResolver.OnProcessStop;
            session.Source.Kernel.FileIORead += OnFileRead;
            session.Source.Kernel.FileIOWrite += OnFileWrite;
            session.Source.Kernel.DiskIORead += OnDiskRead;
            session.Source.Kernel.DiskIOWrite += OnDiskWrite;

            _session = session;
            _processingTask = Task.Run(() =>
            {
                try
                {
                    session.Source.Process();
                }
                catch (Exception exception)
                {
                    if (_session is not null)
                    {
                        Faulted?.Invoke(this, exception);
                    }
                }
            });
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        var session = Interlocked.Exchange(ref _session, null);
        if (session is null)
        {
            return;
        }

        session.Source.Kernel.ProcessStartGroup -= _processResolver.OnProcessStart;
        session.Source.Kernel.ProcessEndGroup -= _processResolver.OnProcessStop;
        session.Source.Kernel.FileIORead -= OnFileRead;
        session.Source.Kernel.FileIOWrite -= OnFileWrite;
        session.Source.Kernel.DiskIORead -= OnDiskRead;
        session.Source.Kernel.DiskIOWrite -= OnDiskWrite;
        session.Dispose();

        try
        {
            _processingTask?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
            // 关闭实时会话时 Process() 可能被中断，这是正常停止路径。
        }

        _processingTask = null;
    }

    public IoMonitorHealthSnapshot CreateHealthSnapshot(IoCrossValidationSnapshot validation)
    {
        var session = _session;
        var eventsLost = session is null
            ? 0
            : Math.Max(session.EventsLost, session.Source.EventsLost);
        return new IoMonitorHealthSnapshot(
            _startedAt,
            Interlocked.Read(ref _logicalReadEvents),
            Interlocked.Read(ref _logicalWriteEvents),
            Interlocked.Read(ref _unmappedLogicalEvents),
            Interlocked.Read(ref _physicalReadEvents),
            Interlocked.Read(ref _physicalWriteEvents),
            Math.Max(0, eventsLost),
            SessionBufferMegabytes,
            validation.Status,
            validation.Message,
            validation.ValidatedAt,
            validation.DiskComparisons);
    }

    private void OnFileRead(FileIOReadWriteTraceData data) => Record(data, isRead: true);

    private void OnFileWrite(FileIOReadWriteTraceData data) => Record(data, isRead: false);

    private void OnDiskRead(DiskIOTraceData data) => RecordPhysical(data, isRead: true);

    private void OnDiskWrite(DiskIOTraceData data) => RecordPhysical(data, isRead: false);

    private void Record(FileIOReadWriteTraceData data, bool isRead)
    {
        if (data.IoSize <= 0)
        {
            return;
        }

        if (isRead)
        {
            Interlocked.Increment(ref _logicalReadEvents);
        }
        else
        {
            Interlocked.Increment(ref _logicalWriteEvents);
        }

        var volumeId = _volumeResolver.ResolveVolumeId(data.FileName);
        if (volumeId is null)
        {
            Interlocked.Increment(ref _unmappedLogicalEvents);
            return;
        }

        var process = _processResolver.Resolve(data.ProcessID, data.ProcessName);
        _aggregator.Record(
            volumeId,
            process,
            isRead ? data.IoSize : 0,
            isRead ? 0 : data.IoSize,
            new DateTimeOffset(data.TimeStamp));
    }

    private void RecordPhysical(DiskIOTraceData data, bool isRead)
    {
        if (data.DiskNumber < 0 || data.TransferSize <= 0)
        {
            return;
        }

        if (isRead)
        {
            Interlocked.Increment(ref _physicalReadEvents);
        }
        else
        {
            Interlocked.Increment(ref _physicalWriteEvents);
        }

        _physicalAggregator.Record(
            data.DiskNumber,
            isRead ? data.TransferSize : 0,
            isRead ? 0 : data.TransferSize,
            new DateTimeOffset(data.TimeStamp));
    }
}
