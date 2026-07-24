// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Buffers.Binary;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 解析 NVMe 标准 512 字节 SMART/Health Information Log。
/// </summary>
public static class NvmeHealthLogParser
{
    public const int RequiredLength = 512;
    public const long DataUnitBytes = 512_000;

    public static bool TryParse(
        ReadOnlySpan<byte> log,
        out NvmeHealthLogSnapshot? snapshot)
    {
        snapshot = null;
        if (log.Length < RequiredLength)
        {
            return false;
        }

        var kelvin = BinaryPrimitives.ReadUInt16LittleEndian(log.Slice(1, 2));
        int? temperature = kelvin is >= 223 and <= 473
            ? kelvin - 273
            : null;

        snapshot = new NvmeHealthLogSnapshot(
            log[0],
            temperature,
            // NVMe 标准允许 Percentage Used 超过 100，255 表示大于 254。
            // 保留设备原值，界面只在计算“剩余寿命”时下限截为 0。
            log[5],
            ReadCounter(log.Slice(32, 16)),
            ReadCounter(log.Slice(48, 16)),
            ReadCounter(log.Slice(112, 16)),
            ReadCounter(log.Slice(128, 16)),
            ReadCounter(log.Slice(160, 16)));
        return true;
    }

    /// <summary>
    /// NVMe SMART 的 Data Units Read/Written 每单位代表 1,000 个 512 字节数据单元。
    /// 设备以 0 表示未报告；超过 Int64 时饱和，避免界面和 JSON 序列化溢出。
    /// </summary>
    public static long? ConvertDataUnitsToBytes(long dataUnits)
    {
        if (dataUnits <= 0)
        {
            return null;
        }

        return dataUnits > long.MaxValue / DataUnitBytes
            ? long.MaxValue
            : dataUnits * DataUnitBytes;
    }

    private static long ReadCounter(ReadOnlySpan<byte> value)
    {
        // 标准计数器为 128 位。界面和数据库使用 Int64；超过范围时饱和，避免溢出。
        for (var index = 8; index < 16; index++)
        {
            if (value[index] != 0)
            {
                return long.MaxValue;
            }
        }

        var lower = BinaryPrimitives.ReadUInt64LittleEndian(value);
        return lower > long.MaxValue ? long.MaxValue : (long)lower;
    }
}
