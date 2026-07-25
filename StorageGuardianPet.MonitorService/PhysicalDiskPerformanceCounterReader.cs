// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Globalization;
using System.Management;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.MonitorService;

/// <summary>
/// 读取 Windows PhysicalDisk 原始累计性能计数器。
/// 这里只把它作为 ETW DiskIO 的独立交叉校验来源，不替代正式逐事件统计。
/// </summary>
internal sealed class PhysicalDiskPerformanceCounterReader
{
    public IReadOnlyList<PhysicalDiskCounterSample> Read()
    {
        using var searcher = new ManagementObjectSearcher(
            "root\\CIMV2",
            "SELECT Name, DiskReadBytesPersec, DiskWriteBytesPersec " +
            "FROM Win32_PerfRawData_PerfDisk_PhysicalDisk");
        using var results = searcher.Get();
        var samples = new List<PhysicalDiskCounterSample>();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                var name = Convert.ToString(item["Name"], CultureInfo.InvariantCulture);
                if (!TryParseDiskNumber(name, out var diskNumber))
                {
                    continue;
                }

                samples.Add(new PhysicalDiskCounterSample(
                    diskNumber,
                    GetNonNegativeInt64(item["DiskReadBytesPersec"]),
                    GetNonNegativeInt64(item["DiskWriteBytesPersec"])));
            }
        }

        return samples
            .GroupBy(item => item.DiskNumber)
            .Select(group => group.OrderByDescending(item => item.ReadBytes + item.WriteBytes).First())
            .OrderBy(item => item.DiskNumber)
            .ToArray();
    }

    private static bool TryParseDiskNumber(string? instanceName, out int diskNumber)
    {
        diskNumber = -1;
        if (string.IsNullOrWhiteSpace(instanceName) ||
            instanceName.StartsWith("_Total", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var separator = instanceName.IndexOf(' ');
        var prefix = separator < 0 ? instanceName : instanceName[..separator];
        return int.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out diskNumber) &&
               diskNumber >= 0;
    }

    private static long GetNonNegativeInt64(object? value)
    {
        try
        {
            var number = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
            return number > long.MaxValue ? long.MaxValue : (long)number;
        }
        catch (Exception exception) when (
            exception is FormatException or InvalidCastException or OverflowException)
        {
            return 0;
        }
    }
}
