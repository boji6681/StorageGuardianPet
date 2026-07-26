// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 生成可用于设备规则复核的本地诊断文档。序列号默认只保留末四位并附带短哈希，
/// 避免用户在提交诊断文件时意外公开完整硬盘序列号。
/// </summary>
public static class DiskDiagnosticDocumentBuilder
{
    public static string CreateJson(
        PhysicalDiskHealthSnapshot disk,
        string? volumeId,
        IoMonitorHealthSnapshot? ioHealth = null,
        DateTimeOffset? generatedAt = null)
    {
        ArgumentNullException.ThrowIfNull(disk);
        var document = new
        {
            schemaVersion = 1,
            application = "Storage Guardian Pet",
            applicationVersion = ProjectIdentity.Version,
            generatedAt = (generatedAt ?? BeijingTime.Now).ToString("O"),
            volumeId,
            device = new
            {
                disk.DeviceId,
                disk.Manufacturer,
                disk.Model,
                disk.FirmwareVersion,
                serialNumber = MaskSerialNumber(disk.SerialNumber),
                serialHash = HashSerialNumber(disk.SerialNumber),
                disk.MediaType,
                disk.BusType,
                disk.InterfaceDescription,
                disk.CurrentTransferMode,
                disk.MaximumTransferMode,
                disk.SpindleSpeedRpm,
                disk.TemperatureCelsius,
                disk.WearPercent,
                disk.PowerOnHours,
                disk.PowerCycleCount,
                disk.LifetimeReadBytes,
                disk.LifetimeWriteBytes,
                disk.LifetimeReadDisplayGigabytes,
                disk.LifetimeWriteDisplayGigabytes,
                disk.HealthState,
                disk.HealthDetail,
                disk.MatchedRuleId,
                disk.RulePackVersion
            },
            evidence = disk.Evidence ?? Array.Empty<DiskFieldEvidence>(),
            ataSmartAttributes = disk.RawSmartAttributes ??
                                 Array.Empty<AtaSmartAttributeSnapshot>(),
            ioMonitoring = ioHealth,
            note = "SMART raw 值仅供规则验证；未匹配规则的厂商属性不得直接推断单位。"
        };

        return JsonSerializer.Serialize(document, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    public static string MaskSerialNumber(string? serialNumber)
    {
        if (string.IsNullOrWhiteSpace(serialNumber))
        {
            return "--";
        }

        var normalized = serialNumber.Trim();
        return normalized.Length <= 4
            ? new string('*', normalized.Length)
            : $"{new string('*', Math.Min(8, normalized.Length - 4))}{normalized[^4..]}";
    }

    private static string? HashSerialNumber(string? serialNumber)
    {
        if (string.IsNullOrWhiteSpace(serialNumber))
        {
            return null;
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(serialNumber.Trim()));
        return Convert.ToHexString(bytes.AsSpan(0, 8));
    }
}
