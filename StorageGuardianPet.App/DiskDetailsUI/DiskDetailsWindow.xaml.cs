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
}
