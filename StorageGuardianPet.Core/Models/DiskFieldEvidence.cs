// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 单个硬盘字段的解释可信等级。等级描述的是“这个数字如何得到”，
/// 不等同于硬盘本身的健康状态。
/// </summary>
public enum DiskEvidenceConfidence
{
    ProtocolVerified,
    VendorVerified,
    CrossVerified,
    SystemReported,
    Unverified,
    Unavailable
}

/// <summary>
/// 为界面上的一个硬盘字段记录来源、解释依据和所用规则。
/// </summary>
public sealed record DiskFieldEvidence(
    string Field,
    string Source,
    DiskEvidenceConfidence Confidence,
    string Detail,
    string? RuleId = null,
    string? ReferenceUrl = null);

/// <summary>
/// 字段名使用固定常量，避免读取端和界面端用不同字符串造成来源丢失。
/// </summary>
public static class DiskEvidenceFields
{
    public const string Identity = "identity";
    public const string Health = "health";
    public const string Temperature = "temperature";
    public const string LifeRemaining = "life-remaining";
    public const string PowerOnHours = "power-on-hours";
    public const string PowerCycles = "power-cycles";
    public const string LifetimeRead = "lifetime-read";
    public const string LifetimeWrite = "lifetime-write";
    public const string TransferMode = "transfer-mode";
    public const string RotationRate = "rotation-rate";
}
