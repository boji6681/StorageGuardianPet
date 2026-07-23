// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Drawing;
using System.Windows.Threading;
using StorageGuardianPet.PetUI;
using WinForms = System.Windows.Forms;

namespace StorageGuardianPet.TrayManager;

/// <summary>
/// 托盘常驻入口。桌宠隐藏后，用户仍可从任务栏通知区域找回程序。
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly PetWindow _petWindow;
    private readonly Func<bool> _toggleAutoStart;
    private readonly Func<bool> _isAutoStartEnabled;
    private readonly Action _exitApplication;
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ToolStripMenuItem _showPetItem;
    private readonly WinForms.ToolStripMenuItem _hidePetItem;
    private readonly WinForms.ToolStripMenuItem _autoStartItem;
    private readonly WinForms.ToolStripMenuItem _sendReportItem;
    private Icon _icon;

    public TrayIconManager(
        PetWindow petWindow,
        Func<bool> toggleAutoStart,
        Func<bool> isAutoStartEnabled,
        Action showHistory,
        Action openDataDirectory,
        Action sendReport,
        Action showMailSettings,
        Action showThemeSettings,
        Action showAbout,
        Action exitApplication)
    {
        _dispatcher = petWindow.Dispatcher;
        _petWindow = petWindow;
        _toggleAutoStart = toggleAutoStart;
        _isAutoStartEnabled = isAutoStartEnabled;
        _exitApplication = exitApplication;
        _icon = CreateTrayIcon();

        _showPetItem = new WinForms.ToolStripMenuItem("显示桌面宠物");
        _hidePetItem = new WinForms.ToolStripMenuItem("隐藏桌面宠物");
        var showPanelItem = new WinForms.ToolStripMenuItem("打开信息面板");
        var showHistoryItem = new WinForms.ToolStripMenuItem("查看历史记录");
        var openDataDirectoryItem = new WinForms.ToolStripMenuItem("打开程序数据目录");
        _sendReportItem = new WinForms.ToolStripMenuItem("立即发送日报");
        var mailSettingsItem = new WinForms.ToolStripMenuItem("邮件设置");
        var themeSettingsItem = new WinForms.ToolStripMenuItem("外观主题（10 套）");
        var aboutItem = new WinForms.ToolStripMenuItem("关于硬盘桌面助手");
        _autoStartItem = new WinForms.ToolStripMenuItem("开机自动启动");
        var exitItem = new WinForms.ToolStripMenuItem("退出硬盘桌面助手");

        _showPetItem.Click += (_, _) => InvokeOnUi(_petWindow.ShowPet);
        _hidePetItem.Click += (_, _) => InvokeOnUi(_petWindow.HidePet);
        showPanelItem.Click += (_, _) => InvokeOnUi(_petWindow.ShowInformationPanel);
        showHistoryItem.Click += (_, _) => InvokeOnUi(showHistory);
        openDataDirectoryItem.Click += (_, _) => InvokeOnUi(openDataDirectory);
        _sendReportItem.Click += (_, _) => InvokeOnUi(sendReport);
        mailSettingsItem.Click += (_, _) => InvokeOnUi(showMailSettings);
        themeSettingsItem.Click += (_, _) => InvokeOnUi(showThemeSettings);
        aboutItem.Click += (_, _) => InvokeOnUi(showAbout);
        _autoStartItem.Click += (_, _) => InvokeOnUi(() => _toggleAutoStart());
        exitItem.Click += (_, _) => InvokeOnUi(_exitApplication);

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.AddRange([
            _showPetItem,
            _hidePetItem,
            showPanelItem,
            showHistoryItem,
            openDataDirectoryItem,
            _sendReportItem,
            mailSettingsItem,
            themeSettingsItem,
            new WinForms.ToolStripSeparator(),
            _autoStartItem,
            new WinForms.ToolStripSeparator(),
            aboutItem,
            exitItem
        ]);
        menu.Opening += (_, _) => UpdateMenuState();

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _icon,
            Text = "硬盘桌面助手",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.MouseClick += (_, eventArgs) =>
        {
            if (eventArgs.Button == WinForms.MouseButtons.Left)
            {
                InvokeOnUi(_petWindow.ShowPet);
            }
        };
        _notifyIcon.DoubleClick += (_, _) => InvokeOnUi(_petWindow.ShowInformationPanel);
        _notifyIcon.BalloonTipClicked += (_, _) => InvokeOnUi(_petWindow.ShowInformationPanel);
    }

    public void ShowWriteWarning(string message)
    {
        InvokeOnUi(() => _notifyIcon.ShowBalloonTip(
            5000,
            "硬盘守护精灵",
            message,
            WinForms.ToolTipIcon.Warning));
    }

    public void SetReportBusy(bool busy)
    {
        InvokeOnUi(() =>
        {
            _sendReportItem.Enabled = !busy;
            _sendReportItem.Text = busy ? "正在发送日报…" : "立即发送日报";
        });
    }

    public void ShowReportStatus(string message, bool success)
    {
        InvokeOnUi(() => _notifyIcon.ShowBalloonTip(
            6000,
            success ? "硬盘守护精灵 · 日报" : "硬盘守护精灵 · 日报提醒",
            message,
            success ? WinForms.ToolTipIcon.Info : WinForms.ToolTipIcon.Warning));
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _icon.Dispose();
    }

    private void UpdateMenuState()
    {
        _showPetItem.Enabled = !_petWindow.IsVisible;
        _hidePetItem.Enabled = _petWindow.IsVisible;
        _autoStartItem.Checked = _isAutoStartEnabled();
    }

    private void InvokeOnUi(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            _dispatcher.BeginInvoke(action);
        }
    }

    /// <summary>
    /// 托盘与 EXE 共用同一个内嵌多尺寸 ICO，避免 Windows 通知区域显示成另一套图标。
    /// </summary>
    private static Icon CreateTrayIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Resources/StorageGuardianPetTray.ico", UriKind.Absolute))
            ?? throw new InvalidOperationException("无法读取内嵌的粉色猫咪程序图标。");

        using var stream = resource.Stream;
        using var sourceIcon = new Icon(stream, 32, 32);
        return (Icon)sourceIcon.Clone();
    }
}
