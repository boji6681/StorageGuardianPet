// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Buffers.Binary;
using Microsoft.Win32.SafeHandles;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.SmartReader;

/// <summary>
/// 读取直连 ATA/SATA 设备，以及支持 SAT 的 USB/UASP 转接设备。
/// 仅发送 IDENTIFY DEVICE 和 SMART 只读命令，不修改设备状态。
/// </summary>
internal static class WindowsAtaSmartReader
{
    private static readonly Lazy<DeviceRulePack> RulePack =
        new(DeviceRulePackLoader.LoadDefault, isThreadSafe: true);
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint IoctlAtaPassThrough = 0x0004D02C;
    private const uint IoctlScsiPassThrough = 0x0004D004;
    private const ushort AtaFlagsDrdyRequired = 0x0001;
    private const ushort AtaFlagsDataIn = 0x0002;
    private const byte ScsiIoctlDataIn = 1;
    private const byte AtaIdentifyDevice = 0xEC;
    private const byte AtaSmartCommand = 0xB0;
    private const byte SmartReadData = 0xD0;
    private const byte SmartReadThresholds = 0xD1;
    private const int SectorSize = 512;
    private const int SenseLength = 32;

    public static WindowsAtaDeviceSnapshot? TryRead(
        string deviceId,
        bool preferSat,
        bool isSolidStateHint)
    {
        if (!OperatingSystem.IsWindows() ||
            !int.TryParse(deviceId, out var physicalDriveNumber) ||
            physicalDriveNumber < 0)
        {
            return null;
        }

        using var handle = CreateFile(
            $@"\\.\PhysicalDrive{physicalDriveNumber}",
            GenericRead | GenericWrite,
            FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero,
            FileMode.Open,
            0,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return null;
        }

        var identityBytes = TryReadSector(handle, AtaIdentifyDevice, 0, preferSat);
        if (identityBytes is null ||
            !AtaIdentifyParser.TryParse(identityBytes, out var identity))
        {
            return null;
        }

        AtaSmartSnapshot? smart = null;
        if (identity!.SmartSupported)
        {
            var smartBytes = TryReadSector(handle, AtaSmartCommand, SmartReadData, preferSat);
            var thresholdBytes = TryReadSector(
                handle,
                AtaSmartCommand,
                SmartReadThresholds,
                preferSat);
            if (smartBytes is not null)
            {
                var ruleMatch = AtaSmartRuleMatcher.Match(
                    RulePack.Value,
                    identity.Model,
                    identity.FirmwareVersion,
                    AtaSmartDataParser.ReadAttributeIds(smartBytes));
                AtaSmartDataParser.TryParse(
                    smartBytes,
                    thresholdBytes ?? Array.Empty<byte>(),
                    identity.IsSolidState ?? isSolidStateHint,
                    ruleMatch,
                    out smart);
            }
        }

        return new WindowsAtaDeviceSnapshot(identity, smart, preferSat, RulePack.Value.PackVersion);
    }

    private static byte[]? TryReadSector(
        SafeFileHandle handle,
        byte command,
        byte feature,
        bool preferSat)
    {
        if (preferSat)
        {
            return TryScsiAtaPassThrough(handle, command, feature, use16ByteCdb: true)
                   ?? TryScsiAtaPassThrough(handle, command, feature, use16ByteCdb: false)
                   ?? TryAtaPassThrough(handle, command, feature);
        }

        return TryAtaPassThrough(handle, command, feature)
               ?? TryScsiAtaPassThrough(handle, command, feature, use16ByteCdb: true)
               ?? TryScsiAtaPassThrough(handle, command, feature, use16ByteCdb: false);
    }

    private static byte[]? TryAtaPassThrough(
        SafeFileHandle handle,
        byte command,
        byte feature)
    {
        var dataBufferOffsetField = IntPtr.Size == 8 ? 24 : 20;
        var previousTaskFileOffset = dataBufferOffsetField + IntPtr.Size;
        var currentTaskFileOffset = previousTaskFileOffset + 8;
        var headerSize = currentTaskFileOffset + 8;
        var input = new byte[headerSize];

        BinaryPrimitives.WriteUInt16LittleEndian(input.AsSpan(0, 2), (ushort)headerSize);
        BinaryPrimitives.WriteUInt16LittleEndian(
            input.AsSpan(2, 2),
            AtaFlagsDrdyRequired | AtaFlagsDataIn);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(8, 4), SectorSize);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(12, 4), 5);
        WriteNativeUInt(input.AsSpan(dataBufferOffsetField, IntPtr.Size), (ulong)headerSize);
        WriteTaskFile(input.AsSpan(currentTaskFileOffset, 8), command, feature);

        var output = new byte[headerSize + SectorSize];
        if (!DeviceIoControl(
                handle,
                IoctlAtaPassThrough,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out var returnedBytes,
                IntPtr.Zero) ||
            returnedBytes < headerSize + SectorSize)
        {
            return null;
        }

        var status = output[currentTaskFileOffset + 6];
        if ((status & 0x01) != 0)
        {
            return null;
        }

        return CopyMeaningfulSector(output.AsSpan(headerSize, SectorSize));
    }

    private static byte[]? TryScsiAtaPassThrough(
        SafeFileHandle handle,
        byte command,
        byte feature,
        bool use16ByteCdb)
    {
        var dataBufferOffsetField = IntPtr.Size == 8 ? 24 : 20;
        var senseInfoOffsetField = dataBufferOffsetField + IntPtr.Size;
        var cdbOffset = senseInfoOffsetField + 4;
        var headerSize = Align(cdbOffset + 16, IntPtr.Size);
        var senseOffset = headerSize;
        var dataOffset = Align(senseOffset + SenseLength, IntPtr.Size);
        var totalSize = dataOffset + SectorSize;
        var input = new byte[totalSize];

        BinaryPrimitives.WriteUInt16LittleEndian(input.AsSpan(0, 2), (ushort)headerSize);
        input[6] = use16ByteCdb ? (byte)16 : (byte)12;
        input[7] = SenseLength;
        input[8] = ScsiIoctlDataIn;
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(12, 4), SectorSize);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(16, 4), 5);
        WriteNativeUInt(input.AsSpan(dataBufferOffsetField, IntPtr.Size), (ulong)dataOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(senseInfoOffsetField, 4), (uint)senseOffset);
        WriteSatCdb(input.AsSpan(cdbOffset, 16), command, feature, use16ByteCdb);

        var output = new byte[totalSize];
        if (!DeviceIoControl(
                handle,
                IoctlScsiPassThrough,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out var returnedBytes,
                IntPtr.Zero) ||
            returnedBytes < dataOffset + SectorSize)
        {
            return null;
        }

        return CopyMeaningfulSector(output.AsSpan(dataOffset, SectorSize));
    }

    private static void WriteTaskFile(Span<byte> taskFile, byte command, byte feature)
    {
        taskFile.Clear();
        taskFile[0] = feature;
        taskFile[1] = 1;
        taskFile[2] = feature == 0 ? (byte)0 : (byte)1;
        taskFile[3] = feature == 0 ? (byte)0 : (byte)0x4F;
        taskFile[4] = feature == 0 ? (byte)0 : (byte)0xC2;
        taskFile[5] = 0xA0;
        taskFile[6] = command;
    }

    private static void WriteSatCdb(
        Span<byte> cdb,
        byte command,
        byte feature,
        bool use16ByteCdb)
    {
        cdb.Clear();
        if (use16ByteCdb)
        {
            cdb[0] = 0x85;
            cdb[1] = 0x08;
            cdb[2] = 0x2E;
            cdb[4] = feature;
            cdb[6] = 1;
            cdb[8] = feature == 0 ? (byte)0 : (byte)1;
            cdb[10] = feature == 0 ? (byte)0 : (byte)0x4F;
            cdb[12] = feature == 0 ? (byte)0 : (byte)0xC2;
            cdb[13] = 0xA0;
            cdb[14] = command;
            return;
        }

        cdb[0] = 0xA1;
        cdb[1] = 0x08;
        cdb[2] = 0x2E;
        cdb[3] = feature;
        cdb[4] = 1;
        cdb[5] = feature == 0 ? (byte)0 : (byte)1;
        cdb[6] = feature == 0 ? (byte)0 : (byte)0x4F;
        cdb[7] = feature == 0 ? (byte)0 : (byte)0xC2;
        cdb[8] = 0xA0;
        cdb[9] = command;
    }

    private static byte[]? CopyMeaningfulSector(ReadOnlySpan<byte> sector)
    {
        foreach (var value in sector)
        {
            if (value != 0)
            {
                return sector.ToArray();
            }
        }

        return null;
    }

    private static void WriteNativeUInt(Span<byte> target, ulong value)
    {
        if (IntPtr.Size == 8)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(target, value);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(target, checked((uint)value));
        }
    }

    private static int Align(int value, int alignment) =>
        (value + alignment - 1) / alignment * alignment;

    [System.Runtime.InteropServices.DllImport(
        "kernel32.dll",
        EntryPoint = "CreateFileW",
        SetLastError = true,
        CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        FileShare shareMode,
        IntPtr securityAttributes,
        FileMode creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint controlCode,
        [System.Runtime.InteropServices.In]
        byte[] inputBuffer,
        uint inputBufferSize,
        [System.Runtime.InteropServices.Out]
        byte[] outputBuffer,
        uint outputBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);
}

internal sealed record WindowsAtaDeviceSnapshot(
    AtaIdentitySnapshot Identity,
    AtaSmartSnapshot? Smart,
    bool UsedSatTransport,
    string RulePackVersion);
