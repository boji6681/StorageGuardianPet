namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 用于悬停面板选择器的逻辑卷基础信息。
/// 实时读写量由后台监控服务单独提供。
/// </summary>
public sealed record VolumePreview(
    string Id,
    string SelectorLabel,
    string DisplayName,
    string CapacityText);
