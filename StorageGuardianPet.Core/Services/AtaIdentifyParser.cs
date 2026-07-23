// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Buffers.Binary;
using System.Text;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 解析 ATA IDENTIFY DEVICE 的标准 512 字节返回值。
/// </summary>
public static class AtaIdentifyParser
{
    public const int RequiredLength = 512;

    public static bool TryParse(
        ReadOnlySpan<byte> data,
        out AtaIdentitySnapshot? snapshot)
    {
        snapshot = null;
        if (data.Length < RequiredLength)
        {
            return false;
        }

        var model = ReadWordSwappedAscii(data.Slice(54, 40));
        var serial = ReadWordSwappedAscii(data.Slice(20, 20));
        var firmware = ReadWordSwappedAscii(data.Slice(46, 8));
        if (model is null && serial is null)
        {
            return false;
        }

        var sataCapabilities = ReadWord(data, 76);
        var sataCurrent = ReadWord(data, 77);
        var rotation = ReadWord(data, 217);
        bool? isSolidState = rotation switch
        {
            1 => true,
            >= 0x401 and < 0xFFFF => false,
            _ => null
        };
        uint? spindleSpeed = rotation is >= 0x401 and < 0xFFFF
            ? rotation
            : null;

        snapshot = new AtaIdentitySnapshot(
            serial,
            model,
            firmware,
            isSolidState,
            spindleSpeed,
            MapSataGeneration((sataCurrent >> 1) & 0x7),
            MapMaximumSataGeneration(sataCapabilities),
            (ReadWord(data, 82) & 0x0001) != 0);
        return true;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> data, int wordIndex) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(wordIndex * 2, 2));

    private static string? ReadWordSwappedAscii(ReadOnlySpan<byte> bytes)
    {
        var normalized = bytes.ToArray();
        for (var index = 0; index + 1 < normalized.Length; index += 2)
        {
            (normalized[index], normalized[index + 1]) =
                (normalized[index + 1], normalized[index]);
        }

        var value = Encoding.ASCII.GetString(normalized).Trim('\0', ' ');
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? MapMaximumSataGeneration(ushort capabilities)
    {
        if (capabilities is 0 or 0xFFFF)
        {
            return null;
        }

        if ((capabilities & (1 << 3)) != 0)
        {
            return "SATA/600";
        }

        if ((capabilities & (1 << 2)) != 0)
        {
            return "SATA/300";
        }

        return (capabilities & (1 << 1)) != 0 ? "SATA/150" : null;
    }

    private static string? MapSataGeneration(int generation) => generation switch
    {
        1 => "SATA/150",
        2 => "SATA/300",
        3 => "SATA/600",
        _ => null
    };
}
