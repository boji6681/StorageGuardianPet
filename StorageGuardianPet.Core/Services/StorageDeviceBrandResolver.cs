// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

namespace StorageGuardianPet.Core.Services;

/// <summary>
/// 规范化 Windows/设备固件提供的厂商名称；只有厂商字段缺失时才根据明确型号前缀回退。
/// </summary>
public static class StorageDeviceBrandResolver
{
    private static readonly (string Token, string Brand)[] KnownBrands =
    [
        ("WESTERN DIGITAL", "Western Digital"),
        ("WDC", "Western Digital"),
        ("WD_", "Western Digital"),
        ("WDS", "Western Digital"),
        ("SAMSUNG", "Samsung"),
        ("SEAGATE", "Seagate"),
        ("ST", "Seagate"),
        ("TOSHIBA", "Toshiba"),
        ("KIOXIA", "Kioxia"),
        ("CRUCIAL", "Crucial"),
        ("MICRON", "Micron"),
        ("KINGSTON", "Kingston"),
        ("SANDISK", "SanDisk"),
        ("SK HYNIX", "SK hynix"),
        ("HFS", "SK hynix"),
        ("INTEL", "Intel"),
        ("SOLIDIGM", "Solidigm"),
        ("PLEXTOR", "Plextor"),
        ("ADATA", "ADATA"),
        ("LEXAR", "Lexar"),
        ("FANXIANG", "Fanxiang"),
        ("GLOWAY", "GLOWAY")
    ];

    public static string? Resolve(string? reportedManufacturer, string? model)
    {
        var manufacturer = Clean(reportedManufacturer);
        if (!IsGeneric(manufacturer))
        {
            return NormalizeKnownBrand(manufacturer!) ?? manufacturer;
        }

        var modelText = Clean(model);
        return modelText is null ? null : NormalizeKnownBrand(modelText);
    }

    private static string? NormalizeKnownBrand(string value)
    {
        foreach (var (token, brand) in KnownBrands)
        {
            var prefixOnly = token.Length <= 3 || token.Contains('_');
            if (value.StartsWith(token, StringComparison.OrdinalIgnoreCase) ||
                (!prefixOnly && value.Contains(token, StringComparison.OrdinalIgnoreCase)))
            {
                return brand;
            }
        }

        return null;
    }

    private static string? Clean(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static bool IsGeneric(string? value) =>
        value is null ||
        value.Equals("NVMe", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("ATA", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("SCSI", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("Standard disk drives", StringComparison.OrdinalIgnoreCase);
}
