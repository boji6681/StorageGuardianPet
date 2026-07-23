// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows;
using System.Windows.Media;
using StorageGuardianPet.Core.Services;

namespace StorageGuardianPet.Themes;

/// <summary>
/// 将主题颜色写入 WPF 动态资源，并负责即时切换与便携配置保存。
/// </summary>
public sealed class ThemeManager
{
    private readonly ThemePreferenceStore _preferenceStore;

    public ThemeManager(ThemePreferenceStore preferenceStore)
    {
        _preferenceStore = preferenceStore;
        var savedThemeId = _preferenceStore.Load(ThemeCatalog.DefaultThemeId);
        CurrentTheme = FindTheme(savedThemeId)
            ?? FindTheme(ThemeCatalog.DefaultThemeId)
            ?? ThemeCatalog.All[0];
        ApplyResources(CurrentTheme);
    }

    public event EventHandler<ThemeDefinition>? ThemeChanged;

    public IReadOnlyList<ThemeDefinition> Themes => ThemeCatalog.All;

    public ThemeDefinition CurrentTheme { get; private set; }

    public bool SelectTheme(string themeId)
    {
        var theme = FindTheme(themeId);
        if (theme is null)
        {
            return false;
        }

        ApplyResources(theme);
        CurrentTheme = theme;
        _preferenceStore.Save(theme.Id);
        ThemeChanged?.Invoke(this, theme);
        return true;
    }

    private static ThemeDefinition? FindTheme(string? themeId) =>
        ThemeCatalog.All.FirstOrDefault(item => string.Equals(
            item.Id,
            themeId,
            StringComparison.OrdinalIgnoreCase));

    private static void ApplyResources(ThemeDefinition theme)
    {
        var resources = System.Windows.Application.Current.Resources;
        SetBrush(resources, "ThemePanelBrush", theme.PanelColor);
        SetBrush(resources, "ThemeSurfaceBrush", theme.SurfaceColor);
        SetBrush(resources, "ThemeSurfaceAltBrush", theme.SurfaceAltColor);
        SetBrush(resources, "ThemeSurfaceSubtleBrush", WithAlpha(theme.PrimaryColor, 0x12));
        SetBrush(resources, "ThemePrimaryBrush", theme.PrimaryColor);
        SetBrush(resources, "ThemePrimaryHoverBrush", theme.PrimaryHoverColor);
        SetBrush(resources, "ThemePrimarySoftBrush", WithAlpha(theme.PrimaryColor, 0x28));
        SetBrush(resources, "ThemeAccentBrush", theme.AccentColor);
        SetBrush(resources, "ThemeAccentSoftBrush", WithAlpha(theme.AccentColor, 0x25));
        SetBrush(resources, "ThemeTextBrush", theme.TextColor);
        SetBrush(resources, "ThemeMutedTextBrush", theme.MutedTextColor);
        SetBrush(resources, "ThemeSecondaryTextBrush", WithAlpha(theme.TextColor, 0xC7));
        SetBrush(resources, "ThemeBorderBrush", theme.BorderColor);
        SetBrush(resources, "ThemeDividerBrush", WithAlpha(theme.BorderColor, 0xB8));
        SetBrush(resources, "ThemeReadBrush", theme.ReadColor);
        SetBrush(resources, "ThemeWriteBrush", theme.WriteColor);
        SetBrush(resources, "ThemeHealthBrush", theme.HealthColor);
        SetBrush(resources, "ThemeHealthSoftBrush", WithAlpha(theme.HealthColor, 0x24));
        SetBrush(resources, "ThemeWarningBrush", theme.WarningColor);
        SetBrush(resources, "ThemeWarningSoftBrush", WithAlpha(theme.WarningColor, 0x2B));
        SetBrush(resources, "ThemeWarningTextBrush", theme.WarningTextColor);
        resources["ThemeShadowColor"] = WithAlphaColor(theme.ShadowColor, 0x70);
        resources["ThemePetGlowColor"] = WithAlphaColor(theme.PrimaryColor, 0x8A);
    }

    private static void SetBrush(ResourceDictionary resources, string key, string colorText)
    {
        var brush = new SolidColorBrush(ParseColor(colorText));
        brush.Freeze();
        resources[key] = brush;
    }

    private static string WithAlpha(string colorText, byte alpha)
    {
        var color = ParseColor(colorText);
        return $"#{alpha:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static System.Windows.Media.Color WithAlphaColor(string colorText, byte alpha)
    {
        var color = ParseColor(colorText);
        return System.Windows.Media.Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    private static System.Windows.Media.Color ParseColor(string colorText) =>
        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorText);
}
