// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using StorageGuardianPet.Services;

namespace StorageGuardianPet.SettingsUI;

public partial class MailSettingsWindow : Window
{
    private readonly MailSettingsStore _settingsStore;
    private readonly WindowsCredentialStore _credentialStore;
    private readonly SmtpMailSender _mailSender;
    private readonly CancellationTokenSource _stopping = new();

    public MailSettingsWindow(
        MailSettingsStore settingsStore,
        WindowsCredentialStore credentialStore,
        SmtpMailSender mailSender)
    {
        _settingsStore = settingsStore;
        _credentialStore = credentialStore;
        _mailSender = mailSender;
        InitializeComponent();
        LoadSettings();
    }

    protected override void OnClosed(EventArgs e)
    {
        _stopping.Cancel();
        _stopping.Dispose();
        base.OnClosed(e);
    }

    private void LoadSettings()
    {
        var settings = _settingsStore.Load();
        EnableDailyReportCheckBox.IsChecked = settings.EnableDailyReport;
        HostTextBox.Text = settings.SmtpHost;
        PortTextBox.Text = settings.SmtpPort.ToString();
        UserNameTextBox.Text = settings.UserName;
        FromAddressTextBox.Text = settings.FromAddress;
        ToAddressesTextBox.Text = settings.ToAddresses;
        PasswordInput.Password = _credentialStore.ReadPassword() ?? string.Empty;
        SecurityComboBox.SelectedItem = SecurityComboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(
                Convert.ToString(item.Tag),
                settings.SecurityMode.ToString(),
                StringComparison.OrdinalIgnoreCase))
            ?? SecurityComboBox.Items[0];
    }

    private MailSettings ReadSettings()
    {
        _ = int.TryParse(PortTextBox.Text.Trim(), out var port);
        var securityText = Convert.ToString((SecurityComboBox.SelectedItem as ComboBoxItem)?.Tag);
        _ = Enum.TryParse<MailSecurityMode>(securityText, out var security);
        return new MailSettings(
            EnableDailyReportCheckBox.IsChecked == true,
            HostTextBox.Text.Trim(),
            port,
            security,
            UserNameTextBox.Text.Trim(),
            FromAddressTextBox.Text.Trim(),
            ToAddressesTextBox.Text.Trim());
    }

    private bool TrySave(out MailSettings settings)
    {
        settings = ReadSettings();
        var errors = settings.Validate();
        if (errors.Count > 0)
        {
            SetStatus(string.Join("；", errors), false);
            return false;
        }

        try
        {
            _settingsStore.Save(settings);
            _credentialStore.SavePassword(settings.UserName, PasswordInput.Password);
            return true;
        }
        catch (Exception exception)
        {
            SetStatus("保存失败：" + exception.Message, false);
            return false;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (TrySave(out _))
        {
            SetStatus("邮件设置已保存。", true);
        }
    }

    private async void TestButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TrySave(out var settings))
        {
            return;
        }

        SetBusy(true);
        SetStatus("正在连接 SMTP 服务器并发送测试邮件…", true);
        try
        {
            await _mailSender.SendTestAsync(
                settings,
                PasswordInput.Password,
                _stopping.Token);
            SetStatus("测试邮件发送成功，请检查收件箱。", true);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // 窗口关闭后停止测试。
        }
        catch (Exception exception)
        {
            SetStatus("测试邮件发送失败：" + exception.Message, false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void SetBusy(bool busy)
    {
        TestButton.IsEnabled = !busy;
        SaveButton.IsEnabled = !busy;
    }

    private void SetStatus(string message, bool success)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = new SolidColorBrush(
            success
                ? System.Windows.Media.Color.FromRgb(112, 231, 209)
                : System.Windows.Media.Color.FromRgb(255, 159, 67));
    }
}
