// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StorageGuardianPet.Core.Models;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.Themes;
using StorageGuardianPet.ViewModels;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using FormsScreen = System.Windows.Forms.Screen;

namespace StorageGuardianPet.PetUI;

public partial class PetWindow : Window
{
    private const int WmDeviceChange = 0x0219;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const double PanelWidth = 390;
    private const double PanelEstimatedHeight = 724;
    private const double PanelGap = 10;
    private readonly PetPositionStore _positionStore;
    private readonly PetViewModel _viewModel;
    private readonly DispatcherTimer _closePanelTimer;
    private readonly bool _showPanelOnStartup;
    private readonly string? _initialDriveId;
    private readonly Func<bool> _toggleAutoStart;
    private readonly Action _showHistory;
    private readonly Action _showThemeSettings;
    private readonly Action _showDiskDetails;
    private readonly Action _showAbout;
    private readonly Action _exitApplication;
    private readonly ThemeManager _themeManager;
    private bool _exitRequested;

    public PetWindow(
        PetPositionStore positionStore,
        PetViewModel viewModel,
        ThemeManager themeManager,
        Func<bool> toggleAutoStart,
        Action showHistory,
        Action showThemeSettings,
        Action showDiskDetails,
        Action showAbout,
        Action exitApplication,
        bool showPanelOnStartup = false,
        string? initialDriveId = null)
    {
        _positionStore = positionStore;
        _viewModel = viewModel;
        _themeManager = themeManager;
        _toggleAutoStart = toggleAutoStart;
        _showHistory = showHistory;
        _showThemeSettings = showThemeSettings;
        _showDiskDetails = showDiskDetails;
        _showAbout = showAbout;
        _exitApplication = exitApplication;
        _showPanelOnStartup = showPanelOnStartup;
        _initialDriveId = initialDriveId;
        DataContext = _viewModel;

        _closePanelTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(360)
        };
        _closePanelTimer.Tick += ClosePanelTimer_Tick;

        InitializeComponent();
        _themeManager.ThemeChanged += ThemeManager_ThemeChanged;
        ApplyTheme(_themeManager.CurrentTheme, animate: false);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exitRequested)
        {
            e.Cancel = true;
            HidePet();
            return;
        }

        InfoPopup.IsOpen = false;
        _closePanelTimer.Stop();
        _closePanelTimer.Tick -= ClosePanelTimer_Tick;
        _themeManager.ThemeChanged -= ThemeManager_ThemeChanged;
        base.OnClosing(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WindowMessageHook);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.RemoveHook(WindowMessageHook);
        }

        base.OnClosed(e);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyPosition(_positionStore.Load());

        if (!string.IsNullOrWhiteSpace(_initialDriveId))
        {
            _viewModel.SelectVolume(_initialDriveId);
        }

        if (_showPanelOnStartup)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(OpenInfoPanel));
        }
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (InfoPopup.IsOpen)
        {
            UpdatePopupPlacement();
        }
    }

    private void PetRoot_MouseEnter(object sender, MouseEventArgs e)
    {
        _closePanelTimer.Stop();
        AnimatePet(1.07, -2.5);
        OpenInfoPanel();
    }

    private void PetRoot_MouseLeave(object sender, MouseEventArgs e)
    {
        AnimatePet(1, 0);
        SchedulePanelClose();
    }

    private void PetRoot_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            InfoPopup.IsOpen = !InfoPopup.IsOpen;
            e.Handled = true;
            return;
        }

        _closePanelTimer.Stop();
        InfoPopup.IsOpen = false;

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            return;
        }

        var clamped = GetClampedPosition(new PetPosition(Left, Top));
        Left = clamped.Left;
        Top = clamped.Top;
        TrySavePosition(clamped);
    }

    private void InfoPanel_MouseEnter(object sender, MouseEventArgs e) =>
        _closePanelTimer.Stop();

    private void InfoPanel_MouseLeave(object sender, MouseEventArgs e) =>
        SchedulePanelClose();

    private void InfoPopup_Opened(object sender, EventArgs e)
    {
        _viewModel.RefreshSnapshot();
        UpdatePopupPlacement();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdatePopupPlacement));
    }

    private void ShowPanelMenuItem_Click(object sender, RoutedEventArgs e) =>
        OpenInfoPanel();

    private void ResetPositionMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var resetPosition = GetClampedPosition(null);
        Left = resetPosition.Left;
        Top = resetPosition.Top;
        TrySavePosition(resetPosition);
        OpenInfoPanel();
    }

    private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
        => _showAbout();

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
        => _exitApplication();

    private void HidePetMenuItem_Click(object sender, RoutedEventArgs e) => HidePet();

    private void AutoStartToggle_Click(object sender, RoutedEventArgs e) => _toggleAutoStart();

    private void ThemeButton_Click(object sender, RoutedEventArgs e) => _showThemeSettings();

    private void DiskDetailsButton_Click(object sender, RoutedEventArgs e)
    {
        _closePanelTimer.Stop();
        _showDiskDetails();
    }

    private void ThemeMenuItem_Click(object sender, RoutedEventArgs e) => _showThemeSettings();

    private void HistoryMenuItem_Click(object sender, RoutedEventArgs e) => _showHistory();

    private void ReadRankingButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ShowReadRanking();

    private void WriteRankingButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ShowWriteRanking();

    private void DriveSelector_PreviewMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(DriveSelector, source) is not ListBoxItem item ||
            item.DataContext is not VolumePreview volume)
        {
            return;
        }

        // 在 MouseDown 阶段立即提交盘符，避免后台容量刷新与 ListBox 默认选择竞争。
        _viewModel.SelectVolume(volume.Id);
        DriveSelector.SelectedValue = volume.Id;
        e.Handled = true;
    }

    private IntPtr WindowMessageHook(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (message == WmDeviceChange &&
            (wParam.ToInt64() == DbtDeviceArrival ||
             wParam.ToInt64() == DbtDeviceRemoveComplete))
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(_viewModel.RequestVolumeRefresh));
        }

        return IntPtr.Zero;
    }

    private void OpenInfoPanel()
    {
        _closePanelTimer.Stop();
        UpdatePopupPlacement();
        InfoPopup.IsOpen = true;
    }

    private void ThemeManager_ThemeChanged(object? sender, ThemeDefinition theme) =>
        ApplyTheme(theme, animate: true);

    private void ApplyTheme(ThemeDefinition theme, bool animate)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(theme.PetResourceUri, UriKind.Absolute);
        image.EndInit();
        image.Freeze();

        PetImage.Source = image;
        HeaderLogoImage.Source = image;
        ThemeSubtitleText.Text = theme.DisplayName + " · 十主题版";
        if (animate)
        {
            var fade = new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(240));
            PetImage.BeginAnimation(OpacityProperty, fade);
            HeaderLogoImage.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void AnimatePet(double scale, double angle)
    {
        var duration = TimeSpan.FromMilliseconds(150);
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        PetScaleTransform.BeginAnimation(
            ScaleTransform.ScaleXProperty,
            new DoubleAnimation(scale, duration) { EasingFunction = easing });
        PetScaleTransform.BeginAnimation(
            ScaleTransform.ScaleYProperty,
            new DoubleAnimation(scale, duration) { EasingFunction = easing });
        PetRotateTransform.BeginAnimation(
            RotateTransform.AngleProperty,
            new DoubleAnimation(angle, duration) { EasingFunction = easing });
    }

    public void ShowPet()
    {
        if (!IsVisible)
        {
            Show();
        }

        WindowState = WindowState.Normal;
        Activate();
    }

    public void HidePet()
    {
        InfoPopup.IsOpen = false;
        _closePanelTimer.Stop();
        Hide();
    }

    public void ShowInformationPanel()
    {
        ShowPet();
        OpenInfoPanel();
    }

    public void RequestClose()
    {
        _exitRequested = true;
        Close();
    }

    private void SchedulePanelClose()
    {
        _closePanelTimer.Stop();
        _closePanelTimer.Start();
    }

    private void ClosePanelTimer_Tick(object? sender, EventArgs e)
    {
        _closePanelTimer.Stop();

        if (!PetRoot.IsMouseOver && !InfoPanel.IsMouseOver)
        {
            InfoPopup.IsOpen = false;
        }
    }

    private void UpdatePopupPlacement()
    {
        var workArea = GetCurrentScreenWorkArea();
        var panelWidth = InfoPanel.ActualWidth > 0
            ? InfoPanel.ActualWidth + InfoPanel.Margin.Left + InfoPanel.Margin.Right
            : PanelWidth + 24;
        var panelHeight = InfoPanel.ActualHeight > 0
            ? InfoPanel.ActualHeight + InfoPanel.Margin.Top + InfoPanel.Margin.Bottom
            : PanelEstimatedHeight;
        var petWidth = ActualWidth > 0 ? ActualWidth : Width;
        var petHeight = ActualHeight > 0 ? ActualHeight : Height;
        var hasRoomOnLeft = Left - workArea.Left >= panelWidth + PanelGap;

        var desiredLeft = hasRoomOnLeft
            ? Left - panelWidth - PanelGap
            : Left + petWidth + PanelGap;
        var desiredTop = Top + (petHeight - panelHeight) / 2;
        var clampedLeft = Math.Clamp(
            desiredLeft,
            workArea.Left + 8,
            Math.Max(workArea.Left + 8, workArea.Right - panelWidth - 8));
        var clampedTop = Math.Clamp(
            desiredTop,
            workArea.Top + 8,
            Math.Max(workArea.Top + 8, workArea.Bottom - panelHeight - 8));

        // AbsolutePoint 不会叠加 PlacementMode.Left/Right 自带的底部对齐偏移，
        // 因而宠物靠近屏幕底部时，面板也能正确贴在宠物旁边。
        InfoPopup.Placement = PlacementMode.AbsolutePoint;
        InfoPopup.HorizontalOffset = clampedLeft;
        InfoPopup.VerticalOffset = clampedTop;

        // 轻微改变偏移量可以让已打开的 WPF Popup 立即重新定位。
        if (InfoPopup.IsOpen)
        {
            var offset = InfoPopup.HorizontalOffset;
            InfoPopup.HorizontalOffset = offset + 0.01;
            InfoPopup.HorizontalOffset = offset;
        }
    }

    private Rect GetCurrentScreenWorkArea()
    {
        var screen = FormsScreen.FromHandle(new WindowInteropHelper(this).Handle);
        var pixels = screen.WorkingArea;
        var transform = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice;
        if (transform is null)
        {
            return new Rect(
                SystemParameters.WorkArea.Left,
                SystemParameters.WorkArea.Top,
                SystemParameters.WorkArea.Width,
                SystemParameters.WorkArea.Height);
        }

        var topLeft = transform.Value.Transform(new System.Windows.Point(pixels.Left, pixels.Top));
        var bottomRight = transform.Value.Transform(new System.Windows.Point(pixels.Right, pixels.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    private void ApplyPosition(PetPosition? requestedPosition)
    {
        var position = GetClampedPosition(requestedPosition);
        Left = position.Left;
        Top = position.Top;
    }

    private PetPosition GetClampedPosition(PetPosition? requestedPosition) =>
        PetPositionCalculator.Clamp(
            requestedPosition,
            ActualWidth > 0 ? ActualWidth : Width,
            ActualHeight > 0 ? ActualHeight : Height,
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

    private void TrySavePosition(PetPosition position)
    {
        try
        {
            _positionStore.Save(position);
        }
        catch (IOException)
        {
            // 位置保存失败不应导致桌宠退出。
        }
        catch (UnauthorizedAccessException)
        {
            // 位置保存失败不应导致桌宠退出。
        }
    }
}
