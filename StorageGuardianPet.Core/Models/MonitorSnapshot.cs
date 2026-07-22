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
    IReadOnlyList<VolumeIoSnapshot> Volumes)
{
    public static MonitorSnapshot Unavailable(string code, string message) =>
        new(
            global::StorageGuardianPet.Core.Services.BeijingTime.Now,
            global::StorageGuardianPet.Core.Services.BeijingTime.Today,
            false,
            code,
            message,
            Array.Empty<VolumeIoSnapshot>());
}
