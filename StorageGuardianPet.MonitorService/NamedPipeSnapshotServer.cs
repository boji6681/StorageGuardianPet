// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.MonitorService;

internal sealed class NamedPipeSnapshotServer : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Func<MonitorSnapshot> _snapshotFactory;
    private readonly Func<int, IReadOnlyList<DailyVolumeHistory>> _historyFactory;
    private readonly Func<int, IReadOnlyList<HourlyApplicationHistory>> _hourlyHistoryFactory;
    private readonly Func<int, IReadOnlyList<DailyRuntimeHistory>> _runtimeHistoryFactory;
    private readonly Func<DateOnly, IReadOnlyList<DailyApplicationHistory>> _dailyAppHistoryFactory;
    private readonly Func<int, IReadOnlyList<DailyPhysicalDiskIoHistory>> _dailyPhysicalHistoryFactory;
    private readonly Func<int, IReadOnlyList<HourlyPhysicalDiskIoHistory>> _hourlyPhysicalHistoryFactory;
    private Task? _serverTask;

    public NamedPipeSnapshotServer(
        Func<MonitorSnapshot> snapshotFactory,
        Func<int, IReadOnlyList<DailyVolumeHistory>> historyFactory,
        Func<int, IReadOnlyList<HourlyApplicationHistory>> hourlyHistoryFactory,
        Func<int, IReadOnlyList<DailyRuntimeHistory>> runtimeHistoryFactory,
        Func<DateOnly, IReadOnlyList<DailyApplicationHistory>> dailyAppHistoryFactory,
        Func<int, IReadOnlyList<DailyPhysicalDiskIoHistory>> dailyPhysicalHistoryFactory,
        Func<int, IReadOnlyList<HourlyPhysicalDiskIoHistory>> hourlyPhysicalHistoryFactory)
    {
        _snapshotFactory = snapshotFactory;
        _historyFactory = historyFactory;
        _hourlyHistoryFactory = hourlyHistoryFactory;
        _runtimeHistoryFactory = runtimeHistoryFactory;
        _dailyAppHistoryFactory = dailyAppHistoryFactory;
        _dailyPhysicalHistoryFactory = dailyPhysicalHistoryFactory;
        _hourlyPhysicalHistoryFactory = hourlyPhysicalHistoryFactory;
    }

    public void Start(CancellationToken cancellationToken)
    {
        _serverTask = Task.Run(() => RunAsync(cancellationToken), CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (_serverTask is null)
        {
            return;
        }

        try
        {
            await _serverTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 正常停止。
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var pipe = CreatePipe();
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                await HandleClientAsync(pipe, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (IOException exception)
            {
                ServiceLogger.Write("命名管道客户端连接中断。", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                ServiceLogger.Write("当前账户无权创建监控通信管道。", exception);
                break;
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(pipe, Encoding.UTF8, true, 1024, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true)
        {
            AutoFlush = true
        };

        var command = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        string json;
        if (string.Equals(command, "snapshot", StringComparison.OrdinalIgnoreCase))
        {
            json = JsonSerializer.Serialize(_snapshotFactory(), JsonOptions);
        }
        else if (command?.StartsWith("history:", StringComparison.OrdinalIgnoreCase) == true &&
                  int.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var days))
        {
            json = JsonSerializer.Serialize(_historyFactory(days), JsonOptions);
        }
        else if (command?.StartsWith("hourly-app-history:", StringComparison.OrdinalIgnoreCase) == true &&
                 int.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var hourlyDays))
        {
            json = JsonSerializer.Serialize(_hourlyHistoryFactory(hourlyDays), JsonOptions);
        }
        else if (command?.StartsWith("runtime-history:", StringComparison.OrdinalIgnoreCase) == true &&
                 int.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var runtimeDays))
        {
            json = JsonSerializer.Serialize(_runtimeHistoryFactory(runtimeDays), JsonOptions);
        }
        else if (command?.StartsWith("daily-app-history:", StringComparison.OrdinalIgnoreCase) == true &&
                 DateOnly.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var reportDate))
        {
            json = JsonSerializer.Serialize(_dailyAppHistoryFactory(reportDate), JsonOptions);
        }
        else if (command?.StartsWith("daily-physical-history:", StringComparison.OrdinalIgnoreCase) == true &&
                 int.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var physicalDays))
        {
            json = JsonSerializer.Serialize(_dailyPhysicalHistoryFactory(physicalDays), JsonOptions);
        }
        else if (command?.StartsWith("hourly-physical-history:", StringComparison.OrdinalIgnoreCase) == true &&
                 int.TryParse(command.Split(':', 2).ElementAtOrDefault(1), out var hourlyPhysicalDays))
        {
            json = JsonSerializer.Serialize(
                _hourlyPhysicalHistoryFactory(hourlyPhysicalDays),
                JsonOptions);
        }
        else
        {
            return;
        }

        await writer.WriteLineAsync(json).ConfigureAwait(false);
    }

    private static NamedPipeServerStream CreatePipe()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
            PipeAccessRights.ReadWrite,
            AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        return NamedPipeServerStreamAcl.Create(
            MonitorPipeClient.PipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            0,
            0,
            security);
    }
}
