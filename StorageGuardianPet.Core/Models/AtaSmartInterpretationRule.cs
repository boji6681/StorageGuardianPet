// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

public enum AtaSmartLifeEncoding
{
    None,
    RawLowByteRemainingPercent,
    NormalizedCurrentRemainingPercent,
    RawLowByteUsedPercent,
    NormalizedCurrentUsedPercent
}

/// <summary>
/// 厂商主机读写计数的展示口径。内部仍统一换算为字节，只有经厂商文档确认
/// “原始值就是 GB”时，界面才直接显示原始 GB，避免十进制 GB 与 GiB 二次换算。
/// </summary>
public enum AtaHostCounterDisplayMode
{
    NormalizedBytes,
    RawGigabytes
}

/// <summary>
/// SATA 厂商 SMART 属性解释规则。规则必须同时约束型号、固件和属性签名，
/// 避免仅凭品牌名称套用错误倍率。
/// </summary>
public sealed record AtaSmartInterpretationRule
{
    public string RuleId { get; init; } = string.Empty;
    public string Vendor { get; init; } = string.Empty;
    public string ModelPattern { get; init; } = string.Empty;
    public string FirmwarePattern { get; init; } = string.Empty;
    public int[] RequiredAttributeIds { get; init; } = Array.Empty<int>();
    public byte? RemainingLifeAttributeId { get; init; }
    public AtaSmartLifeEncoding RemainingLifeEncoding { get; init; }
    public byte? HostReadAttributeId { get; init; }
    public byte? HostWriteAttributeId { get; init; }
    public long? HostUnitBytes { get; init; }
    public AtaHostCounterDisplayMode HostDisplayMode { get; init; } =
        AtaHostCounterDisplayMode.NormalizedBytes;
    public DiskEvidenceConfidence Confidence { get; init; } = DiskEvidenceConfidence.Unverified;
    public string SourceTitle { get; init; } = string.Empty;
    public string SourceUrl { get; init; } = string.Empty;
    public string VerificationNote { get; init; } = string.Empty;
}

public sealed record DeviceRulePack
{
    public int SchemaVersion { get; init; }
    public string PackVersion { get; init; } = string.Empty;
    public DateTimeOffset GeneratedAtUtc { get; init; }
    public AtaSmartInterpretationRule[] AtaRules { get; init; } =
        Array.Empty<AtaSmartInterpretationRule>();
}

public sealed record AtaSmartRuleMatch(
    AtaSmartInterpretationRule Rule,
    string RulePackVersion);
