// Storage Guardian Pet（硬盘守护精灵）original project identity.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using StorageGuardianPet.Core;
using MessageBox = System.Windows.MessageBox;

namespace StorageGuardianPet.AboutUI;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"版本 {ProjectIdentity.Version}";
        AuthorText.Text = ProjectIdentity.OriginalAuthor;
        ProjectIdText.Text = ProjectIdentity.ProjectId;
        CreatedDateText.Text = ProjectIdentity.ProjectCreatedDate;
        RepositoryText.Text = ProjectIdentity.RepositoryUrl;
        RepositoryLink.NavigateUri = new Uri(ProjectIdentity.RepositoryUrl);
        CopyrightText.Text = ProjectIdentity.CopyrightNotice;
    }

    private void RepositoryLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        OpenRepository();
        e.Handled = true;
    }

    private void OpenRepositoryButton_Click(object sender, RoutedEventArgs e) => OpenRepository();

    private static void OpenRepository()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ProjectIdentity.RepositoryUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                "无法打开项目地址：" + exception.Message,
                "关于硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void CopyProjectInfoButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(ProjectIdentity.AttributionText);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                "无法复制项目信息：" + exception.Message,
                "关于硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
