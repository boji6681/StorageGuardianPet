// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 解析 ATA SMART READ DATA 和可选阈值表中的通用属性。
/// </summary>
public static class AtaSmartDataParser
{
    public const int RequiredLength = 512;
    private const int AttributeCount = 30;
    private const int AttributeSize = 12;
    private const int AttributeOffset = 2;

    public static bool TryParse(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> thresholds,
        bool isSolidState,
        out AtaSmartSnapshot? snapshot)
    {
        snapshot = null;
        if (data.Length < RequiredLength)
        {
            return false;
        }

        var attributes = ReadAttributes(data);
        if (attributes.Count == 0)
        {
            return false;
        }

        var thresholdValues = thresholds.Length >= RequiredLength
            ? ReadThresholds(thresholds)
            : new Dictionary<byte, byte>();
        var failedThresholds = attributes.Values
            .Where(attribute =>
                thresholdValues.TryGetValue(attribute.Id, out var threshold) &&
                threshold > 0 &&
                attribute.Current > 0 &&
                attribute.Current <= threshold)
            .Select(attribute => attribute.Id)
            .ToArray();

        string? healthDetail = null;
        var healthState = failedThresholds.Length > 0
            ? DiskHealthState.Warning
            : DiskHealthState.Healthy;
        if (failedThresholds.Length > 0)
        {
            healthDetail = $"SMART 属性 {string.Join(", ", failedThresholds.Select(id => $"0x{id:X2}"))} 已达到阈值";
        }
        else if (!isSolidState)
        {
            healthDetail = EvaluateRotatingMediaCounters(attributes, ref healthState);
        }

        var temperature = ReadTemperature(attributes);
        var remainingLife = isSolidState && attributes.TryGetValue(0xE7, out var lifeLeft) &&
                            lifeLeft.Current is > 0 and <= 100
            ? lifeLeft.Current
            : (byte?)null;

        snapshot = new AtaSmartSnapshot(
            temperature,
            remainingLife is byte remaining ? 100 - remaining : null,
            ReadRaw(attributes, 0x09),
            ReadRaw(attributes, 0x0C),
            ReadRaw(attributes, 0xF2),
            ReadRaw(attributes, 0xF1),
            healthState,
            healthDetail);
        return true;
    }

    private static Dictionary<byte, SmartAttribute> ReadAttributes(ReadOnlySpan<byte> data)
    {
        var result = new Dictionary<byte, SmartAttribute>();
        for (var index = 0; index < AttributeCount; index++)
        {
            var entry = data.Slice(AttributeOffset + index * AttributeSize, AttributeSize);
            var id = entry[0];
            if (id == 0)
            {
                continue;
            }

            long raw = 0;
            for (var rawIndex = 0; rawIndex < 6; rawIndex++)
            {
                raw |= (long)entry[5 + rawIndex] << (rawIndex * 8);
            }

            result[id] = new SmartAttribute(id, entry[3], entry[4], raw);
        }

        return result;
    }

    private static Dictionary<byte, byte> ReadThresholds(ReadOnlySpan<byte> data)
    {
        var result = new Dictionary<byte, byte>();
        for (var index = 0; index < AttributeCount; index++)
        {
            var entry = data.Slice(AttributeOffset + index * AttributeSize, AttributeSize);
            if (entry[0] != 0)
            {
                result[entry[0]] = entry[1];
            }
        }

        return result;
    }

    private static string? EvaluateRotatingMediaCounters(
        IReadOnlyDictionary<byte, SmartAttribute> attributes,
        ref DiskHealthState healthState)
    {
        var warnings = new List<string>();
        AddCounterWarning(attributes, 0x05, "重映射扇区", warnings);
        AddCounterWarning(attributes, 0xC5, "待映射扇区", warnings);
        AddCounterWarning(attributes, 0xC6, "不可校正扇区", warnings);
        if (warnings.Count == 0)
        {
            return null;
        }

        healthState = DiskHealthState.Warning;
        return string.Join("；", warnings);
    }

    private static void AddCounterWarning(
        IReadOnlyDictionary<byte, SmartAttribute> attributes,
        byte id,
        string name,
        ICollection<string> warnings)
    {
        var value = ReadRaw(attributes, id);
        if (value > 0)
        {
            warnings.Add($"{name} {value:N0}");
        }
    }

    private static int? ReadTemperature(IReadOnlyDictionary<byte, SmartAttribute> attributes)
    {
        var raw = ReadRaw(attributes, 0xC2) ?? ReadRaw(attributes, 0xBE);
        if (raw is null)
        {
            return null;
        }

        var celsius = (int)(raw.Value & 0xFF);
        return celsius is >= 1 and <= 125 ? celsius : null;
    }

    private static long? ReadRaw(
        IReadOnlyDictionary<byte, SmartAttribute> attributes,
        byte id) =>
        attributes.TryGetValue(id, out var attribute) ? attribute.RawValue : null;

    private sealed record SmartAttribute(
        byte Id,
        byte Current,
        byte Worst,
        long RawValue);
}
