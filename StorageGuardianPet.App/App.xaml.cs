// Storage Guardian Pet（硬盘守护精灵）original project.
// Original concept and product design: boji6681
// Copyright © 2026 boji6681. All rights reserved.
// Original repository: https://github.com/boji6681/StorageGuardianPet
// Project identity: SGP-2026-BOJI6681

using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using StorageGuardianPet.AboutUI;
using StorageGuardianPet.Core;
using StorageGuardianPet.Core.Services;
using StorageGuardianPet.DiskDetailsUI;
using StorageGuardianPet.HistoryUI;
using StorageGuardianPet.PetUI;
using StorageGuardianPet.Reporting;
using StorageGuardianPet.Services;
using StorageGuardianPet.SettingsUI;
using StorageGuardianPet.Themes;
using StorageGuardianPet.TrayManager;
using StorageGuardianPet.ViewModels;
using MessageBox = System.Windows.MessageBox;

namespace StorageGuardianPet;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private PetViewModel? _petViewModel;
    private PetWindow? _petWindow;
    private TrayIconManager? _trayIconManager;
    private AutoStartManager? _autoStartManager;
    private HistoryWindow? _historyWindow;
    private MailSettingsWindow? _mailSettingsWindow;
    private ThemeSettingsWindow? _themeSettingsWindow;
    private AboutWindow? _aboutWindow;
    private DiskDetailsWindow? _diskDetailsWindow;
    private ThemeManager? _themeManager;
    private MailSettingsStore? _mailSettingsStore;
    private WindowsCredentialStore? _credentialStore;
    private SmtpMailSender? _smtpMailSender;
    private DailyReportService? _dailyReportService;
    private PortableStorageLayout? _storageLayout;
    private readonly CancellationTokenSource _reportCancellation = new();
    private DispatcherTimer? _testExitTimer;
    private bool _exitRequested;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(argument => string.Equals(
                argument,
                IntegratedMonitorInstaller.InstallArgument,
                StringComparison.OrdinalIgnoreCase)))
        {
            Shutdown(IntegratedMonitorInstaller.InstallFromEmbeddedResource());
            return;
        }

        try
        {
            StartApplication(e.Args);
        }
        catch (Exception exception)
        {
            WriteCrashLog(exception);
            MessageBox.Show(
                "硬盘桌面助手启动失败，错误详情已保存到本地日志。\n\n" + exception.Message,
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void StartApplication(IReadOnlyList<string> arguments)
    {
        var allowSmokeTestInstance = string.Equals(
            Environment.GetEnvironmentVariable("STORAGE_GUARDIAN_TEST_ALLOW_MULTI_INSTANCE"),
            "1",
            StringComparison.Ordinal);
        _singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            name: allowSmokeTestInstance
                ? @"Local\StorageGuardianPet.DesktopApp.SmokeTest"
                : @"Local\StorageGuardianPet.DesktopApp",
            createdNew: out var createdNew);

        if (!createdNew)
        {
            MessageBox.Show(
                "硬盘桌面助手已经在运行，可以从任务栏通知区域找到它。",
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _storageLayout = PortableStorageLayout.FromApplicationDirectory(AppContext.BaseDirectory);
        _storageLayout.EnsureDirectories();
        var legacyUserDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StorageGuardianPet");
        var migration = PortableStorageMigrator.MigrateUserData(
            _storageLayout,
            legacyUserDirectory);
        WriteMigrationLog(_storageLayout.AppLogDirectory, "用户数据", migration);

        var positionStore = new PetPositionStore(_storageLayout.PetPositionPath);
        _mailSettingsStore = new MailSettingsStore(_storageLayout.MailSettingsPath);
        _credentialStore = new WindowsCredentialStore(_storageLayout.MailPasswordPath);
        _credentialStore.MigrateLegacyCredential();
        _themeManager = new ThemeManager(new ThemePreferenceStore(_storageLayout.ThemeSettingsPath));
        var requestedTheme = arguments
            .FirstOrDefault(argument => argument.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))?
            .Split('=', 2)
            .ElementAtOrDefault(1);
        if (!string.IsNullOrWhiteSpace(requestedTheme))
        {
            _themeManager.SelectTheme(requestedTheme);
        }
        _smtpMailSender = new SmtpMailSender();
        _dailyReportService = new DailyReportService(
            new MonitorPipeClient(),
            _mailSettingsStore,
            _credentialStore,
            new ReportSendStateStore(_storageLayout.MailSendStatePath),
            _smtpMailSender,
            new ExcelReportGenerator(),
            _storageLayout.ReportDirectory);

        _autoStartManager = new AutoStartManager();
        _petViewModel = new PetViewModel(
            new SystemPreviewService(),
            new MonitorPipeClient(),
            _autoStartManager.IsEnabled);

        var requestedDrive = arguments
            .FirstOrDefault(argument => argument.StartsWith("--select-drive=", StringComparison.OrdinalIgnoreCase))?
            .Split('=', 2)
            .ElementAtOrDefault(1);
        if (!string.IsNullOrWhiteSpace(requestedDrive))
        {
            _petViewModel.SelectVolume(requestedDrive);
        }

        var showPanelOnStartup = arguments.Any(
            argument => string.Equals(argument, "--open-panel", StringComparison.OrdinalIgnoreCase));
        _petWindow = new PetWindow(
            positionStore,
            _petViewModel,
            _themeManager,
            ToggleAutoStart,
            ShowHistory,
            ShowThemeSettings,
            ShowDiskDetails,
            ShowAbout,
            ExitApplication,
            showPanelOnStartup,
            requestedDrive);
        MainWindow = _petWindow;
        _petWindow.Show();

        _trayIconManager = new TrayIconManager(
            _petWindow,
            ToggleAutoStart,
            () => _autoStartManager.IsEnabled,
            ShowHistory,
            OpenDataDirectory,
            SendManualReport,
            ShowMailSettings,
            ShowThemeSettings,
            ShowAbout,
            ExitApplication);
        _petViewModel.WriteWarningActivated += OnWriteWarningActivated;
        if (_petViewModel.IsWriteWarning)
        {
            _trayIconManager.ShowWriteWarning(_petViewModel.WriteWarningText);
        }

        if (arguments.Any(argument => string.Equals(
                argument,
                "--open-history",
                StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowHistory));
        }

        if (arguments.Any(argument => string.Equals(
                argument,
                "--open-about",
                StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowAbout));
        }

        if (arguments.Any(argument => string.Equals(
                argument,
                "--open-disk-details",
                StringComparison.OrdinalIgnoreCase)))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ShowDiskDetails));
        }

        var skipMonitorIntegration = arguments.Any(argument => string.Equals(
            argument,
            "--skip-monitor-integration",
            StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(
                Environment.GetEnvironmentVariable("STORAGE_GUARDIAN_TEST_SKIP_INTEGRATION"),
                "1",
                StringComparison.Ordinal);
        if (skipMonitorIntegration)
        {
            _petViewModel.SetMonitorIntegrationStatus("界面自检模式：已跳过监控组件配置");
        }
        else
        {
            _petViewModel.SetMonitorIntegrationStatus("正在自动检查并配置监控组件…");
            Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(async () => await EnsureMonitorIntegrationAsync()));
        }

        var testExitArgument = arguments.FirstOrDefault(argument =>
            argument.StartsWith("--test-exit-after-seconds=", StringComparison.OrdinalIgnoreCase));
        var testExitText = testExitArgument?.Split('=', 2).ElementAtOrDefault(1)
            ?? Environment.GetEnvironmentVariable("STORAGE_GUARDIAN_TEST_EXIT_SECONDS");
        if (int.TryParse(testExitText, out var testExitSeconds) &&
            testExitSeconds > 0)
        {
            _testExitTimer = new DispatcherTimer(DispatcherPriority.Send)
            {
                Interval = TimeSpan.FromSeconds(testExitSeconds)
            };
            _testExitTimer.Tick += TestExitTimer_Tick;
            _testExitTimer.Start();
        }
    }

    private void TestExitTimer_Tick(object? sender, EventArgs e)
    {
        _testExitTimer?.Stop();
        if (_testExitTimer is not null)
        {
            _testExitTimer.Tick -= TestExitTimer_Tick;
            _testExitTimer = null;
        }

        ExitApplication();
    }

    private async Task EnsureMonitorIntegrationAsync()
    {
        if (_petViewModel is null)
        {
            return;
        }

        try
        {
            var result = await new IntegratedMonitorInstaller().EnsureInstalledAsync();
            _petViewModel.SetMonitorIntegrationStatus(result.Message);
            _petViewModel.RefreshSnapshot();
            if (result.Success)
            {
                await TrySendAutomaticReportAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // 应用退出时无需显示错误。
        }
        catch (Exception exception)
        {
            WriteCrashLog(exception);
            _petViewModel.SetMonitorIntegrationStatus("监控组件自动配置失败，请重新启动程序");
        }
    }

    private bool ToggleAutoStart()
    {
        if (_autoStartManager is null)
        {
            return false;
        }

        try
        {
            var enabled = _autoStartManager.Toggle();
            _petViewModel?.SetAutoStartEnabled(enabled);
            return enabled;
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                "无法修改开机启动设置：" + exception.Message,
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return _autoStartManager.IsEnabled;
        }
    }

    private void ShowHistory()
    {
        if (_historyWindow is { IsVisible: true })
        {
            _historyWindow.Activate();
            return;
        }

        _historyWindow = new HistoryWindow(
            new MonitorPipeClient(),
            _petViewModel?.Volumes.Select(item => item.Id).ToArray());
        _historyWindow.Closed += (_, _) => _historyWindow = null;
        _historyWindow.Show();
        _historyWindow.Activate();
    }

    private void OpenDataDirectory()
    {
        if (_storageLayout is null)
        {
            return;
        }

        try
        {
            _storageLayout.EnsureDirectories();
            Process.Start(new ProcessStartInfo(_storageLayout.RootDirectory)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                "无法打开程序数据目录：" + exception.Message,
                "硬盘桌面助手",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ShowMailSettings()
    {
        if (_mailSettingsWindow is { IsVisible: true })
        {
            _mailSettingsWindow.Activate();
            return;
        }

        if (_mailSettingsStore is null || _credentialStore is null || _smtpMailSender is null)
        {
            return;
        }

        _mailSettingsWindow = new MailSettingsWindow(
            _mailSettingsStore,
            _credentialStore,
            _smtpMailSender);
        _mailSettingsWindow.Closed += (_, _) => _mailSettingsWindow = null;
        _mailSettingsWindow.Show();
        _mailSettingsWindow.Activate();
    }

    private void ShowThemeSettings()
    {
        if (_themeSettingsWindow is { IsVisible: true })
        {
            _themeSettingsWindow.Activate();
            return;
        }

        if (_themeManager is null)
        {
            return;
        }

        _themeSettingsWindow = new ThemeSettingsWindow(_themeManager);
        _themeSettingsWindow.Closed += (_, _) => _themeSettingsWindow = null;
        _themeSettingsWindow.Show();
        _themeSettingsWindow.Activate();
    }

    private void ShowAbout()
    {
        if (_aboutWindow is { IsVisible: true })
        {
            _aboutWindow.Activate();
            return;
        }

        _aboutWindow = new AboutWindow();
        _aboutWindow.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow.Show();
        _aboutWindow.Activate();
    }

    private void ShowDiskDetails()
    {
        if (_diskDetailsWindow is { IsVisible: true })
        {
            _diskDetailsWindow.Activate();
            return;
        }

        if (_petViewModel is null)
        {
            return;
        }

        _diskDetailsWindow = new DiskDetailsWindow(_petViewModel);
        _diskDetailsWindow.Closed += (_, _) => _diskDetailsWindow = null;
        _diskDetailsWindow.Show();
        _diskDetailsWindow.Activate();
    }

    private void SendManualReport() => _ = SendManualReportAsync();

    private async Task SendManualReportAsync()
    {
        if (_dailyReportService is null)
        {
            return;
        }

        _trayIconManager?.SetReportBusy(true);
        try
        {
            var result = await _dailyReportService.SendManualAsync(_reportCancellation.Token);
            if (result.Code == "settings_missing")
            {
                ShowMailSettings();
            }
            _trayIconManager?.ShowReportStatus(result.Message, result.Success);
        }
        catch (OperationCanceledException) when (_reportCancellation.IsCancellationRequested)
        {
            // 程序退出时停止发送。
        }
        finally
        {
            _trayIconManager?.SetReportBusy(false);
        }
    }

    private async Task TrySendAutomaticReportAsync()
    {
        if (_dailyReportService is null)
        {
            return;
        }

        try
        {
            var result = await _dailyReportService.SendAutomaticIfNeededAsync(_reportCancellation.Token);
            if (result.Success)
            {
                _trayIconManager?.ShowReportStatus(result.Message, true);
            }
            else if (!result.Skipped)
            {
                _trayIconManager?.ShowReportStatus(result.Message, false);
            }
        }
        catch (OperationCanceledException) when (_reportCancellation.IsCancellationRequested)
        {
            // 程序退出时停止自动日报。
        }
    }

    private void ExitApplication()
    {
        if (_exitRequested)
        {
            return;
        }

        _exitRequested = true;
        _reportCancellation.Cancel();
        _testExitTimer?.Stop();
        _trayIconManager?.Dispose();
        _trayIconManager = null;
        _historyWindow?.Close();
        _historyWindow = null;
        _mailSettingsWindow?.Close();
        _mailSettingsWindow = null;
        _themeSettingsWindow?.Close();
        _themeSettingsWindow = null;
        _aboutWindow?.Close();
        _aboutWindow = null;
        _diskDetailsWindow?.Close();
        _diskDetailsWindow = null;
        _petWindow?.RequestClose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _reportCancellation.Cancel();
        _trayIconManager?.Dispose();
        if (_petViewModel is not null)
        {
            _petViewModel.WriteWarningActivated -= OnWriteWarningActivated;
        }
        _petViewModel?.Dispose();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // 当前实例未持有互斥锁时无需处理。
            }

            _singleInstanceMutex.Dispose();
        }

        _reportCancellation.Dispose();

        base.OnExit(e);
    }

    private void OnWriteWarningActivated(string message) =>
        _trayIconManager?.ShowWriteWarning(message);

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteCrashLog(e.Exception);
        if (IsRecoverableReadOnlyBindingException(e.Exception))
        {
            // 只读展示字段的错误绑定不应导致整个桌宠进程退出。
            // 错误仍会写入日志，便于定位具体 XAML；本版本同时移除了已知问题绑定。
            e.Handled = true;
        }
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            WriteCrashLog(exception);
        }
    }

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            var logDirectory = PortableStorageLayout
                .FromApplicationDirectory(AppContext.BaseDirectory)
                .AppLogDirectory;
            Directory.CreateDirectory(logDirectory);
            var logPath = Path.Combine(logDirectory, "startup-error.log");
            File.AppendAllText(
                logPath,
                $"[{BeijingTime.Now:O}] Version {ProjectIdentity.Version}{Environment.NewLine}" +
                exception + Environment.NewLine + Environment.NewLine);
        }
        catch
        {
            // 日志写入失败时不能再次触发未处理异常。
        }
    }

    private static bool IsRecoverableReadOnlyBindingException(Exception exception) =>
        exception is InvalidOperationException &&
        exception.Message.Contains("TwoWay", StringComparison.Ordinal) &&
        exception.Message.Contains("OneWayToSource", StringComparison.Ordinal) &&
        exception.StackTrace?.Contains("MS.Internal.Data", StringComparison.Ordinal) == true;

    private static void WriteMigrationLog(
        string logDirectory,
        string category,
        PortableMigrationResult result)
    {
        if (result.MigratedFileCount == 0 && result.Warnings.Count == 0)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(logDirectory);
            File.AppendAllText(
                Path.Combine(logDirectory, "migration.log"),
                $"[{BeijingTime.Now:O}] {category}迁移：{result.MigratedFileCount} 个文件。" +
                Environment.NewLine +
                string.Join(Environment.NewLine, result.Warnings) +
                Environment.NewLine);
        }
        catch
        {
            // 迁移日志失败不影响程序启动。
        }
    }
}
