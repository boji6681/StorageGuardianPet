// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

public static class DiskEvidenceFormatter
{
    public static string FormatSummary(IReadOnlyList<DiskFieldEvidence>? evidence)
    {
        if (evidence is null || evidence.Count == 0)
        {
            return "来源未记录";
        }

        var groups = evidence
            .Where(item => item.Confidence != DiskEvidenceConfidence.Unavailable)
            .GroupBy(item => item.Confidence)
            .OrderBy(item => SortOrder(item.Key))
            .Select(item => $"{FormatConfidence(item.Key)} {item.Count()} 项")
            .ToArray();
        return groups.Length == 0 ? "设备未提供可解释字段" : string.Join(" · ", groups);
    }

    public static string FormatIssues(IReadOnlyList<DiskFieldEvidence>? evidence)
    {
        if (evidence is null || evidence.Count == 0)
        {
            return "本次快照没有字段来源记录。";
        }

        var issues = evidence
            .Where(item => item.Confidence is
                DiskEvidenceConfidence.Unverified or DiskEvidenceConfidence.Unavailable)
            .Select(item => item.Detail)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return issues.Length == 0
            ? "当前展示字段均有协议、厂商、交叉验证或 Windows 系统来源。"
            : string.Join("；", issues);
    }

    public static string FormatConfidence(DiskEvidenceConfidence confidence) => confidence switch
    {
        DiskEvidenceConfidence.ProtocolVerified => "协议验证",
        DiskEvidenceConfidence.VendorVerified => "厂商验证",
        DiskEvidenceConfidence.CrossVerified => "交叉验证",
        DiskEvidenceConfidence.SystemReported => "系统报告",
        DiskEvidenceConfidence.Unverified => "解释未验证",
        _ => "设备未提供"
    };

    private static int SortOrder(DiskEvidenceConfidence confidence) => confidence switch
    {
        DiskEvidenceConfidence.ProtocolVerified => 0,
        DiskEvidenceConfidence.VendorVerified => 1,
        DiskEvidenceConfidence.CrossVerified => 2,
        DiskEvidenceConfidence.SystemReported => 3,
        DiskEvidenceConfidence.Unverified => 4,
        _ => 5
    };
}
