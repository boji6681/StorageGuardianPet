// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows;
using StorageGuardianPet.ViewModels;

namespace StorageGuardianPet.DiskDetailsUI;

public partial class DiskDetailsWindow : Window
{
    public DiskDetailsWindow(PetViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ExportDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = ((PetViewModel)DataContext).ExportSelectedDiskDiagnostics();
            System.Windows.MessageBox.Show(
                this,
                $"设备诊断信息已保存：\n{path}\n\n完整序列号已自动脱敏。",
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(
                this,
                $"暂时无法导出设备诊断信息：\n{exception.Message}",
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
