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
        => TryParse(data, thresholds, isSolidState, null, out snapshot);

    public static bool TryParse(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> thresholds,
        bool isSolidState,
        AtaSmartRuleMatch? ruleMatch,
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

        string? healthDetail = thresholdValues.Count == 0
            ? "设备未返回 SMART 阈值表，健康状态需结合系统报告。"
            : null;
        var healthState = failedThresholds.Length > 0
            ? DiskHealthState.Warning
            : thresholdValues.Count > 0
                ? DiskHealthState.Healthy
                : DiskHealthState.Unknown;
        if (failedThresholds.Length > 0)
        {
            healthDetail = $"SMART 属性 {string.Join(", ", failedThresholds.Select(id => $"0x{id:X2}"))} 已达到阈值";
        }
        else if (!isSolidState)
        {
            healthDetail = EvaluateRotatingMediaCounters(attributes, ref healthState);
        }

        var temperature = ReadTemperature(attributes);
        var remainingLife = isSolidState
            ? ReadRemainingLife(attributes, ruleMatch?.Rule)
            : null;
        var hostReads = ReadRuleRaw(attributes, ruleMatch?.Rule.HostReadAttributeId);
        var hostWrites = ReadRuleRaw(attributes, ruleMatch?.Rule.HostWriteAttributeId);
        var hasUnverifiedVendorCounters = isSolidState &&
                                          ruleMatch is null &&
                                          attributes.Keys.Any(id => id is 0xE7 or 0xF1 or 0xF2);
        var rawAttributes = attributes.Values
            .OrderBy(attribute => attribute.Id)
            .Select(attribute => new AtaSmartAttributeSnapshot(
                attribute.Id,
                attribute.Current,
                attribute.Worst,
                attribute.RawValue,
                thresholdValues.TryGetValue(attribute.Id, out var threshold)
                    ? threshold
                    : null))
            .ToArray();

        snapshot = new AtaSmartSnapshot(
            temperature,
            remainingLife is int remaining ? 100 - remaining : null,
            ReadRaw(attributes, 0x09),
            ReadRaw(attributes, 0x0C),
            hostReads,
            hostWrites,
            healthState,
            healthDetail,
            ruleMatch?.Rule.HostUnitBytes,
            ruleMatch?.Rule.RuleId,
            ruleMatch?.Rule.Confidence ?? DiskEvidenceConfidence.Unverified,
            ruleMatch?.Rule.SourceTitle,
            ruleMatch?.Rule.SourceUrl,
            hasUnverifiedVendorCounters,
            ruleMatch?.Rule.HostDisplayMode ?? AtaHostCounterDisplayMode.NormalizedBytes,
            rawAttributes);
        return true;
    }

    public static IReadOnlyCollection<byte> ReadAttributeIds(ReadOnlySpan<byte> data) =>
        data.Length < RequiredLength
            ? Array.Empty<byte>()
            : ReadAttributes(data).Keys.OrderBy(id => id).ToArray();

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

    private static int? ReadRemainingLife(
        IReadOnlyDictionary<byte, SmartAttribute> attributes,
        AtaSmartInterpretationRule? rule)
    {
        if (rule?.RemainingLifeAttributeId is not byte id ||
            !attributes.TryGetValue(id, out var attribute))
        {
            return null;
        }

        var value = rule.RemainingLifeEncoding switch
        {
            AtaSmartLifeEncoding.RawLowByteRemainingPercent =>
                (int)(attribute.RawValue & 0xFF),
            AtaSmartLifeEncoding.NormalizedCurrentRemainingPercent => attribute.Current,
            AtaSmartLifeEncoding.RawLowByteUsedPercent =>
                100 - (int)(attribute.RawValue & 0xFF),
            AtaSmartLifeEncoding.NormalizedCurrentUsedPercent => 100 - attribute.Current,
            _ => -1
        };
        return value is >= 0 and <= 100 ? value : null;
    }

    private static long? ReadRuleRaw(
        IReadOnlyDictionary<byte, SmartAttribute> attributes,
        byte? id) =>
        id is byte attributeId ? ReadRaw(attributes, attributeId) : null;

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
