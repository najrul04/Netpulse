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
    private OverlayWindow? _overlayWindow;
    private SettingsWindow? _settingsWindow;
    private SettingsViewModel? _settingsViewModel;
    private TrayIconService? _trayIconService;
    private Drawing.Icon? _trayIcon;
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

        _overlayWindow = new OverlayWindow { DataContext = _overlayViewModel };
        _overlayWindow.RestorePosition(_settings.WindowLeft, _settings.WindowTop);
        _overlayWindow.SetDocking(_settings.DockOnTaskbar, _settings.TaskbarOffset);
        _overlayWindow.IsPositionLocked = _settings.IsPositionLocked;
        _overlayWindow.SetClickThrough(_settings.IsClickThrough);
        _overlayWindow.PositionChanged += OnOverlayPositionChanged;
        _overlayWindow.SettingsRequested += (_, _) => ShowSettings();
        _overlayWindow.MenuRequested += (_, _) => _trayIconService?.ShowMenuAtCursor();
        _overlayWindow.Closing += OnOverlayClosing;
        _overlayWindow.Show();

        _trayIcon = LoadTrayIcon();
        _trayIconService = new TrayIconService(GetTrayMenuState, ElevationHelper.IsElevated, _trayIcon);
        _trayIconService.ToggleOverlayRequested += (_, _) => ToggleOverlay();
        _trayIconService.LockPositionToggled += (_, _) => ChangeSetting(s => s.IsPositionLocked = !s.IsPositionLocked);
        _trayIconService.ClickThroughToggled += (_, _) => ChangeSetting(s => s.IsClickThrough = !s.IsClickThrough);
        _trayIconService.StartWithWindowsToggled += (_, _) => SetStartWithWindows(!_startupService.IsEnabled());
        _trayIconService.RestartAsAdministratorRequested += (_, _) => RestartAsAdministrator();
        _trayIconService.SettingsRequested += (_, _) => ShowSettings();
        _trayIconService.ExitRequested += (_, _) => Application.Current.Shutdown();

        _samplerService.SnapshotProduced += OnSnapshotProduced;
        _samplerService.Start(_settings.RefreshIntervalMilliseconds);

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void BringOverlayIntoView() => _overlayWindow?.ShowAndBringToFront();

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        _samplerService.SnapshotProduced -= OnSnapshotProduced;
        _samplerService.Dispose();
        _settingsService.SaveNow(_settings);
        _settingsService.Dispose();
        _hardwareMonitorService.Dispose();
        _networkSpeedService.Dispose();

        _trayIconService?.Dispose();
        _trayIcon?.Dispose();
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
        IsOverlayVisible: _overlayWindow?.IsVisible == true,
        IsPositionLocked: _settings.IsPositionLocked,
        IsClickThrough: _settings.IsClickThrough,
        IsStartWithWindowsEnabled: _startupService.IsEnabled());

    private void OnSnapshotProduced(object? sender, SystemSnapshot snapshot)
    {
        if (_isDisposed)
        {
            return;
        }

        _overlayViewModel.ApplySnapshot(snapshot);
        _overlayWindow?.KeepAboveTaskbar();
        _trayIconService?.UpdateTooltip(UnitFormatter.FormatTooltip(snapshot, _settings.NetworkUnit));
    }

    private void ChangeSetting(Action<AppSettings> change)
    {
        change(_settings);
        ApplySettings();
        _settingsViewModel?.RefreshAll();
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
        if (_isDisposed)
        {
            return;
        }

        eventArgs.Cancel = true;
        _dispatcher.BeginInvoke(() => Application.Current.Shutdown());
    }

    private void ToggleOverlay()
    {
        if (_overlayWindow is null)
        {
            return;
        }

        if (_overlayWindow.IsVisible)
        {
            _overlayWindow.HideByUser();
        }
        else
        {
            _overlayWindow.ShowAndBringToFront();
        }
    }

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsViewModel = new SettingsViewModel(
            _settings,
            NetworkSpeedService.GetSelectableAdapterNames(),
            _hardwareMonitorService.GpuNames,
            ElevationHelper.IsElevated,
            HardwareMonitorService.IsPawnIoDriverInstalled(),
            onSettingsChanged: ApplySettings,
            readStartWithWindows: _startupService.IsEnabled,
            writeStartWithWindows: SetStartWithWindows,
            restartAsAdministrator: RestartAsAdministrator,
            resetToDefaults: ResetSettingsToDefaults);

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
    }

    private void RestartAsAdministrator()
    {
        _settingsService.SaveNow(_settings);
        var arguments = $"{App.RestartedArgument} {StartupService.MinimizedArgument}";
        if (ElevationHelper.TryStartElevatedInstance(arguments))
        {
            Application.Current.Shutdown();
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

    private void HandleEnvironmentChange()
    {
        _networkSpeedService.ResetBaseline();
        _overlayWindow?.EnsureOnScreen();
    }
}
