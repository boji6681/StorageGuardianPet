// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows;
using System.Windows.Controls;
using StorageGuardianPet.Themes;

namespace StorageGuardianPet.SettingsUI;

public partial class ThemeSettingsWindow : Window
{
    private readonly ThemeManager _themeManager;
    private bool _initializing = true;

    public ThemeSettingsWindow(ThemeManager themeManager)
    {
        _themeManager = themeManager;
        InitializeComponent();
        ThemeList.ItemsSource = _themeManager.Themes;
        ThemeList.SelectedValue = _themeManager.CurrentTheme.Id;
        _themeManager.ThemeChanged += ThemeManager_ThemeChanged;
        _initializing = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        _themeManager.ThemeChanged -= ThemeManager_ThemeChanged;
        base.OnClosed(e);
    }

    private void ThemeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || ThemeList.SelectedItem is not ThemeDefinition theme)
        {
            return;
        }

        _themeManager.SelectTheme(theme.Id);
    }

    private void ThemeManager_ThemeChanged(object? sender, ThemeDefinition theme)
    {
        if (!string.Equals(
                ThemeList.SelectedValue as string,
                theme.Id,
                StringComparison.OrdinalIgnoreCase))
        {
            ThemeList.SelectedValue = theme.Id;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
