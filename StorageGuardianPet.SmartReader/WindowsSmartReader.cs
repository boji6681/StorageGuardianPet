// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.SmartReader;

/// <summary>
/// 使用 Windows Storage Management WMI 读取物理盘健康与可靠性计数器。
/// 该实现运行在 LocalSystem 监控服务内，不依赖 PowerShell 或第三方驱动。
/// </summary>
public sealed partial class WindowsSmartReader
{
    private const string StorageNamespace = @"\\.\root\Microsoft\Windows\Storage";
    private const string CimNamespace = @"\\.\root\cimv2";

    public IReadOnlyList<PhysicalDiskHealthSnapshot> ReadAll()
    {
        if (!OperatingSystem.IsWindows())
        {
            return Array.Empty<PhysicalDiskHealthSnapshot>();
        }

        var volumesByDisk = ReadVolumeMappings();
        var pnpDevicesByDisk = ReadPnpDeviceMappings();
        var scope = new ManagementScope(StorageNamespace);
        scope.Connect();

        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery(
                "SELECT ObjectId, DeviceId, FriendlyName, SerialNumber, Manufacturer, " +
                "FirmwareVersion, SpindleSpeed, MediaType, BusType, HealthStatus " +
                "FROM MSFT_PhysicalDisk"));
        using var results = searcher.Get();
        var snapshots = new List<PhysicalDiskHealthSnapshot>();

        foreach (ManagementObject disk in results)
        {
            using (disk)
            {
                var deviceId = GetText(disk, "DeviceId") ?? string.Empty;
                var reliability = TryReadReliability(disk);
                var busType = MapBusType(GetInt32(disk, "BusType"));
                var reportedMediaType = MapMediaType(GetInt32(disk, "MediaType"));
                var nvme = string.Equals(busType, "NVMe", StringComparison.OrdinalIgnoreCase)
                    ? WindowsNvmeSmartReader.TryRead(deviceId)
                    : null;
                var nvmeIdentity = string.Equals(busType, "NVMe", StringComparison.OrdinalIgnoreCase)
                    ? WindowsNvmeSmartReader.TryReadIdentity(deviceId)
                    : null;
                var ata = busType is "SATA" or "ATA" or "USB"
                    ? WindowsAtaSmartReader.TryRead(
                        deviceId,
                        preferSat: string.Equals(busType, "USB", StringComparison.OrdinalIgnoreCase),
                        isSolidStateHint: string.Equals(
                            reportedMediaType,
                            "SSD",
                            StringComparison.OrdinalIgnoreCase))
                    : null;
                var pcieLink = string.Equals(busType, "NVMe", StringComparison.OrdinalIgnoreCase) &&
                               pnpDevicesByDisk.TryGetValue(deviceId, out var pnpDeviceId)
                    ? WindowsPcieLinkReader.TryRead(pnpDeviceId)
                    : null;
                var model = nvmeIdentity?.Model ??
                            ata?.Identity.Model ??
                            GetText(disk, "FriendlyName") ??
                            $"物理磁盘 {deviceId}";
                var mediaType = ata?.Identity.IsSolidState switch
                {
                    true => "SSD",
                    false => "HDD",
                    _ => reportedMediaType
                };
                var reportedHealth = MapHealthState(GetInt32(disk, "HealthStatus"));
                var healthState = ata?.Smart?.HealthState ??
                                  NormalizeFallbackHealth(busType, reportedHealth);
                var healthDetail = ata?.Smart?.HealthDetail;
                if (nvme is { CriticalWarning: not 0 } &&
                    healthState == DiskHealthState.Healthy)
                {
                    healthState = DiskHealthState.Warning;
                    healthDetail = $"NVMe Critical Warning 0x{nvme.CriticalWarning:X2}";
                }

                snapshots.Add(new PhysicalDiskHealthSnapshot(
                    deviceId,
                    model,
                    nvmeIdentity?.SerialNumber ??
                    ata?.Identity.SerialNumber ??
                    GetText(disk, "SerialNumber"),
                    mediaType,
                    busType,
                    healthState,
                    nvme?.TemperatureCelsius ??
                    ata?.Smart?.TemperatureCelsius ??
                    reliability.TemperatureCelsius,
                    reliability.TemperatureMaxCelsius,
                    nvme?.PercentageUsed ?? ata?.Smart?.WearPercent,
                    nvme?.PowerOnHours ??
                    ata?.Smart?.PowerOnHours ??
                    reliability.PowerOnHours,
                    reliability.ReadErrorsTotal,
                    reliability.WriteErrorsTotal,
                    volumesByDisk.TryGetValue(deviceId, out var volumes)
                        ? volumes
                        : Array.Empty<string>(),
                    StorageDeviceBrandResolver.Resolve(GetText(disk, "Manufacturer"), model),
                    nvmeIdentity?.FirmwareVersion ??
                    ata?.Identity.FirmwareVersion ??
                    GetText(disk, "FirmwareVersion"),
                    ata?.Identity.SpindleSpeedRpm ??
                    NormalizeSpindleSpeed(GetUInt32(disk, "SpindleSpeed")),
                    PositiveOrNull(nvme?.PowerCycles) ??
                    PositiveOrNull(ata?.Smart?.PowerCycleCount),
                    NvmeHealthLogParser.ConvertDataUnitsToBytes(nvme?.DataUnitsRead ?? 0) ??
                    ConvertAtaHostUnitsToBytes(model, ata?.Smart?.HostReadsRawUnits),
                    NvmeHealthLogParser.ConvertDataUnitsToBytes(nvme?.DataUnitsWritten ?? 0) ??
                    ConvertAtaHostUnitsToBytes(model, ata?.Smart?.HostWritesRawUnits),
                    pcieLink?.CurrentMode ?? ata?.Identity.CurrentTransferMode,
                    pcieLink?.MaximumMode ?? ata?.Identity.MaximumTransferMode,
                    string.Equals(busType, "USB", StringComparison.OrdinalIgnoreCase) && ata is not null
                        ? "USB/UASP → Serial ATA"
                        : null,
                    healthDetail));
            }
        }

        return snapshots
            .OrderBy(item => ParseDeviceNumber(item.DeviceId))
            .ThenBy(item => item.Model, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ReadVolumeMappings()
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var scope = new ManagementScope(CimNamespace);
        scope.Connect();

        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"));
        using var mappings = searcher.Get();
        foreach (ManagementObject mapping in mappings)
        {
            using (mapping)
            {
                var partitionPath = Convert.ToString(
                    mapping["Antecedent"],
                    CultureInfo.InvariantCulture) ?? string.Empty;
                var volumePath = Convert.ToString(
                    mapping["Dependent"],
                    CultureInfo.InvariantCulture) ?? string.Empty;
                var diskMatch = DiskNumberRegex().Match(partitionPath);
                var volumeMatch = VolumeIdRegex().Match(volumePath);
                if (!diskMatch.Success || !volumeMatch.Success)
                {
                    continue;
                }

                var diskId = diskMatch.Groups["disk"].Value;
                var volumeId = volumeMatch.Groups["volume"].Value.ToUpperInvariant();
                if (!result.TryGetValue(diskId, out var volumes))
                {
                    volumes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    result[diskId] = volumes;
                }

                volumes.Add(volumeId);
            }
        }

        return result.ToDictionary(
            item => item.Key,
            item => (IReadOnlyList<string>)item.Value
                .OrderBy(volume => volume, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyDictionary<string, string> ReadPnpDeviceMappings()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var scope = new ManagementScope(CimNamespace);
        scope.Connect();

        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery("SELECT Index, PNPDeviceID FROM Win32_DiskDrive"));
        using var devices = searcher.Get();
        foreach (ManagementObject device in devices)
        {
            using (device)
            {
                var index = GetUInt32(device, "Index");
                var pnpDeviceId = GetText(device, "PNPDeviceID");
                if (index is not null && !string.IsNullOrWhiteSpace(pnpDeviceId))
                {
                    result[index.Value.ToString(CultureInfo.InvariantCulture)] = pnpDeviceId;
                }
            }
        }

        return result;
    }

    private static ReliabilityValues TryReadReliability(ManagementObject disk)
    {
        try
        {
            var relativePath = disk.Path.RelativePath;
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return ReliabilityValues.Empty;
            }

            var query =
                $"ASSOCIATORS OF {{{relativePath}}} " +
                "WHERE AssocClass = MSFT_PhysicalDiskToStorageReliabilityCounter " +
                "ResultClass = MSFT_StorageReliabilityCounter";
            using var searcher = new ManagementObjectSearcher(
                disk.Scope,
                new ObjectQuery(query));
            using var related = searcher.Get();
            foreach (ManagementObject counter in related)
            {
                using (counter)
                {
                    return new ReliabilityValues(
                        PositiveOrNull(GetInt32(counter, "Temperature")),
                        PositiveOrNull(GetInt32(counter, "TemperatureMax")),
                        GetInt32(counter, "Wear"),
                        GetInt64(counter, "PowerOnHours"),
                        GetInt64(counter, "ReadErrorsTotal"),
                        GetInt64(counter, "WriteErrorsTotal"));
                }
            }
        }
        catch (Exception exception) when (exception is ManagementException or InvalidOperationException)
        {
            // 某些 USB 桥接芯片或厂商驱动不提供可靠性关联，保留总体健康状态。
        }

        return ReliabilityValues.Empty;
    }

    private static string? GetText(ManagementBaseObject item, string propertyName)
    {
        var value = item.Properties[propertyName]?.Value;
        var text = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static int? GetInt32(ManagementBaseObject item, string propertyName)
    {
        var value = item.Properties[propertyName]?.Value;
        return value is null ? null : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private static long? GetInt64(ManagementBaseObject item, string propertyName)
    {
        var value = item.Properties[propertyName]?.Value;
        return value is null ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static uint? GetUInt32(ManagementBaseObject item, string propertyName)
    {
        var value = item.Properties[propertyName]?.Value;
        return value is null ? null : Convert.ToUInt32(value, CultureInfo.InvariantCulture);
    }

    private static int? PositiveOrNull(int? value) => value > 0 ? value : null;

    private static long? PositiveOrNull(long? value) => value > 0 ? value : null;

    private static uint? NormalizeSpindleSpeed(uint? value) =>
        value is null or 0 or uint.MaxValue ? null : value;

    private static DiskHealthState NormalizeFallbackHealth(
        string busType,
        DiskHealthState reportedHealth)
    {
        // SATA/USB 的 Storage Management Warning 可能只反映控制器或桥接层状态。
        // 没有 ATA SMART 佐证时不把它直接呈现为硬盘损坏警告。
        return busType is "SATA" or "ATA" or "USB" &&
               reportedHealth == DiskHealthState.Warning
            ? DiskHealthState.Unknown
            : reportedHealth;
    }

    private static long? ConvertAtaHostUnitsToBytes(string model, long? rawUnits)
    {
        if (rawUnits is null or <= 0 || !UsesSectorBasedHostCounters(model))
        {
            return null;
        }

        const long sectorBytes = 512;
        return rawUnits > long.MaxValue / sectorBytes
            ? long.MaxValue
            : rawUnits.Value * sectorBytes;
    }

    private static bool UsesSectorBasedHostCounters(string model)
    {
        string[] knownPrefixes =
        [
            "FANXIANG", "SAMSUNG", "KINGSTON", "SANDISK", "WDC", "WD ",
            "CRUCIAL", "CT", "ADATA", "LEXAR", "KIOXIA"
        ];
        return knownPrefixes.Any(prefix =>
            model.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static string MapMediaType(int? value) => value switch
    {
        3 => "HDD",
        4 => "SSD",
        5 => "SCM",
        _ => "未知介质"
    };

    private static string MapBusType(int? value) => value switch
    {
        1 => "SCSI",
        2 => "ATAPI",
        3 => "ATA",
        4 => "IEEE 1394",
        6 => "光纤通道",
        7 => "USB",
        8 => "RAID",
        9 => "iSCSI",
        10 => "SAS",
        11 => "SATA",
        12 => "SD",
        13 => "MMC",
        15 => "虚拟磁盘",
        16 => "存储空间",
        17 => "NVMe",
        18 => "SCM",
        19 => "UFS",
        20 => "NVMe-oF",
        _ => "未知总线"
    };

    private static DiskHealthState MapHealthState(int? value) => value switch
    {
        0 => DiskHealthState.Healthy,
        1 => DiskHealthState.Warning,
        2 => DiskHealthState.Unhealthy,
        _ => DiskHealthState.Unknown
    };

    private static int ParseDeviceNumber(string deviceId) =>
        int.TryParse(deviceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : int.MaxValue;

    [GeneratedRegex(@"Disk #(?<disk>\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DiskNumberRegex();

    [GeneratedRegex(@"Win32_LogicalDisk\.DeviceID=""(?<volume>[A-Za-z]:)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VolumeIdRegex();

    private sealed record ReliabilityValues(
        int? TemperatureCelsius,
        int? TemperatureMaxCelsius,
        int? WearPercent,
        long? PowerOnHours,
        long? ReadErrorsTotal,
        long? WriteErrorsTotal)
    {
        public static ReliabilityValues Empty { get; } = new(null, null, null, null, null, null);
    }
}
