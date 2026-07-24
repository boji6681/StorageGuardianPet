// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Text.Json;
using System.Text.Json.Serialization;
using StorageGuardianPet.Core.Models;

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 加载可审计的设备解释规则包。正式解析优先使用随程序签入并内嵌的规则；
/// 外部副本仅在内嵌资源不可用时兜底，避免本地文件被误改后静默影响数值。
/// </summary>
public static class DeviceRulePackLoader
{
    private const string EmbeddedResourceName = "StorageGuardianPet.DeviceRules.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static DeviceRulePack LoadDefault()
    {
        using var stream = typeof(DeviceRulePackLoader).Assembly
            .GetManifestResourceStream(EmbeddedResourceName);
        if (stream is not null)
        {
            var embedded = JsonSerializer.Deserialize<DeviceRulePack>(stream, JsonOptions);
            if (IsSupported(embedded))
            {
                return embedded!;
            }
        }

        foreach (var path in GetExternalCandidates())
        {
            var external = TryLoadFile(path);
            if (IsSupported(external))
            {
                return external!;
            }
        }

        return new DeviceRulePack { SchemaVersion = 1, PackVersion = "empty" };
    }

    public static DeviceRulePack? TryLoadFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<DeviceRulePack>(stream, JsonOptions);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static bool IsSupported(DeviceRulePack? pack) =>
        pack is { SchemaVersion: 1 } &&
        !string.IsNullOrWhiteSpace(pack.PackVersion);

    private static IEnumerable<string> GetExternalCandidates()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "DeviceRules", "device-rules.json");

        var parent = Directory.GetParent(AppContext.BaseDirectory)?.FullName;
        if (!string.IsNullOrWhiteSpace(parent))
        {
            yield return Path.Combine(parent, "DeviceRules", "device-rules.json");
        }
    }
}
