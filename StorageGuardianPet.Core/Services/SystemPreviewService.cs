// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 提供桌面端可直接读取的基础系统信息。
/// 这里枚举的是已就绪逻辑卷；物理磁盘型号和 SMART 将由后续模块提供。
/// </summary>
public sealed class SystemPreviewService
{
    public string MachineName => Environment.MachineName;

    public IReadOnlyList<VolumePreview> GetReadyVolumes()
    {
        var volumes = new List<VolumePreview>();

        foreach (var drive in DriveInfo.GetDrives().OrderBy(item => item.Name))
        {
            try
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable))
                {
                    continue;
                }

                var label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    ? "本地磁盘"
                    : drive.VolumeLabel.Trim();
                var driveName = drive.Name.TrimEnd('\\');
                var driveKind = drive.DriveType == DriveType.Removable
                    ? "可移动设备"
                    : "固定磁盘";
                var total = FormatBytes(drive.TotalSize);
                var free = FormatBytes(drive.AvailableFreeSpace);

                volumes.Add(new VolumePreview(
                    driveName.ToUpperInvariant(),
                    driveName.ToUpperInvariant(),
                    $"{label} ({driveName})",
                    $"{driveKind} · 容量 {total} · 可用 {free}"));
            }
            catch (IOException)
            {
                // 可移动设备可能在枚举过程中被拔出，忽略本次快照即可。
            }
            catch (UnauthorizedAccessException)
            {
                // 无权读取卷信息时不影响桌宠运行。
            }
        }

        return volumes;
    }

    private static string FormatBytes(long bytes)
    {
        const double gibibyte = 1024d * 1024d * 1024d;
        return $"{bytes / gibibyte:0.#} GB";
    }
}
