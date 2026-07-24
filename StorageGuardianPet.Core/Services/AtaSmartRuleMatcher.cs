// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Text.RegularExpressions;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 使用完整型号、固件和 SMART 属性签名匹配规则。多个规则同时命中时拒绝猜测。
/// </summary>
public static class AtaSmartRuleMatcher
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    public static AtaSmartRuleMatch? Match(
        DeviceRulePack rulePack,
        string? model,
        string? firmware,
        IReadOnlyCollection<byte> attributeIds)
    {
        if (string.IsNullOrWhiteSpace(model) ||
            string.IsNullOrWhiteSpace(firmware) ||
            attributeIds.Count == 0)
        {
            return null;
        }

        var available = attributeIds.ToHashSet();
        var matches = rulePack.AtaRules
            .Where(rule => IsMatch(rule, model.Trim(), firmware.Trim(), available))
            .Take(2)
            .ToArray();

        return matches.Length == 1
            ? new AtaSmartRuleMatch(matches[0], rulePack.PackVersion)
            : null;
    }

    private static bool IsMatch(
        AtaSmartInterpretationRule rule,
        string model,
        string firmware,
        IReadOnlySet<byte> attributeIds)
    {
        if (string.IsNullOrWhiteSpace(rule.RuleId) ||
            string.IsNullOrWhiteSpace(rule.ModelPattern) ||
            string.IsNullOrWhiteSpace(rule.FirmwarePattern) ||
            rule.RequiredAttributeIds.Length == 0)
        {
            return false;
        }

        try
        {
            return Regex.IsMatch(
                       model,
                       rule.ModelPattern,
                       RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                       RegexTimeout) &&
                   Regex.IsMatch(
                       firmware,
                       rule.FirmwarePattern,
                       RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                       RegexTimeout) &&
                   rule.RequiredAttributeIds.All(id =>
                       id is >= byte.MinValue and <= byte.MaxValue &&
                       attributeIds.Contains((byte)id));
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
