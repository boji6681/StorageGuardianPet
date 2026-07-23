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
/// 直接通过 Windows 存储协议查询读取 NVMe SMART/Health 日志。
/// 由 LocalSystem 监控服务调用，不要求用户安装第三方驱动或工具。
/// </summary>
internal static class WindowsNvmeSmartReader
{
    private const uint IoctlStorageQueryProperty = 0x002D1400;
    // Windows SDK 为兼容历史枚举，StorageDeviceIoCapabilityProperty 显式从 48 开始。
    private const uint StorageAdapterProtocolSpecificProperty = 49;
    private const uint StorageDeviceProtocolSpecificProperty = 50;
    private const uint PropertyStandardQuery = 0;
    private const uint ProtocolTypeNvme = 3;
    private const uint NvmeDataTypeIdentify = 1;
    private const uint NvmeDataTypeLogPage = 2;
    private const uint NvmeIdentifyCnsController = 1;
    private const uint NvmeHealthInformationLogPage = 2;
    private const int PropertyQueryHeaderSize = 8;
    private const int ProtocolSpecificDataSize = 40;

    public static NvmeHealthLogSnapshot? TryRead(string deviceId)
    {
        if (!OperatingSystem.IsWindows() ||
            !int.TryParse(deviceId, out var physicalDriveNumber) ||
            physicalDriveNumber < 0)
        {
            return null;
        }

        using var handle = CreateFile(
            $@"\\.\PhysicalDrive{physicalDriveNumber}",
            0,
            FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero,
            FileMode.Open,
            0,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return null;
        }

        return TryQuery(handle, StorageAdapterProtocolSpecificProperty)
               ?? TryQuery(handle, StorageDeviceProtocolSpecificProperty);
    }

    public static NvmeIdentitySnapshot? TryReadIdentity(string deviceId)
    {
        if (!OperatingSystem.IsWindows() ||
            !int.TryParse(deviceId, out var physicalDriveNumber) ||
            physicalDriveNumber < 0)
        {
            return null;
        }

        using var handle = CreateFile(
            $@"\\.\PhysicalDrive{physicalDriveNumber}",
            0,
            FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero,
            FileMode.Open,
            0,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return null;
        }

        return TryQueryIdentity(handle, StorageAdapterProtocolSpecificProperty)
               ?? TryQueryIdentity(handle, StorageDeviceProtocolSpecificProperty);
    }

    private static NvmeHealthLogSnapshot? TryQuery(
        SafeFileHandle handle,
        uint propertyId)
    {
        var input = new byte[PropertyQueryHeaderSize + ProtocolSpecificDataSize];
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(0, 4), propertyId);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(4, 4), PropertyStandardQuery);

        var protocol = input.AsSpan(PropertyQueryHeaderSize, ProtocolSpecificDataSize);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(0, 4), ProtocolTypeNvme);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(4, 4), NvmeDataTypeLogPage);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(8, 4), NvmeHealthInformationLogPage);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(16, 4), ProtocolSpecificDataSize);
        BinaryPrimitives.WriteUInt32LittleEndian(
            protocol.Slice(20, 4),
            NvmeHealthLogParser.RequiredLength);

        var output = new byte[
            PropertyQueryHeaderSize + ProtocolSpecificDataSize + NvmeHealthLogParser.RequiredLength];
        if (!DeviceIoControl(
                handle,
                IoctlStorageQueryProperty,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out var returnedBytes,
                IntPtr.Zero) ||
            returnedBytes < PropertyQueryHeaderSize + ProtocolSpecificDataSize)
        {
            return null;
        }

        var returnedProtocol = output.AsSpan(
            PropertyQueryHeaderSize,
            ProtocolSpecificDataSize);
        var dataOffset = BinaryPrimitives.ReadUInt32LittleEndian(returnedProtocol.Slice(16, 4));
        var dataLength = BinaryPrimitives.ReadUInt32LittleEndian(returnedProtocol.Slice(20, 4));
        var absoluteOffset = checked(PropertyQueryHeaderSize + (int)dataOffset);
        if (dataLength < NvmeHealthLogParser.RequiredLength ||
            absoluteOffset < PropertyQueryHeaderSize + ProtocolSpecificDataSize ||
            absoluteOffset + NvmeHealthLogParser.RequiredLength > returnedBytes ||
            absoluteOffset + NvmeHealthLogParser.RequiredLength > output.Length)
        {
            return null;
        }

        return NvmeHealthLogParser.TryParse(
            output.AsSpan(absoluteOffset, NvmeHealthLogParser.RequiredLength),
            out var snapshot)
            ? snapshot
            : null;
    }

    private static NvmeIdentitySnapshot? TryQueryIdentity(
        SafeFileHandle handle,
        uint propertyId)
    {
        var input = new byte[PropertyQueryHeaderSize + ProtocolSpecificDataSize];
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(0, 4), propertyId);
        BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(4, 4), PropertyStandardQuery);

        var protocol = input.AsSpan(PropertyQueryHeaderSize, ProtocolSpecificDataSize);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(0, 4), ProtocolTypeNvme);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(4, 4), NvmeDataTypeIdentify);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(8, 4), NvmeIdentifyCnsController);
        BinaryPrimitives.WriteUInt32LittleEndian(protocol.Slice(16, 4), ProtocolSpecificDataSize);
        BinaryPrimitives.WriteUInt32LittleEndian(
            protocol.Slice(20, 4),
            NvmeIdentifyControllerParser.RequiredLength);

        var output = new byte[
            PropertyQueryHeaderSize + ProtocolSpecificDataSize +
            NvmeIdentifyControllerParser.RequiredLength];
        if (!DeviceIoControl(
                handle,
                IoctlStorageQueryProperty,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out var returnedBytes,
                IntPtr.Zero) ||
            returnedBytes < PropertyQueryHeaderSize + ProtocolSpecificDataSize)
        {
            return null;
        }

        var returnedProtocol = output.AsSpan(
            PropertyQueryHeaderSize,
            ProtocolSpecificDataSize);
        var dataOffset = BinaryPrimitives.ReadUInt32LittleEndian(returnedProtocol.Slice(16, 4));
        var dataLength = BinaryPrimitives.ReadUInt32LittleEndian(returnedProtocol.Slice(20, 4));
        var absoluteOffset = checked(PropertyQueryHeaderSize + (int)dataOffset);
        if (dataLength < NvmeIdentifyControllerParser.RequiredLength ||
            absoluteOffset < PropertyQueryHeaderSize + ProtocolSpecificDataSize ||
            absoluteOffset + NvmeIdentifyControllerParser.RequiredLength > returnedBytes ||
            absoluteOffset + NvmeIdentifyControllerParser.RequiredLength > output.Length)
        {
            return null;
        }

        return NvmeIdentifyControllerParser.TryParse(
            output.AsSpan(absoluteOffset, NvmeIdentifyControllerParser.RequiredLength),
            out var snapshot)
            ? snapshot
            : null;
    }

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
