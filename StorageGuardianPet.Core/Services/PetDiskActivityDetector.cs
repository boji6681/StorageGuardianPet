// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 根据连续监控快照判断桌宠的读写状态。阈值用于过滤 Windows 自身持续产生的
/// 小量后台 I/O，避免宠物永远停留在“读取中”或“写入中”。
/// </summary>
public sealed class PetDiskActivityDetector
{
    public const long ReadThresholdBytes = 1024 * 1024;
    public const long WriteThresholdBytes = 256 * 1024;

    private string? _volumeId;
    private long _lastReadBytes = -1;
    private long _lastWriteBytes = -1;

    public PetDiskActivity Update(
        bool isMonitoring,
        string? volumeId,
        long readBytes,
        long writeBytes)
    {
        if (!isMonitoring || string.IsNullOrWhiteSpace(volumeId))
        {
            Reset();
            return PetDiskActivity.Idle;
        }

        if (!string.Equals(_volumeId, volumeId, StringComparison.OrdinalIgnoreCase) ||
            _lastReadBytes < 0 ||
            _lastWriteBytes < 0)
        {
            _volumeId = volumeId;
            _lastReadBytes = readBytes;
            _lastWriteBytes = writeBytes;
            return PetDiskActivity.Idle;
        }

        var readDelta = Math.Max(0, readBytes - _lastReadBytes);
        var writeDelta = Math.Max(0, writeBytes - _lastWriteBytes);
        _lastReadBytes = readBytes;
        _lastWriteBytes = writeBytes;

        var readScore = (double)readDelta / ReadThresholdBytes;
        var writeScore = (double)writeDelta / WriteThresholdBytes;
        if (readScore < 1 && writeScore < 1)
        {
            return PetDiskActivity.Idle;
        }

        return writeScore >= readScore
            ? PetDiskActivity.Writing
            : PetDiskActivity.Reading;
    }

    public void Reset()
    {
        _volumeId = null;
        _lastReadBytes = -1;
        _lastWriteBytes = -1;
    }
}
