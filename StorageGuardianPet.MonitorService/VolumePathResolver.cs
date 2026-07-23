// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Runtime.InteropServices;
using System.Text;

namespace StorageGuardianPet.MonitorService;

internal sealed class VolumePathResolver
{
    private readonly object _syncRoot = new();
    private IReadOnlyList<(string Prefix, string VolumeId)> _prefixes =
        Array.Empty<(string, string)>();
    private DateTimeOffset _lastRefresh = DateTimeOffset.MinValue;

    public VolumePathResolver()
    {
        Refresh();
    }

    public string? ResolveVolumeId(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var path = fileName.Trim();
        if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
        {
            return path[..2].ToUpperInvariant();
        }

        if (path.StartsWith(@"\??\", StringComparison.OrdinalIgnoreCase) &&
            path.Length >= 6 && char.IsLetter(path[4]) && path[5] == ':')
        {
            return path.Substring(4, 2).ToUpperInvariant();
        }

        EnsureFresh();
        lock (_syncRoot)
        {
            foreach (var (prefix, volumeId) in _prefixes)
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    (path.Length == prefix.Length || path[prefix.Length] == '\\'))
                {
                    return volumeId;
                }
            }
        }

        return null;
    }

    private void EnsureFresh()
    {
        if (DateTimeOffset.Now - _lastRefresh < TimeSpan.FromSeconds(30))
        {
            return;
        }

        Refresh();
    }

    private void Refresh()
    {
        var prefixes = new List<(string Prefix, string VolumeId)>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            var volumeId = drive.Name.TrimEnd('\\').ToUpperInvariant();
            if (volumeId.Length != 2 || volumeId[1] != ':')
            {
                continue;
            }

            var target = QueryTarget(volumeId);
            if (!string.IsNullOrWhiteSpace(target))
            {
                prefixes.Add((target.TrimEnd('\\'), volumeId));
            }
        }

        lock (_syncRoot)
        {
            _prefixes = prefixes
                .OrderByDescending(item => item.Prefix.Length)
                .ToArray();
            _lastRefresh = DateTimeOffset.Now;
        }
    }

    private static string? QueryTarget(string volumeId)
    {
        var buffer = new StringBuilder(32768);
        return QueryDosDevice(volumeId, buffer, buffer.Capacity) == 0
            ? null
            : buffer.ToString();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint QueryDosDevice(
        string lpDeviceName,
        StringBuilder lpTargetPath,
        int ucchMax);
}
