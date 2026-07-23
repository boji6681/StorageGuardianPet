// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Runtime.InteropServices;
using System.Text;

namespace StorageGuardianPet.SmartReader;

internal sealed record PcieLinkSnapshot(string? CurrentMode, string? MaximumMode);

/// <summary>
/// 从磁盘 PnP 节点向上定位 PCI 控制器，并读取 Windows 维护的 PCIe 链路属性。
/// 读取失败时返回 null，不根据型号猜测链路速度。
/// </summary>
internal static class WindowsPcieLinkReader
{
    private const uint CrSuccess = 0;
    private const int MaxParentDepth = 12;
    private static readonly Guid PciDevicePropertyCategory =
        new("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");

    public static PcieLinkSnapshot? TryRead(string? diskPnpDeviceId)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(diskPnpDeviceId))
        {
            return null;
        }

        try
        {
            if (CM_Locate_DevNodeW(out var deviceNode, diskPnpDeviceId, 0) != CrSuccess)
            {
                return null;
            }

            for (var depth = 0; depth < MaxParentDepth; depth++)
            {
                var instanceId = GetDeviceInstanceId(deviceNode);
                if (instanceId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                {
                    var current = FormatMode(
                        ReadUInt32Property(deviceNode, 9),
                        ReadUInt32Property(deviceNode, 10));
                    var maximum = FormatMode(
                        ReadUInt32Property(deviceNode, 11),
                        ReadUInt32Property(deviceNode, 12));
                    return current is null && maximum is null
                        ? null
                        : new PcieLinkSnapshot(current, maximum);
                }

                if (CM_Get_Parent(out var parent, deviceNode, 0) != CrSuccess)
                {
                    break;
                }

                deviceNode = parent;
            }
        }
        catch (Exception exception) when (
            exception is DllNotFoundException or EntryPointNotFoundException or SEHException)
        {
            // 旧版 Windows 或特殊存储驱动不提供这些属性。
        }

        return null;
    }

    private static string GetDeviceInstanceId(uint deviceNode)
    {
        var buffer = new StringBuilder(1024);
        return CM_Get_Device_IDW(deviceNode, buffer, buffer.Capacity, 0) == CrSuccess
            ? buffer.ToString()
            : string.Empty;
    }

    private static uint? ReadUInt32Property(uint deviceNode, uint propertyId)
    {
        var key = new DevPropKey(PciDevicePropertyCategory, propertyId);
        var buffer = new byte[8];
        var bufferSize = (uint)buffer.Length;
        var result = CM_Get_DevNode_PropertyW(
            deviceNode,
            ref key,
            out _,
            buffer,
            ref bufferSize,
            0);
        if (result != CrSuccess || bufferSize == 0)
        {
            return null;
        }

        return bufferSize >= sizeof(uint)
            ? BitConverter.ToUInt32(buffer, 0)
            : buffer[0];
    }

    private static string? FormatMode(uint? generation, uint? width)
    {
        if (generation is not (>= 1 and <= 7) || width is null or 0 or > 32)
        {
            return null;
        }

        return $"PCIe {generation}.0 x{width}";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey(Guid formatId, uint propertyId)
    {
        public Guid FormatId = formatId;
        public uint PropertyId = propertyId;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Locate_DevNodeW(
        out uint deviceNode,
        string deviceId,
        uint flags);

    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_Parent(
        out uint parentDeviceNode,
        uint deviceNode,
        uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_IDW(
        uint deviceNode,
        StringBuilder buffer,
        int bufferLength,
        uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_DevNode_PropertyW(
        uint deviceNode,
        ref DevPropKey propertyKey,
        out uint propertyType,
        [Out] byte[] propertyBuffer,
        ref uint propertyBufferSize,
        uint flags);
}
