using System.Buffers.Binary;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 解析 NVMe 标准 512 字节 SMART/Health Information Log。
/// </summary>
public static class NvmeHealthLogParser
{
    public const int RequiredLength = 512;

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
            Math.Min(log[5], (byte)100),
            ReadCounter(log.Slice(128, 16)),
            ReadCounter(log.Slice(160, 16)));
        return true;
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
