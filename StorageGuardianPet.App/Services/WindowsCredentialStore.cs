// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace StorageGuardianPet.Services;

/// <summary>
/// SMTP 密码以 Windows DPAPI 加密后保存在便携目录。
/// 文件可以随目录备份；换到其他 Windows 用户或电脑后需重新输入密码。
/// </summary>
public sealed class WindowsCredentialStore
{
    private const string LegacyTargetName = "StorageGuardianPet.SMTP.Password";
    private const string ContentPrefix = "StorageGuardianPet.SMTP.v1\0";
    private const uint CredTypeGeneric = 1;
    private const uint CryptProtectUiForbidden = 0x1;
    private readonly string _filePath;
    private readonly bool _migrateLegacyCredential;

    public WindowsCredentialStore(string filePath, bool migrateLegacyCredential = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
        _migrateLegacyCredential = migrateLegacyCredential;
    }

    public string? ReadPassword()
    {
        var portable = ReadPortablePassword();
        if (portable is not null)
        {
            return portable;
        }

        var legacy = _migrateLegacyCredential ? ReadLegacyCredential() : null;
        if (legacy is null)
        {
            return null;
        }

        SavePassword(legacy.Value.UserName, legacy.Value.Password);
        return legacy.Value.Password;
    }

    public bool MigrateLegacyCredential()
    {
        if (!_migrateLegacyCredential || File.Exists(_filePath))
        {
            return false;
        }

        var legacy = ReadLegacyCredential();
        if (legacy is null)
        {
            return false;
        }

        SavePassword(legacy.Value.UserName, legacy.Value.Password);
        return string.Equals(ReadPortablePassword(), legacy.Value.Password, StringComparison.Ordinal);
    }

    public void SavePassword(string userName, string password)
    {
        var plainText = Encoding.UTF8.GetBytes(ContentPrefix + (password ?? string.Empty));
        var encrypted = Protect(plainText);
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temporaryPath = _filePath + ".tmp";
        File.WriteAllBytes(temporaryPath, encrypted);
        File.Move(temporaryPath, _filePath, overwrite: true);

        if (_migrateLegacyCredential &&
            string.Equals(ReadPortablePassword(), password ?? string.Empty, StringComparison.Ordinal))
        {
            TryDeleteLegacyCredential();
        }
    }

    private string? ReadPortablePassword()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var protectedBytes = File.ReadAllBytes(_filePath);
            var content = Encoding.UTF8.GetString(Unprotect(protectedBytes));
            return content.StartsWith(ContentPrefix, StringComparison.Ordinal)
                ? content[ContentPrefix.Length..]
                : null;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return null;
        }
    }

    private static (string UserName, string Password)? ReadLegacyCredential()
    {
        if (!CredRead(LegacyTargetName, CredTypeGeneric, 0, out var pointer))
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<NativeCredential>(pointer);
            var password = credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0
                ? string.Empty
                : Marshal.PtrToStringUni(
                    credential.CredentialBlob,
                    checked((int)credential.CredentialBlobSize / 2)) ?? string.Empty;
            return (credential.UserName ?? string.Empty, password);
        }
        finally
        {
            CredFree(pointer);
        }
    }

    private static byte[] Protect(byte[] data) => TransformData(data, protect: true);

    private static byte[] Unprotect(byte[] data) => TransformData(data, protect: false);

    private static byte[] TransformData(byte[] data, bool protect)
    {
        var inputPointer = Marshal.AllocHGlobal(data.Length);
        try
        {
            Marshal.Copy(data, 0, inputPointer, data.Length);
            var input = new DataBlob
            {
                DataLength = data.Length,
                DataPointer = inputPointer
            };
            DataBlob output;
            var success = protect
                ? CryptProtectData(
                    ref input,
                    "硬盘桌面助手 SMTP 密码",
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out output)
                : CryptUnprotectData(
                    ref input,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out output);
            if (!success)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                var result = new byte[output.DataLength];
                Marshal.Copy(output.DataPointer, result, 0, output.DataLength);
                return result;
            }
            finally
            {
                LocalFree(output.DataPointer);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }

    private static void TryDeleteLegacyCredential()
    {
        if (!CredDelete(LegacyTargetName, CredTypeGeneric, 0) && Marshal.GetLastWin32Error() != 1168)
        {
            // 删除旧凭据失败时保留它，不能影响已经保存的便携加密文件。
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int DataLength;
        public IntPtr DataPointer;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string UserName;
    }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        uint flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        IntPtr description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        uint flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}
