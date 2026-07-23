// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Text;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 解析标准 4096 字节 NVMe Identify Controller 数据。
/// </summary>
public static class NvmeIdentifyControllerParser
{
    public const int RequiredLength = 4096;

    public static bool TryParse(
        ReadOnlySpan<byte> data,
        out NvmeIdentitySnapshot? snapshot)
    {
        snapshot = null;
        if (data.Length < RequiredLength)
        {
            return false;
        }

        var serial = ReadAscii(data.Slice(4, 20));
        var model = ReadAscii(data.Slice(24, 40));
        var firmware = ReadAscii(data.Slice(64, 8));
        if (serial is null && model is null && firmware is null)
        {
            return false;
        }

        snapshot = new NvmeIdentitySnapshot(serial, model, firmware);
        return true;
    }

    private static string? ReadAscii(ReadOnlySpan<byte> bytes)
    {
        var value = Encoding.ASCII.GetString(bytes).Trim('\0', ' ');
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
