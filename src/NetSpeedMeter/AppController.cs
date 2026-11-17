using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;
using NetSpeedMeter.Services;
using NetSpeedMeter.ViewModels;
using NetSpeedMeter.Views;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace NetSpeedMeter;

/// <summary>Owns every service and window, and keeps them in step with the one live settings object.</summary>
public sealed class AppController : IDisposable
{
    private static readonly Uri AppIconUri = new("pack://application:,,,/Assets/app.ico", UriKind.Absolute);

    private readonly Dispatcher _dispatcher;
    private readonly SettingsService _settingsService = new();
    private readonly StartupService _startupService = new();
    private readonly NetworkSpeedService _networkSpeedService = new();
    private readonly HardwareMonitorService _hardwareMonitorService = new();
    private readonly OverlayViewModel _overlayViewModel = new();
    private readonly SystemSamplerService _samplerService;

    private AppSettings _settings = new();
    private SystemSnapshot _lastSnapshot = SystemSnapshot.Unavailable;
    private OverlayWindow? _overlayWindow;
    private SettingsWindow? _settingsWindow;
    private SettingsViewModel? _settingsViewModel;
    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private Rect? _mainWindowBounds;
    private TrayIconService? _trayIconService;
    private Drawing.Icon? _trayIcon;
    private bool _isExiting;
    private bool _isDisposed;

    public AppController(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _samplerService = new SystemSamplerService(
            _networkSpeedService,
            _hardwareMonitorService,
            new DispatcherSynchronizationContext(dispatcher));
    }

    public void Start()
    {
        _settings = _settingsService.Load();
        _networkSpeedService.SelectAdapter(_settings.NetworkAdapterName);
        _hardwareMonitorService.SelectGpu(_settings.GpuName);
        _hardwareMonitorService.SetGpuMonitoringEnabled(_settings.ShowGpu);
        _overlayViewModel.ApplySettings(_settings);
        ThemeService.Changed += OnThemeChanged;
        ApplyTheme();

        _overlayWindow = new OverlayWindow { DataContext = _overlayViewModel };
        _overlayWindow.RestorePosition(_settings.WindowLeft, _settings.WindowTop);
        _overlayWindow.SetDocking(_settings.DockOnTaskbar, _settings.TaskbarOffset);
        _overlayWindow.IsPositionLocked = _settings.IsPositionLocked;
        _overlayWindow.SetClickThrough(_settings.IsClickThrough);
        _overlayWindow.PositionChanged += OnOverlayPositionChanged;
        _overlayWindow.MainWindowRequested += (_, _) => ShowMainWindow();
        _overlayWindow.MenuRequested += (_, _) => _trayIconService?.ShowMenuAtCursor();
        _overlayWindow.IsVisibleChanged += (_, _) => OnOverlayVisibilityChanged();
        _overlayWindow.Closing += OnOverlayClosing;
        _overlayWindow.Show();

        _trayIcon = LoadTrayIcon();
        _trayIconService = new TrayIconService(GetTrayMenuState, ElevationHelper.IsElevated, _trayIcon);
        _trayIconService.OpenRequested += (_, _) => ShowMainWindow();
        _trayIconService.ToggleOverlayRequested += (_, _) => ToggleOverlay();
        _trayIconService.LockPositionToggled += (_, _) => ChangeSetting(s => s.IsPositionLocked = !s.IsPositionLocked);
        _trayIconService.ClickThroughToggled += (_, _) => ChangeSetting(s => s.IsClickThrough = !s.IsClickThrough);
        _trayIconService.StartWithWindowsToggled += (_, _) => SetStartWithWindows(!_startupService.IsEnabled());
        _trayIconService.RestartAsAdministratorRequested += (_, _) => RestartAsAdministrator();
        _trayIconService.SettingsRequested += (_, _) => ShowSettings();
        _trayIconService.ExitRequested += (_, _) => ExitApplication();

        _samplerService.SnapshotProduced += OnSnapshotProduced;
        _samplerService.Start(_settings.RefreshIntervalMilliseconds);

        _trayIconService.ApplyTheme(ThemeService.IsDark);

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>Opens the main window, or restores and activates it when it is already open.</summary>
    public void ShowMainWindow()
    {
        if (_isDisposed || _isExiting)
        {
            return;
        }

        _mainWindow ??= CreateMainWindow();
        _mainWindow.ShowAndActivate();
    }

    /// <summary>The user started the app again while it runs: show both the bar and the main window.</summary>
    public void RespondToSecondLaunch()
    {
        if (_isDisposed || _isExiting)
        {
            return;
        }

        _overlayWindow?.ShowAndBringToFront();
        ShowMainWindow();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _isExiting = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        ThemeService.Changed -= OnThemeChanged;

        _samplerService.SnapshotProduced -= OnSnapshotProduced;
        _samplerService.Dispose();
        _settingsService.SaveNow(_settings);
        _settingsService.Dispose();
        _hardwareMonitorService.Dispose();
        _networkSpeedService.Dispose();

        _trayIconService?.Dispose();
        _trayIcon?.Dispose();
        _mainWindow?.CloseForShutdown();
        _settingsWindow?.Close();
        _overlayWindow?.Close();
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        var resource = Application.GetResourceStream(AppIconUri)
            ?? throw new InvalidOperationException("The application icon resource is missing.");
        using var stream = resource.Stream;
        return new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    private TrayMenuState GetTrayMenuState() => new(
        IsOverlayVisible: _overlayWindow?.IsShownByUser == true,
        IsPositionLocked: _settings.IsPositionLocked,
        IsClickThrough: _settings.IsClickThrough,
        IsStartWithWindowsEnabled: _startupService.IsEnabled());

    private void OnSnapshotProduced(object? sender, SystemSnapshot snapshot)
    {
        if (_isDisposed)
        {
            return;
        }

        _lastSnapshot = snapshot;
        _overlayViewModel.ApplySnapshot(snapshot);
        _mainViewModel?.ApplySnapshot(snapshot);
        _overlayWindow?.KeepAboveTaskbar();
        _trayIconService?.UpdateTooltip(UnitFormatter.FormatTooltip(snapshot, _settings.NetworkUnit));
    }

    private void ChangeSetting(Action<AppSettings> change)
    {
        change(_settings);
        ApplySettings();
        RefreshOptionViews();
    }

    /// <summary>A window edited a setting: apply it, then show the new value in the other open window.</summary>
    private void OnSettingsEdited(SettingsViewModel? source)
    {
        ApplySettings();
        RefreshOptionViews(except: source);
    }

    /// <summary>Re-reads the settings into every open window, except the one that made the change.</summary>
    private void RefreshOptionViews(SettingsViewModel? except = null)
    {
        if (_settingsViewModel is not null && !ReferenceEquals(_settingsViewModel, except))
        {
            _settingsViewModel.RefreshSettingValues();
        }

        if (_mainViewModel is not null && !ReferenceEquals(_mainViewModel.Options, except))
        {
            _mainViewModel.Options.RefreshSettingValues();
        }
    }

    /// <summary>Pushes the live settings to every consumer and schedules a debounced save.</summary>
    private void ApplySettings()
    {
        _overlayViewModel.ApplySettings(_settings);
        if (_overlayWindow is not null)
        {
            _overlayWindow.IsPositionLocked = _settings.IsPositionLocked;
            _overlayWindow.SetClickThrough(_settings.IsClickThrough);
            _overlayWindow.SetDocking(_settings.DockOnTaskbar, _settings.TaskbarOffset);
        }

        _mainViewModel?.RefreshReadings();
        ApplyTheme();
        _samplerService.ChangeInterval(_settings.RefreshIntervalMilliseconds);
        _networkSpeedService.SelectAdapter(_settings.NetworkAdapterName);
        _hardwareMonitorService.SelectGpu(_settings.GpuName);
        _hardwareMonitorService.SetGpuMonitoringEnabled(_settings.ShowGpu);
        _settingsService.RequestSave(_settings);
    }

    private void ResetSettingsToDefaults()
    {
        var defaults = new AppSettings
        {
            WindowLeft = _settings.WindowLeft,
            WindowTop = _settings.WindowTop,
        };
        _settings.CopyFrom(defaults);
        ApplySettings();
        RefreshOptionViews();
    }

    private void OnOverlayPositionChanged(object? sender, EventArgs eventArgs)
    {
        if (_overlayWindow is null)
        {
            return;
        }

        if (_overlayWindow.IsDockedToTaskbar)
        {
            _settings.TaskbarOffset = _overlayWindow.TaskbarOffset;
        }
        else
        {
            _settings.WindowLeft = _overlayWindow.Left;
            _settings.WindowTop = _overlayWindow.Top;
        }

        _settingsService.RequestSave(_settings);
    }

    /// <summary>A close request from outside (such as taskkill) becomes a full, clean exit instead of a windowless app.</summary>
    private void OnOverlayClosing(object? sender, System.ComponentModel.CancelEventArgs eventArgs)
    {
        if (_isDisposed || _isExiting)
        {
            return;
        }

        eventArgs.Cancel = true;
        _dispatcher.BeginInvoke(ExitApplication);
    }

    /// <summary>
    /// The installer finds the running copy by window title and posts WM_CLOSE to it, which can hit the
    /// main window instead of the bar; like taskkill, that must quit the app, not just close the window.
    /// </summary>
    private void OnMainWindowCloseRequestedFromOutside(object? sender, EventArgs eventArgs)
    {
        if (_isDisposed || _isExiting)
        {
            return;
        }

        _dispatcher.BeginInvoke(ExitApplication);
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        Application.Current.Shutdown();
    }

    private void ToggleOverlay()
    {
        if (_overlayWindow is not null)
        {
            SetOverlayVisible(!_overlayWindow.IsShownByUser);
        }
    }

    private void SetOverlayVisible(bool isVisible)
    {
        if (_overlayWindow is null)
        {
            return;
        }

        if (isVisible)
        {
            _overlayWindow.ShowAndBringToFront();
        }
        else
        {
            _overlayWindow.HideByUser();
        }

        // Hiding a bar that is already hidden for a fullscreen app raises no IsVisibleChanged, so update the main window here.
        OnOverlayVisibilityChanged();
    }

    private void OnOverlayVisibilityChanged() =>
        _mainViewModel?.UpdateBarVisibility(_overlayWindow?.IsShownByUser == true);

    private MainWindow CreateMainWindow()
    {
        _mainViewModel = new MainViewModel(
            _settings,
            CreateSettingsViewModel(),
            _lastSnapshot,
            isBarVisible: _overlayWindow?.IsShownByUser == true,
            setBarVisible: SetOverlayVisible,
            openSettings: ShowSettings,
            exitApplication: ExitApplication);

        var window = new MainWindow { DataContext = _mainViewModel };
        window.PlaceOnScreen(_mainWindowBounds);
        window.CloseRequestedFromOutside += OnMainWindowCloseRequestedFromOutside;
        window.Closed += (_, _) =>
        {
            // Dropping the view model stops the per-sample UI updates while only the bar is showing.
            _mainWindowBounds = window.LastBounds;
            _mainWindow = null;
            _mainViewModel = null;
        };
        return window;
    }

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        _settingsViewModel = CreateSettingsViewModel();
        _settingsWindow = new SettingsWindow { DataContext = _settingsViewModel };
        if (_overlayWindow is not null)
        {
            _settingsWindow.CenterOnScreenOf(_overlayWindow, _overlayWindow.WindowHandle);
        }

        _settingsWindow.Closed += (_, _) =>
        {
            _settingsWindow = null;
            _settingsViewModel = null;
        };
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>Each window gets its own view model over the same live settings; edits from one refresh the other.</summary>
    private SettingsViewModel CreateSettingsViewModel()
    {
        SettingsViewModel? viewModel = null;
        viewModel = new SettingsViewModel(
            _settings,
            NetworkSpeedService.GetSelectableAdapterNames(),
            _hardwareMonitorService.GpuNames,
            ElevationHelper.IsElevated,
            HardwareMonitorService.IsPawnIoDriverInstalled(),
            onSettingsChanged: () => OnSettingsEdited(viewModel),
            readStartWithWindows: _startupService.IsEnabled,
            writeStartWithWindows: SetStartWithWindows,
            restartAsAdministrator: RestartAsAdministrator,
            resetToDefaults: ResetSettingsToDefaults);
        return viewModel;
    }

    /// <summary>Elevated runs use a logon task so temperatures keep working after sign-in.</summary>
    private void SetStartWithWindows(bool isEnabled)
    {
        try
        {
            if (isEnabled)
            {
                _startupService.Enable(runElevated: ElevationHelper.IsElevated);
            }
            else
            {
                _startupService.Disable();
            }
        }
        catch (StartupConfigurationException exception)
        {
            ErrorLogger.Log(exception, "Start with Windows could not be changed.");
            MessageBox.Show(
                exception.Message,
                $"{AppPaths.ApplicationName}: Start with Windows",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _settingsViewModel?.RefreshAll();
        _mainViewModel?.Options.RefreshAll();
    }

    private void RestartAsAdministrator()
    {
        _settingsService.SaveNow(_settings);
        var arguments = $"{App.RestartedArgument} {StartupService.MinimizedArgument}";
        if (ElevationHelper.TryStartElevatedInstance(arguments))
        {
            ExitApplication();
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs eventArgs)
    {
        if (eventArgs.Mode == PowerModes.Resume)
        {
            _dispatcher.BeginInvoke(HandleEnvironmentChange);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs eventArgs) =>
        _dispatcher.BeginInvoke(HandleEnvironmentChange);

    /// <summary>The bar's colours follow the taskbar while docked, so they depend on DockOnTaskbar as well as the theme.</summary>
    private void ApplyTheme() => ThemeService.Apply(_settings.Theme, _settings.DockOnTaskbar);

    /// <summary>Windows dark/light mode may have changed; it matters for the "System" theme and the docked bar.</summary>
    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs eventArgs)
    {
        if (eventArgs.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            _dispatcher.BeginInvoke(() =>
            {
                if (!_isDisposed)
                {
                    ApplyTheme();
                }
            });
        }
    }

    /// <summary>Threshold colours come from a converter, so their bindings must be re-read when the palette changes.</summary>
    private void OnThemeChanged(object? sender, EventArgs eventArgs)
    {
        _overlayViewModel.RaiseAllPropertiesChanged();
        _mainViewModel?.RaiseAllPropertiesChanged();
        _trayIconService?.ApplyTheme(ThemeService.IsDark);
    }

    private void HandleEnvironmentChange()
    {
        _networkSpeedService.ResetBaseline();
        _overlayWindow?.EnsureOnScreen();
    }
}
