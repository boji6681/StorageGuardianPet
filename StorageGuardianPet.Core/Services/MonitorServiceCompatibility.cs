// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 主程序与后台监控服务之间的显式协议。旧服务反序列化后协议版本为 0，
/// 因此不能再仅凭“命名管道有数据”误判为当前服务已经安装。
/// </summary>
public static class MonitorProtocol
{
    public const int CurrentVersion = 1;
}

public sealed record MonitorServiceCompatibilityResult(
    bool IsCompatible,
    string Code,
    string Message);

/// <summary>
/// 联合验证 Windows 注册服务、磁盘文件版本和命名管道快照能力。
/// 这是一段无系统副作用的纯逻辑，便于自动回归覆盖旧服务误判场景。
/// </summary>
public static class MonitorServiceCompatibility
{
    public static MonitorServiceCompatibilityResult Evaluate(
        string expectedExecutablePath,
        string? registeredExecutablePath,
        string expectedVersion,
        string? registeredFileVersion,
        MonitorSnapshot snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedExecutablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedVersion);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (string.IsNullOrWhiteSpace(registeredExecutablePath))
        {
            return Incompatible("service_missing", "Windows 中尚未注册监控服务");
        }

        if (!PathsEqual(expectedExecutablePath, registeredExecutablePath))
        {
            return Incompatible("service_path_mismatch", "Windows 当前注册的监控服务仍指向其他便携目录");
        }

        if (!string.Equals(registeredFileVersion, expectedVersion, StringComparison.OrdinalIgnoreCase))
        {
            return Incompatible(
                "service_file_version_mismatch",
                $"Windows 注册服务文件版本为 {DisplayVersion(registeredFileVersion)}，需要 {expectedVersion}");
        }

        if (!snapshot.IsMonitoring)
        {
            return Incompatible("service_not_running", "新版监控服务已注册，但尚未完成启动通信");
        }

        if (!string.Equals(snapshot.ServiceVersion, expectedVersion, StringComparison.OrdinalIgnoreCase))
        {
            return Incompatible(
                "snapshot_version_mismatch",
                $"当前运行服务报告版本 {DisplayVersion(snapshot.ServiceVersion)}，需要 {expectedVersion}");
        }

        if (snapshot.ProtocolVersion < MonitorProtocol.CurrentVersion)
        {
            return Incompatible(
                "protocol_outdated",
                $"当前监控协议版本 {snapshot.ProtocolVersion}，需要 {MonitorProtocol.CurrentVersion}");
        }

        if (snapshot.IoHealth is null)
        {
            return Incompatible("io_health_missing", "当前运行服务没有提供采集校验能力");
        }

        return new MonitorServiceCompatibilityResult(true, "compatible", "监控服务版本与采集协议均已验证");
    }

    public static bool PathsEqual(string left, string right)
    {
        try
        {
            return string.Equals(
                Path.GetFullPath(left.Trim().Trim('"')),
                Path.GetFullPath(right.Trim().Trim('"')),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static MonitorServiceCompatibilityResult Incompatible(string code, string message) =>
        new(false, code, message);

    private static string DisplayVersion(string? version) =>
        string.IsNullOrWhiteSpace(version) ? "旧版/未知" : version;
}

/// <summary>
/// 从 Windows 服务 ImagePath 中提取 EXE 路径；同时支持带引号路径和附加参数。
/// </summary>
public static class WindowsServiceImagePathParser
{
    public static string? ExtractExecutablePath(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return null;
        }

        var expanded = Environment.ExpandEnvironmentVariables(imagePath).Trim();
        string path;
        if (expanded.StartsWith('"'))
        {
            var closingQuote = expanded.IndexOf('"', 1);
            if (closingQuote <= 1)
            {
                return null;
            }

            path = expanded[1..closingQuote];
        }
        else
        {
            var executableEnd = expanded.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (executableEnd < 0)
            {
                return null;
            }

            path = expanded[..(executableEnd + 4)].Trim();
        }

        return path.StartsWith(@"\??\", StringComparison.Ordinal)
            ? path[4..]
            : path;
    }
}
