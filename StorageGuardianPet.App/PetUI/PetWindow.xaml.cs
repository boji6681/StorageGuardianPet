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
using System.Windows.Media.Effects;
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
    private const double PanelEstimatedHeight = 770;
    private const double PanelGap = 10;
    private readonly PetPositionStore _positionStore;
    private readonly PetViewModel _viewModel;
    private readonly DispatcherTimer _closePanelTimer;
    private readonly DispatcherTimer _interactionTimer;
    private readonly DispatcherTimer _hoverRegionTimer;
    private readonly bool _showPanelOnStartup;
    private readonly string? _initialDriveId;
    private readonly Func<bool> _toggleAutoStart;
    private readonly Action _showHistory;
    private readonly Action _showThemeSettings;
    private readonly Action _showDiskDetails;
    private readonly Action _showAbout;
    private readonly Action _exitApplication;
    private readonly ThemeManager _themeManager;
    private readonly Dictionary<string, BitmapImage> _petFrameCache =
        new(StringComparer.OrdinalIgnoreCase);
    private Effect? _petHaloEffect;
    private PetActionState _currentPetState = PetActionState.Idle;
    private PetActionState _diskActivityState = PetActionState.Idle;
    private PetInteractionRegion _pendingHoverRegion;
    private PetInteractionRegion _pressedRegion;
    private bool _interactionActive;
    private bool _pointerDown;
    private bool _isDragging;
    private bool _dragFramePending;
    private System.Windows.Point _pointerDownScreen;
    private System.Windows.Point _dragStartWindow;
    private System.Windows.Point _pendingWindowPosition;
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

        _interactionTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(1450)
        };
        _interactionTimer.Tick += InteractionTimer_Tick;
        _hoverRegionTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(180)
        };
        _hoverRegionTimer.Tick += HoverRegionTimer_Tick;

        InitializeComponent();
        _petHaloEffect = PetHalo.Effect;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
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
        _interactionTimer.Stop();
        _interactionTimer.Tick -= InteractionTimer_Tick;
        _hoverRegionTimer.Stop();
        _hoverRegionTimer.Tick -= HoverRegionTimer_Tick;
        CompositionTarget.Rendering -= CompositionTarget_Rendering;
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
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
        UpdateDiskActivityState();
        ApplyPetState(GetEffectivePetState(), animateImage: false, force: true);

        if (!string.IsNullOrWhiteSpace(_initialDriveId))
        {
            _viewModel.SelectVolume(_initialDriveId);
        }

        if (_showPanelOnStartup)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(OpenInfoPanel));
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PetViewModel.PetActivityText) or
            nameof(PetViewModel.IsWriteWarning))
        {
            UpdateDiskActivityState();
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
        QueueInteractionRegion(ResolveInteractionRegion(e));
        Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            new Action(QueueCurrentPointerInteraction));
        OpenInfoPanel();
    }

    private void PetRoot_MouseLeave(object sender, MouseEventArgs e)
    {
        _pendingHoverRegion = PetInteractionRegion.None;
        _hoverRegionTimer.Stop();
        if (!_isDragging)
        {
            AnimatePet(1, 0);
        }

        SchedulePanelClose();
    }

    private void PetRoot_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Popup 位于 PetRoot 的逻辑树中，面板内按钮的预览鼠标事件也会经过这里。
        // 只允许桌宠本体开始拖动，不能截获盘符、排行和设备详情等面板控件。
        if (InfoPopup.IsOpen && InfoPanel.IsMouseOver)
        {
            return;
        }

        if (e.ClickCount >= 2)
        {
            InfoPopup.IsOpen = !InfoPopup.IsOpen;
            e.Handled = true;
            return;
        }

        _pointerDown = true;
        _isDragging = false;
        _dragFramePending = false;
        _pointerDownScreen = PointToScreen(e.GetPosition(this));
        _dragStartWindow = new System.Windows.Point(Left, Top);
        _pressedRegion = ResolveInteractionRegion(e);
        _hoverRegionTimer.Stop();
        Mouse.Capture(PetRoot, CaptureMode.Element);
        e.Handled = true;
    }

    private void PetRoot_MouseMove(object sender, MouseEventArgs e)
    {
        if (_pointerDown && e.LeftButton == MouseButtonState.Pressed)
        {
            var currentScreen = PointToScreen(e.GetPosition(this));
            var pixelDelta = currentScreen - _pointerDownScreen;
            var dipDelta = DevicePixelsToDips(pixelDelta);
            if (!_isDragging && dipDelta.Length >= 5)
            {
                BeginSmoothDrag();
            }

            if (_isDragging)
            {
                _pendingWindowPosition = new System.Windows.Point(
                    _dragStartWindow.X + dipDelta.X,
                    _dragStartWindow.Y + dipDelta.Y);
                _dragFramePending = true;
                e.Handled = true;
                return;
            }
        }

        if (!_pointerDown && !_isDragging)
        {
            QueueInteractionRegion(ResolveInteractionRegion(e));
        }
    }

    private void PetRoot_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_pointerDown)
        {
            return;
        }

        var wasDragging = _isDragging;
        var clickedRegion = _pressedRegion;
        EndPointerOperation(savePosition: wasDragging);
        if (!wasDragging && clickedRegion != PetInteractionRegion.None)
        {
            ActivateInteraction(clickedRegion);
        }

        e.Handled = true;
    }

    private void PetRoot_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_pointerDown || _isDragging)
        {
            EndPointerOperation(savePosition: _isDragging, releaseCapture: false);
        }
    }

    private PetInteractionRegion ResolveInteractionRegion(MouseEventArgs e)
    {
        return ResolveInteractionRegion(e.GetPosition(PetVisual));
    }

    private void QueueCurrentPointerInteraction()
    {
        if (PetRoot.IsMouseOver && !_pointerDown && !_isDragging)
        {
            QueueInteractionRegion(ResolveInteractionRegion(Mouse.GetPosition(PetVisual)));
        }
    }

    private PetInteractionRegion ResolveInteractionRegion(System.Windows.Point point)
    {
        return PetInteractionRegionResolver.Resolve(
            point.X,
            point.Y,
            PetVisual.ActualWidth > 0 ? PetVisual.ActualWidth : PetVisual.Width,
            PetVisual.ActualHeight > 0 ? PetVisual.ActualHeight : PetVisual.Height);
    }

    private void QueueInteractionRegion(PetInteractionRegion region)
    {
        if (_pendingHoverRegion == region)
        {
            return;
        }

        _pendingHoverRegion = region;
        _hoverRegionTimer.Stop();
        if (region != PetInteractionRegion.None)
        {
            _hoverRegionTimer.Start();
        }
    }

    private void HoverRegionTimer_Tick(object? sender, EventArgs e)
    {
        _hoverRegionTimer.Stop();
        if (!_pointerDown && !_isDragging && _pendingHoverRegion != PetInteractionRegion.None)
        {
            ActivateInteraction(_pendingHoverRegion);
        }
    }

    private void ActivateInteraction(PetInteractionRegion region)
    {
        var state = region switch
        {
            PetInteractionRegion.Ears => PetActionState.Shy,
            PetInteractionRegion.Tail => PetActionState.Angry,
            PetInteractionRegion.Body or PetInteractionRegion.Paws => PetActionState.Content,
            _ => PetActionState.Idle
        };
        if (region == PetInteractionRegion.None)
        {
            return;
        }

        _interactionActive = true;
        _interactionTimer.Stop();
        _interactionTimer.Start();
        ApplyPetState(state, animateImage: true);
    }

    private void InteractionTimer_Tick(object? sender, EventArgs e)
    {
        _interactionTimer.Stop();
        _interactionActive = false;
        ApplyPetState(GetEffectivePetState(), animateImage: true);
    }

    private void BeginSmoothDrag()
    {
        _isDragging = true;
        _interactionActive = false;
        _interactionTimer.Stop();
        _closePanelTimer.Stop();
        InfoPopup.IsOpen = false;
        PetHalo.Effect = null;
        RenderOptions.SetBitmapScalingMode(PetImage, BitmapScalingMode.LowQuality);
        ApplyPetState(PetActionState.Dragging, animateImage: false);
        CompositionTarget.Rendering -= CompositionTarget_Rendering;
        CompositionTarget.Rendering += CompositionTarget_Rendering;
    }

    private void CompositionTarget_Rendering(object? sender, EventArgs e)
    {
        if (!_isDragging || !_dragFramePending)
        {
            return;
        }

        _dragFramePending = false;
        Left = _pendingWindowPosition.X;
        Top = _pendingWindowPosition.Y;
    }

    private void EndPointerOperation(bool savePosition, bool releaseCapture = true)
    {
        if (_isDragging && _dragFramePending)
        {
            CompositionTarget_Rendering(this, EventArgs.Empty);
        }

        CompositionTarget.Rendering -= CompositionTarget_Rendering;
        _dragFramePending = false;
        _pointerDown = false;
        _isDragging = false;
        _pressedRegion = PetInteractionRegion.None;
        PetHalo.Effect = _petHaloEffect;
        RenderOptions.SetBitmapScalingMode(PetImage, BitmapScalingMode.HighQuality);
        AnimatePet(PetRoot.IsMouseOver ? 1.07 : 1, PetRoot.IsMouseOver ? -2.5 : 0);

        if (releaseCapture && Mouse.Captured == PetRoot)
        {
            Mouse.Capture(null);
        }

        if (savePosition)
        {
            var clamped = GetClampedPosition(new PetPosition(Left, Top));
            Left = clamped.Left;
            Top = clamped.Top;
            TrySavePosition(clamped);
        }

        ApplyPetState(GetEffectivePetState(), animateImage: false);
    }

    private Vector DevicePixelsToDips(Vector pixelVector)
    {
        var transform = PresentationSource.FromVisual(this)?
            .CompositionTarget?
            .TransformFromDevice;
        return transform?.Transform(pixelVector) ?? pixelVector;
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
        HeaderLogoImage.Source = LoadBitmap(theme.PetResourceUri);
        ThemeSubtitleText.Text = theme.DisplayName + " · 十主题版";
        ApplyPetState(_currentPetState, animateImage: animate, force: true);
        if (animate)
        {
            var fade = new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(240));
            HeaderLogoImage.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void UpdateDiskActivityState()
    {
        _diskActivityState = _viewModel.IsWriteWarning
            ? PetActionState.Warning
            : _viewModel.PetActivityText switch
            {
                "读取中" => PetActionState.Reading,
                "写入中" => PetActionState.Writing,
                _ => PetActionState.Idle
            };

        if (!_interactionActive && !_isDragging)
        {
            ApplyPetState(_diskActivityState, animateImage: true);
        }
    }

    private PetActionState GetEffectivePetState() =>
        _isDragging
            ? PetActionState.Dragging
            : _interactionActive
                ? _currentPetState
                : _diskActivityState;

    private void ApplyPetState(
        PetActionState state,
        bool animateImage,
        bool force = false)
    {
        if (!force && _currentPetState == state)
        {
            return;
        }

        _currentPetState = state;
        PetImage.Source = LoadPetActionFrame(_themeManager.CurrentTheme, state);
        ApplyPetStateBadge(state);
        StartPetStateAnimation(state);
        if (animateImage)
        {
            PetImage.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
        }
    }

    private BitmapImage LoadPetActionFrame(ThemeDefinition theme, PetActionState state)
    {
        var actionName = state switch
        {
            PetActionState.Reading => "reading",
            PetActionState.Writing => "writing",
            PetActionState.Shy => "shy",
            PetActionState.Content => "content",
            PetActionState.Angry or PetActionState.Warning => "angry",
            _ => "idle"
        };
        var key = theme.Id + "/" + actionName;
        if (_petFrameCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        BitmapImage image;
        try
        {
            image = LoadBitmap(theme.GetPetActionResourceUri(actionName));
        }
        catch (IOException)
        {
            image = LoadBitmap(theme.PetResourceUri);
        }
        catch (InvalidOperationException)
        {
            image = LoadBitmap(theme.PetResourceUri);
        }

        _petFrameCache[key] = image;
        return image;
    }

    private static BitmapImage LoadBitmap(string resourceUri)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(resourceUri, UriKind.Absolute);
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void ApplyPetStateBadge(PetActionState state)
    {
        PetStateText.Text = state switch
        {
            PetActionState.Reading => "读取中",
            PetActionState.Writing => "写入中",
            PetActionState.Shy => "害羞",
            PetActionState.Content => "舒服",
            PetActionState.Angry => "生气",
            PetActionState.Warning => "写入预警",
            PetActionState.Dragging => "拖动中",
            _ => "空闲"
        };
        var brushKey = state switch
        {
            PetActionState.Reading => "ThemeReadBrush",
            PetActionState.Writing => "ThemeWriteBrush",
            PetActionState.Shy => "ThemePrimaryBrush",
            PetActionState.Content => "ThemeHealthBrush",
            PetActionState.Angry or PetActionState.Warning => "ThemeWarningBrush",
            PetActionState.Dragging => "ThemePrimaryBrush",
            _ => "ThemeMutedTextBrush"
        };
        PetStateBadge.Background = (System.Windows.Media.Brush)FindResource(brushKey);

        ActivityDot.BeginAnimation(UIElement.OpacityProperty, null);
        ActivityDot.Opacity = state == PetActionState.Idle ? 0.72 : 1;
        if (state is PetActionState.Reading or PetActionState.Writing or PetActionState.Warning)
        {
            ActivityDot.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(520))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                });
        }
    }

    private void StartPetStateAnimation(PetActionState state)
    {
        StopPetStateAnimations();
        switch (state)
        {
            case PetActionState.Idle:
                AnimateRepeated(
                    PetStateScaleTransform,
                    ScaleTransform.ScaleYProperty,
                    0.99,
                    1.025,
                    1500);
                AnimateRepeated(
                    PetStateTranslateTransform,
                    TranslateTransform.YProperty,
                    0,
                    -2,
                    1500);
                break;
            case PetActionState.Reading:
                AnimateRepeated(
                    PetStateRotateTransform,
                    RotateTransform.AngleProperty,
                    -1.1,
                    1.1,
                    720);
                break;
            case PetActionState.Writing:
                AnimateRepeated(
                    PetStateTranslateTransform,
                    TranslateTransform.XProperty,
                    -1,
                    1,
                    210);
                break;
            case PetActionState.Shy:
                AnimateRepeated(
                    PetStateRotateTransform,
                    RotateTransform.AngleProperty,
                    0,
                    -2.2,
                    620);
                break;
            case PetActionState.Content:
                AnimateRepeated(
                    PetStateTranslateTransform,
                    TranslateTransform.YProperty,
                    0,
                    -2.8,
                    1050);
                break;
            case PetActionState.Angry:
            case PetActionState.Warning:
                AnimateRepeated(
                    PetStateRotateTransform,
                    RotateTransform.AngleProperty,
                    -2.4,
                    2.4,
                    125);
                break;
        }
    }

    private static void AnimateRepeated(
        Animatable target,
        DependencyProperty property,
        double from,
        double to,
        int milliseconds)
    {
        target.BeginAnimation(
            property,
            new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
    }

    private void StopPetStateAnimations()
    {
        PetStateScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        PetStateScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        PetStateRotateTransform.BeginAnimation(RotateTransform.AngleProperty, null);
        PetStateTranslateTransform.BeginAnimation(TranslateTransform.XProperty, null);
        PetStateTranslateTransform.BeginAnimation(TranslateTransform.YProperty, null);
        PetStateScaleTransform.ScaleX = 1;
        PetStateScaleTransform.ScaleY = 1;
        PetStateRotateTransform.Angle = 0;
        PetStateTranslateTransform.X = 0;
        PetStateTranslateTransform.Y = 0;
    }

    private void AnimatePet(double scale, double angle)
    {
        var duration = TimeSpan.FromMilliseconds(150);
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        PetHoverScaleTransform.BeginAnimation(
            ScaleTransform.ScaleXProperty,
            new DoubleAnimation(scale, duration) { EasingFunction = easing });
        PetHoverScaleTransform.BeginAnimation(
            ScaleTransform.ScaleYProperty,
            new DoubleAnimation(scale, duration) { EasingFunction = easing });
        PetHoverRotateTransform.BeginAnimation(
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
        // 先把窗口放到保存坐标附近，FromHandle 才能选择正确的显示器工作区。
        if (requestedPosition is { } requested &&
            double.IsFinite(requested.Left) &&
            double.IsFinite(requested.Top))
        {
            Left = requested.Left;
            Top = requested.Top;
            UpdateLayout();
        }

        var position = GetClampedPosition(requestedPosition);
        Left = position.Left;
        Top = position.Top;
    }

    private PetPosition GetClampedPosition(PetPosition? requestedPosition)
    {
        var workArea = GetCurrentScreenWorkArea();
        return PetPositionCalculator.Clamp(
            requestedPosition,
            ActualWidth > 0 ? ActualWidth : Width,
            ActualHeight > 0 ? ActualHeight : Height,
            workArea.Left,
            workArea.Top,
            workArea.Width,
            workArea.Height);
    }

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
