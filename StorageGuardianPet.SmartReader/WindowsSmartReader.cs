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
                var healthState = ata?.Smart?.HealthState is { } ataHealth &&
                                  ataHealth != DiskHealthState.Unknown
                    ? ataHealth
                    : NormalizeFallbackHealth(busType, reportedHealth);
                var healthDetail = ata?.Smart?.HealthDetail;
                if (nvme is { CriticalWarning: not 0 } &&
                    healthState == DiskHealthState.Healthy)
                {
                    healthState = DiskHealthState.Warning;
                    healthDetail = $"NVMe Critical Warning 0x{nvme.CriticalWarning:X2}";
                }

                var temperature = nvme?.TemperatureCelsius ??
                                  ata?.Smart?.TemperatureCelsius ??
                                  reliability.TemperatureCelsius;
                var wearPercent = nvme?.PercentageUsed ?? ata?.Smart?.WearPercent;
                var powerOnHours = nvme?.PowerOnHours ??
                                   ata?.Smart?.PowerOnHours ??
                                   reliability.PowerOnHours;
                var powerCycles = PositiveOrNull(nvme?.PowerCycles) ??
                                  PositiveOrNull(ata?.Smart?.PowerCycleCount);
                var lifetimeReadBytes =
                    NvmeHealthLogParser.ConvertDataUnitsToBytes(nvme?.DataUnitsRead ?? 0) ??
                    ConvertAtaHostUnitsToBytes(
                        ata?.Smart?.HostReadsRawUnits,
                        ata?.Smart?.HostCounterUnitBytes);
                var lifetimeWriteBytes =
                    NvmeHealthLogParser.ConvertDataUnitsToBytes(nvme?.DataUnitsWritten ?? 0) ??
                    ConvertAtaHostUnitsToBytes(
                        ata?.Smart?.HostWritesRawUnits,
                        ata?.Smart?.HostCounterUnitBytes);
                var lifetimeReadDisplayGigabytes =
                    ata?.Smart?.HostCounterDisplayMode == AtaHostCounterDisplayMode.RawGigabytes
                        ? PositiveOrNull(ata.Smart.HostReadsRawUnits)
                        : null;
                var lifetimeWriteDisplayGigabytes =
                    ata?.Smart?.HostCounterDisplayMode == AtaHostCounterDisplayMode.RawGigabytes
                        ? PositiveOrNull(ata.Smart.HostWritesRawUnits)
                        : null;
                var evidence = BuildEvidence(
                    nvme,
                    nvmeIdentity,
                    ata,
                    pcieLink,
                    reliability,
                    reportedHealth,
                    mediaType,
                    lifetimeReadBytes,
                    lifetimeWriteBytes);

                snapshots.Add(new PhysicalDiskHealthSnapshot(
                    deviceId,
                    model,
                    nvmeIdentity?.SerialNumber ??
                    ata?.Identity.SerialNumber ??
                    GetText(disk, "SerialNumber"),
                    mediaType,
                    busType,
                    healthState,
                    temperature,
                    reliability.TemperatureMaxCelsius,
                    wearPercent,
                    powerOnHours,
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
                    powerCycles,
                    lifetimeReadBytes,
                    lifetimeWriteBytes,
                    pcieLink?.CurrentMode ?? ata?.Identity.CurrentTransferMode,
                    pcieLink?.MaximumMode ?? ata?.Identity.MaximumTransferMode,
                    string.Equals(busType, "USB", StringComparison.OrdinalIgnoreCase) && ata is not null
                        ? "USB/UASP → Serial ATA"
                        : null,
                    healthDetail,
                    evidence,
                    ata?.Smart?.MatchedRuleId,
                    ata?.RulePackVersion,
                    lifetimeReadDisplayGigabytes,
                    lifetimeWriteDisplayGigabytes,
                    ata?.Smart?.RawAttributes));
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

    private static long? ConvertAtaHostUnitsToBytes(long? rawUnits, long? unitBytes)
    {
        if (rawUnits is null or <= 0 || unitBytes is null or <= 0)
        {
            return null;
        }

        return rawUnits > long.MaxValue / unitBytes
            ? long.MaxValue
            : rawUnits.Value * unitBytes.Value;
    }

    private static IReadOnlyList<DiskFieldEvidence> BuildEvidence(
        NvmeHealthLogSnapshot? nvme,
        NvmeIdentitySnapshot? nvmeIdentity,
        WindowsAtaDeviceSnapshot? ata,
        PcieLinkSnapshot? pcieLink,
        ReliabilityValues reliability,
        DiskHealthState reportedHealth,
        string mediaType,
        long? lifetimeReadBytes,
        long? lifetimeWriteBytes)
    {
        var result = new List<DiskFieldEvidence>();
        if (nvmeIdentity is not null)
        {
            result.Add(Protocol(
                DiskEvidenceFields.Identity,
                "NVMe Identify Controller",
                "型号、固件和序列号来自 NVMe 标准 Identify Controller 数据。"));
        }
        else if (ata is not null)
        {
            result.Add(Protocol(
                DiskEvidenceFields.Identity,
                "ATA IDENTIFY DEVICE",
                "型号、固件和序列号来自 ATA 标准 IDENTIFY DEVICE 数据。"));
        }
        else
        {
            result.Add(SystemReported(
                DiskEvidenceFields.Identity,
                "Windows MSFT_PhysicalDisk",
                "设备身份由 Windows 存储管理层报告，桥接或 RAID 环境可能经过改写。"));
        }

        if (nvme is not null)
        {
            result.Add(Protocol(
                DiskEvidenceFields.Health,
                "NVMe SMART/Health Log",
                "健康状态依据 NVMe Critical Warning；寿命百分比不作为故障告警。"));
            AddNvmeEvidence(result, nvme);
        }
        else
        {
            if (ata?.Smart is { HealthState: not DiskHealthState.Unknown })
            {
                result.Add(new DiskFieldEvidence(
                    DiskEvidenceFields.Health,
                    "ATA SMART DATA/THRESHOLDS",
                    DiskEvidenceConfidence.CrossVerified,
                    "健康状态依据设备阈值表及常用 HDD 关键属性交叉判断。"));
            }
            else
            {
                result.Add(reportedHealth == DiskHealthState.Unknown
                    ? Unavailable(DiskEvidenceFields.Health, "设备未提供可验证的 SMART 健康状态。")
                    : SystemReported(
                        DiskEvidenceFields.Health,
                        "Windows MSFT_PhysicalDisk",
                        "ATA SMART 未提供完整阈值状态，健康状态由 Windows 存储管理层报告。"));
            }

            if (ata?.Smart is not null)
            {
                AddAtaEvidence(result, ata);
            }
            else
            {
                AddUnavailableHealthFields(result, mediaType);
            }
        }

        if (pcieLink is not null)
        {
            result.Add(SystemReported(
                DiskEvidenceFields.TransferMode,
                "Windows PCIe 设备属性",
                "PCIe 当前链路和最大链路由 Windows 即插即用设备属性报告。"));
        }
        else if (ata?.Identity.CurrentTransferMode is not null ||
                 ata?.Identity.MaximumTransferMode is not null)
        {
            result.Add(Protocol(
                DiskEvidenceFields.TransferMode,
                "ATA IDENTIFY DEVICE",
                "SATA 当前协商速率和最大支持速率来自 ATA IDENTIFY 标准字。"));
        }
        else
        {
            result.Add(Unavailable(
                DiskEvidenceFields.TransferMode,
                "设备或桥接控制器未提供可验证的传输模式。"));
        }

        if (ata?.Identity.SpindleSpeedRpm is not null)
        {
            result.Add(Protocol(
                DiskEvidenceFields.RotationRate,
                "ATA IDENTIFY DEVICE",
                "机械转速来自 ATA IDENTIFY nominal media rotation rate。"));
        }
        else if (string.Equals(mediaType, "HDD", StringComparison.OrdinalIgnoreCase))
        {
            result.Add(Unavailable(
                DiskEvidenceFields.RotationRate,
                "机械硬盘未提供可验证的标称转速。"));
        }

        EnsureLifetimeEvidence(result, DiskEvidenceFields.LifetimeRead, lifetimeReadBytes);
        EnsureLifetimeEvidence(result, DiskEvidenceFields.LifetimeWrite, lifetimeWriteBytes);
        EnsureCounterEvidence(
            result,
            DiskEvidenceFields.PowerOnHours,
            nvme?.PowerOnHours ?? ata?.Smart?.PowerOnHours ?? reliability.PowerOnHours,
            "设备未提供可验证的通电时间。");
        EnsureCounterEvidence(
            result,
            DiskEvidenceFields.PowerCycles,
            PositiveOrNull(nvme?.PowerCycles) ?? PositiveOrNull(ata?.Smart?.PowerCycleCount),
            "设备未提供可验证的通电次数。");
        return result;
    }

    private static void AddNvmeEvidence(
        ICollection<DiskFieldEvidence> result,
        NvmeHealthLogSnapshot nvme)
    {
        result.Add(nvme.TemperatureCelsius is not null
            ? Protocol(DiskEvidenceFields.Temperature, "NVMe SMART/Health Log", "温度来自 NVMe 标准复合温度字段。")
            : Unavailable(DiskEvidenceFields.Temperature, "NVMe 设备未报告有效温度。"));
        result.Add(Protocol(
            DiskEvidenceFields.LifeRemaining,
            "NVMe SMART/Health Log",
            "寿命剩余由 100 - Percentage Used 得到；Percentage Used 是厂商耐久度估计，允许超过 100。"));
        result.Add(nvme.PowerOnHours > 0
            ? Protocol(DiskEvidenceFields.PowerOnHours, "NVMe SMART/Health Log", "通电时间来自 NVMe 标准 Power On Hours 计数器。")
            : Unavailable(DiskEvidenceFields.PowerOnHours, "NVMe 设备未报告通电时间。"));
        result.Add(nvme.PowerCycles > 0
            ? Protocol(DiskEvidenceFields.PowerCycles, "NVMe SMART/Health Log", "通电次数来自 NVMe 标准 Power Cycles 计数器。")
            : Unavailable(DiskEvidenceFields.PowerCycles, "NVMe 设备未报告通电次数。"));
        result.Add(nvme.DataUnitsRead > 0
            ? Protocol(DiskEvidenceFields.LifetimeRead, "NVMe SMART/Health Log", "主机总读取按 NVMe 标准 Data Units Read × 512,000 字节换算。")
            : Unavailable(DiskEvidenceFields.LifetimeRead, "NVMe 设备未报告 Data Units Read。"));
        result.Add(nvme.DataUnitsWritten > 0
            ? Protocol(DiskEvidenceFields.LifetimeWrite, "NVMe SMART/Health Log", "主机总写入按 NVMe 标准 Data Units Written × 512,000 字节换算。")
            : Unavailable(DiskEvidenceFields.LifetimeWrite, "NVMe 设备未报告 Data Units Written。"));
    }

    private static void AddAtaEvidence(
        ICollection<DiskFieldEvidence> result,
        WindowsAtaDeviceSnapshot ata)
    {
        var smart = ata.Smart!;
        result.Add(smart.TemperatureCelsius is not null
            ? new DiskFieldEvidence(
                DiskEvidenceFields.Temperature,
                "ATA SMART 0xC2/0xBE",
                DiskEvidenceConfidence.CrossVerified,
                "温度来自常用 ATA SMART 温度属性；该属性编号不是所有厂商统一标准。")
            : Unavailable(DiskEvidenceFields.Temperature, "设备未提供可解释的 ATA SMART 温度属性。"));
        result.Add(smart.PowerOnHours is not null
            ? new DiskFieldEvidence(
                DiskEvidenceFields.PowerOnHours,
                "ATA SMART 0x09",
                DiskEvidenceConfidence.CrossVerified,
                "通电时间按广泛采用的 SMART 0x09 小时口径解释。")
            : Unavailable(DiskEvidenceFields.PowerOnHours, "设备未提供可解释的通电时间属性。"));
        result.Add(smart.PowerCycleCount is not null
            ? new DiskFieldEvidence(
                DiskEvidenceFields.PowerCycles,
                "ATA SMART 0x0C",
                DiskEvidenceConfidence.CrossVerified,
                "通电次数按广泛采用的 SMART 0x0C 口径解释。")
            : Unavailable(DiskEvidenceFields.PowerCycles, "设备未提供可解释的通电次数属性。"));

        if (smart.MatchedRuleId is not null)
        {
            AddAtaRuleEvidence(result, smart, DiskEvidenceFields.LifeRemaining, "SSD 寿命剩余");
            AddAtaRuleEvidence(result, smart, DiskEvidenceFields.LifetimeRead, "主机总读取");
            AddAtaRuleEvidence(result, smart, DiskEvidenceFields.LifetimeWrite, "主机总写入");
        }
        else if (smart.HasUnverifiedVendorCounters)
        {
            const string detail =
                "已读取厂商 SMART 原始属性，但型号、固件和属性签名未命中可靠规则，因此不换算寿命及主机总读写。";
            result.Add(Unverified(DiskEvidenceFields.LifeRemaining, detail));
            result.Add(Unverified(DiskEvidenceFields.LifetimeRead, detail));
            result.Add(Unverified(DiskEvidenceFields.LifetimeWrite, detail));
        }
        else
        {
            result.Add(Unavailable(DiskEvidenceFields.LifeRemaining, "设备未提供可解释的 SSD 寿命字段。"));
            result.Add(Unavailable(DiskEvidenceFields.LifetimeRead, "设备未提供可解释的主机总读取字段。"));
            result.Add(Unavailable(DiskEvidenceFields.LifetimeWrite, "设备未提供可解释的主机总写入字段。"));
        }
    }

    private static void AddAtaRuleEvidence(
        ICollection<DiskFieldEvidence> result,
        AtaSmartSnapshot smart,
        string field,
        string name)
    {
        result.Add(new DiskFieldEvidence(
            field,
            smart.InterpretationSource ?? "ATA 厂商规则",
            smart.InterpretationConfidence,
            $"{name}使用型号、固件和 SMART 属性签名共同匹配的规则解释。",
            smart.MatchedRuleId,
            smart.InterpretationReferenceUrl));
    }

    private static void AddUnavailableHealthFields(
        ICollection<DiskFieldEvidence> result,
        string mediaType)
    {
        result.Add(Unavailable(DiskEvidenceFields.Temperature, "设备未提供可验证的温度。"));
        if (string.Equals(mediaType, "SSD", StringComparison.OrdinalIgnoreCase))
        {
            result.Add(Unavailable(DiskEvidenceFields.LifeRemaining, "设备未提供可验证的 SSD 寿命字段。"));
        }
        result.Add(Unavailable(DiskEvidenceFields.PowerOnHours, "设备未提供可验证的通电时间。"));
        result.Add(Unavailable(DiskEvidenceFields.PowerCycles, "设备未提供可验证的通电次数。"));
        result.Add(Unavailable(DiskEvidenceFields.LifetimeRead, "设备未提供可验证的主机总读取字段。"));
        result.Add(Unavailable(DiskEvidenceFields.LifetimeWrite, "设备未提供可验证的主机总写入字段。"));
    }

    private static void EnsureLifetimeEvidence(
        ICollection<DiskFieldEvidence> result,
        string field,
        long? value)
    {
        if (value is not null || result.Any(item => item.Field == field))
        {
            return;
        }

        result.Add(Unavailable(field, "设备未提供可验证的硬盘寿命累计读写字段。"));
    }

    private static void EnsureCounterEvidence(
        ICollection<DiskFieldEvidence> result,
        string field,
        long? value,
        string unavailableDetail)
    {
        if (value is not null || result.Any(item => item.Field == field))
        {
            return;
        }

        result.Add(Unavailable(field, unavailableDetail));
    }

    private static DiskFieldEvidence Protocol(string field, string source, string detail) =>
        new(field, source, DiskEvidenceConfidence.ProtocolVerified, detail);

    private static DiskFieldEvidence SystemReported(string field, string source, string detail) =>
        new(field, source, DiskEvidenceConfidence.SystemReported, detail);

    private static DiskFieldEvidence Unverified(string field, string detail) =>
        new(field, "未匹配设备规则", DiskEvidenceConfidence.Unverified, detail);

    private static DiskFieldEvidence Unavailable(string field, string detail) =>
        new(field, "设备未提供", DiskEvidenceConfidence.Unavailable, detail);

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
