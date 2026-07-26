// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Models;

/// <summary>
/// 后台监控服务返回给桌面宠物的完整快照。
/// </summary>
public sealed record MonitorSnapshot(
    DateTimeOffset CapturedAt,
    DateOnly LocalDate,
    bool IsMonitoring,
    string StatusCode,
    string StatusMessage,
    IReadOnlyList<VolumeIoSnapshot> Volumes,
    IReadOnlyList<PhysicalDiskIoSnapshot>? PhysicalDisks = null,
    IoMonitorHealthSnapshot? IoHealth = null,
    int ProtocolVersion = 0,
    string? ServiceVersion = null)
{
    public static MonitorSnapshot Unavailable(string code, string message) =>
        new(
            global::StorageGuardianPet.Core.Services.BeijingTime.Now,
            global::StorageGuardianPet.Core.Services.BeijingTime.Today,
            false,
            code,
            message,
            Array.Empty<VolumeIoSnapshot>(),
            Array.Empty<PhysicalDiskIoSnapshot>());
}
