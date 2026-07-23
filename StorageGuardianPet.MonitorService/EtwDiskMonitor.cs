// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.MonitorService;

/// <summary>
/// 使用 Windows 内核 ETW 捕获文件读写发起事件，并关联卷路径和进程。
/// 这里统计应用请求的逻辑 I/O，避免物理磁盘完成事件被错误归入 System。
/// </summary>
internal sealed class EtwDiskMonitor : IDisposable
{
    private const string SessionName = "StorageGuardianPet-Kernel-Disk-Monitor";
    private readonly DailyIoAggregator _aggregator;
    private readonly VolumePathResolver _volumeResolver = new();
    private readonly ProcessMetadataResolver _processResolver = new();
    private TraceEventSession? _session;
    private Task? _processingTask;

    public EtwDiskMonitor(DailyIoAggregator aggregator)
    {
        _aggregator = aggregator;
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
            StopOnDispose = true
        };

        try
        {
            session.EnableKernelProvider(
                KernelTraceEventParser.Keywords.DiskFileIO |
                KernelTraceEventParser.Keywords.FileIO |
                KernelTraceEventParser.Keywords.FileIOInit |
                KernelTraceEventParser.Keywords.Process);

            session.Source.Kernel.ProcessStartGroup += _processResolver.OnProcessStart;
            session.Source.Kernel.ProcessEndGroup += _processResolver.OnProcessStop;
            session.Source.Kernel.FileIORead += OnFileRead;
            session.Source.Kernel.FileIOWrite += OnFileWrite;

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

    private void OnFileRead(FileIOReadWriteTraceData data) => Record(data, isRead: true);

    private void OnFileWrite(FileIOReadWriteTraceData data) => Record(data, isRead: false);

    private void Record(FileIOReadWriteTraceData data, bool isRead)
    {
        if (data.IoSize <= 0)
        {
            return;
        }

        var volumeId = _volumeResolver.ResolveVolumeId(data.FileName);
        if (volumeId is null)
        {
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
}
