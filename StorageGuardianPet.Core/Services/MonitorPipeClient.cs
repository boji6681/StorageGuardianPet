// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 桌面宠物与本机后台监控服务之间的只读通信客户端。
/// </summary>
public sealed class MonitorPipeClient
{
    public const string PipeName = "StorageGuardianPet.Monitor.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MonitorSnapshot> GetSnapshotAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await SendCommandAsync(
                "snapshot",
                timeout ?? TimeSpan.FromMilliseconds(650),
                cancellationToken);
            if (string.IsNullOrWhiteSpace(json))
            {
                return MonitorSnapshot.Unavailable("empty_response", "监控服务没有返回有效数据");
            }

            return JsonSerializer.Deserialize<MonitorSnapshot>(json, JsonOptions)
                ?? MonitorSnapshot.Unavailable("invalid_response", "无法解析监控服务数据");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return MonitorSnapshot.Unavailable(
                "service_offline",
                "监控组件尚未运行，程序正在自动连接");
        }
        catch (UnauthorizedAccessException)
        {
            return MonitorSnapshot.Unavailable(
                "access_denied",
                "桌面助手无权连接监控服务，请重新配置监控组件");
        }
        catch (IOException)
        {
            return MonitorSnapshot.Unavailable(
                "service_offline",
                "监控组件尚未运行，程序正在自动连接");
        }
    }

    public async Task<IReadOnlyList<DailyVolumeHistory>> GetHistoryAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var json = await SendCommandAsync(
                $"history:{safeDays}",
                TimeSpan.FromSeconds(3),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<DailyVolumeHistory>()
                : JsonSerializer.Deserialize<DailyVolumeHistory[]>(json, JsonOptions)
                  ?? Array.Empty<DailyVolumeHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<DailyVolumeHistory>();
        }
    }

    public async Task<IReadOnlyList<HourlyApplicationHistory>> GetHourlyApplicationHistoryAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var json = await SendCommandAsync(
                $"hourly-app-history:{safeDays}",
                TimeSpan.FromSeconds(5),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<HourlyApplicationHistory>()
                : JsonSerializer.Deserialize<HourlyApplicationHistory[]>(json, JsonOptions)
                  ?? Array.Empty<HourlyApplicationHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<HourlyApplicationHistory>();
        }
    }

    public async Task<IReadOnlyList<DailyRuntimeHistory>> GetRuntimeHistoryAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var json = await SendCommandAsync(
                $"runtime-history:{safeDays}",
                TimeSpan.FromSeconds(3),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<DailyRuntimeHistory>()
                : JsonSerializer.Deserialize<DailyRuntimeHistory[]>(json, JsonOptions)
                  ?? Array.Empty<DailyRuntimeHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<DailyRuntimeHistory>();
        }
    }

    public async Task<IReadOnlyList<DailyApplicationHistory>> GetDailyApplicationHistoryAsync(
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await SendCommandAsync(
                $"daily-app-history:{date:yyyy-MM-dd}",
                TimeSpan.FromSeconds(5),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<DailyApplicationHistory>()
                : JsonSerializer.Deserialize<DailyApplicationHistory[]>(json, JsonOptions)
                  ?? Array.Empty<DailyApplicationHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<DailyApplicationHistory>();
        }
    }

    public async Task<IReadOnlyList<DailyPhysicalDiskIoHistory>> GetDailyPhysicalDiskHistoryAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var json = await SendCommandAsync(
                $"daily-physical-history:{safeDays}",
                TimeSpan.FromSeconds(5),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<DailyPhysicalDiskIoHistory>()
                : JsonSerializer.Deserialize<DailyPhysicalDiskIoHistory[]>(json, JsonOptions)
                  ?? Array.Empty<DailyPhysicalDiskIoHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<DailyPhysicalDiskIoHistory>();
        }
    }

    public async Task<IReadOnlyList<HourlyPhysicalDiskIoHistory>> GetHourlyPhysicalDiskHistoryAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var safeDays = Math.Clamp(days, 1, 3650);
            var json = await SendCommandAsync(
                $"hourly-physical-history:{safeDays}",
                TimeSpan.FromSeconds(5),
                cancellationToken);
            return string.IsNullOrWhiteSpace(json)
                ? Array.Empty<HourlyPhysicalDiskIoHistory>()
                : JsonSerializer.Deserialize<HourlyPhysicalDiskIoHistory[]>(json, JsonOptions)
                  ?? Array.Empty<HourlyPhysicalDiskIoHistory>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<HourlyPhysicalDiskIoHistory>();
        }
    }

    private static async Task<string?> SendCommandAsync(
        string command,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        await using var pipe = new NamedPipeClientStream(
            ".",
            PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);
        await pipe.ConnectAsync(timeoutSource.Token).ConfigureAwait(false);

        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true)
        {
            AutoFlush = true
        };
        using var reader = new StreamReader(pipe, Encoding.UTF8, true, 1024, leaveOpen: true);

        await writer.WriteLineAsync(command).ConfigureAwait(false);
        return await reader.ReadLineAsync(timeoutSource.Token).ConfigureAwait(false);
    }
}
