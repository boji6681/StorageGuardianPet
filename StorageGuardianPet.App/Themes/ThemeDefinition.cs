// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows.Media;

namespace StorageGuardianPet.Themes;

/// <summary>
/// 一套完整主题的语义颜色与宠物资源。控件只引用语义资源，不直接依赖具体颜色。
/// </summary>
public sealed record ThemeDefinition(
    string Id,
    string DisplayName,
    string Description,
    string PetFileName,
    string PanelColor,
    string SurfaceColor,
    string SurfaceAltColor,
    string PrimaryColor,
    string PrimaryHoverColor,
    string AccentColor,
    string TextColor,
    string MutedTextColor,
    string BorderColor,
    string ReadColor,
    string WriteColor,
    string HealthColor,
    string WarningColor,
    string WarningTextColor,
    string ShadowColor)
{
    public string PetResourceUri =>
        $"pack://application:,,,/Resources/Themes/{PetFileName}";

    public string GetPetActionResourceUri(string actionName) =>
        $"pack://application:,,,/Resources/Themes/Actions/{Id}/pet-{Id}-{actionName}.png";

    public System.Windows.Media.Brush PreviewPrimaryBrush => CreatePreviewBrush(PrimaryColor);

    public System.Windows.Media.Brush PreviewPanelBrush => CreatePreviewBrush(PanelColor);

    private static System.Windows.Media.Brush CreatePreviewBrush(string colorText)
    {
        var brush = new SolidColorBrush(
            (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorText));
        brush.Freeze();
        return brush;
    }
}
