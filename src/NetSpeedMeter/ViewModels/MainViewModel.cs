using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.ViewModels;

/// <summary>
/// Backs the main window: live readings plus the everyday options. The options are a SettingsViewModel,
/// so this window edits the live settings exactly the way the Settings window does.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly Action<bool> _setBarVisible;
    private SystemSnapshot _lastSnapshot;
    private bool _isBarVisible;

    private string _downloadText = string.Empty;
    private string _uploadText = string.Empty;
    private string _cpuLoadText = string.Empty;
    private string _cpuTemperatureText = string.Empty;
    private string _ramLoadText = string.Empty;
    private string _ramAmountText = string.Empty;
    private string _gpuLoadText = string.Empty;
    private string _gpuTemperatureText = string.Empty;
    private string _gpuMemoryText = string.Empty;
    private ThresholdLevel _cpuLoadLevel;
    private ThresholdLevel _cpuTemperatureLevel;
    private ThresholdLevel _ramLoadLevel;
    private ThresholdLevel _gpuLoadLevel;
    private ThresholdLevel _gpuTemperatureLevel;

    /// <param name="settings">The live settings object; readings are formatted with its current units and thresholds.</param>
    /// <param name="options">Edits the same live settings; changes are applied by the owner straight away.</param>
    /// <param name="initialSnapshot">The latest reading, so a newly opened window does not start empty.</param>
    public MainViewModel(
        AppSettings settings,
        SettingsViewModel options,
        SystemSnapshot initialSnapshot,
        bool isBarVisible,
        Action<bool> setBarVisible,
        Action openSettings,
        Action exitApplication)
    {
        _settings = settings;
        _lastSnapshot = initialSnapshot;
        _isBarVisible = isBarVisible;
        _setBarVisible = setBarVisible;
        Options = options;
        Options.PropertyChanged += OnOptionsPropertyChanged;
        OpenSettingsCommand = new RelayCommand(openSettings);
        ExitCommand = new RelayCommand(exitApplication);
        RefreshReadings();
    }

    public SettingsViewModel Options { get; }

    public ICommand OpenSettingsCommand { get; }

    public ICommand ExitCommand { get; }

    public string ApplicationName => AppPaths.ApplicationName;

    public string VersionText { get; } = $"Version {ReadVersion()}";

    public bool IsStagingChannel => AppPaths.IsStagingChannel;

    public string ExitButtonText => $"Exit {AppPaths.ApplicationName}";

    public string FooterText =>
        $"Closing this window keeps {AppPaths.ApplicationName} running on the taskbar and in the tray. Use Exit to quit.";

    public string StatusText => (IsBarVisible, Options.DockOnTaskbar) switch
    {
        (false, _) => "Running in the tray. The bar is hidden.",
        (true, true) => "Running and shown on the taskbar.",
        _ => "Running and shown as a floating bar on your desktop.",
    };

    /// <summary>Shows or hides the bar. This is not a saved setting: the bar always comes back on the next start.</summary>
    public bool IsBarVisible
    {
        get => _isBarVisible;
        set
        {
            if (value == _isBarVisible)
            {
                return;
            }

            _setBarVisible(value);
            UpdateBarVisibility(value);
        }
    }

    /// <summary>While GPU monitoring is off, the GPU card is replaced by a hint with a switch to turn it on.</summary>
    public bool IsGpuHintVisible => !Options.ShowGpu;

    public bool IsCompactLayoutSelected
    {
        get => Options.Layout == OverlayLayout.Compact;
        set => SelectLayout(value, OverlayLayout.Compact);
    }

    public bool IsHorizontalLayoutSelected
    {
        get => Options.Layout == OverlayLayout.Horizontal;
        set => SelectLayout(value, OverlayLayout.Horizontal);
    }

    public bool IsVerticalLayoutSelected
    {
        get => Options.Layout == OverlayLayout.Vertical;
        set => SelectLayout(value, OverlayLayout.Vertical);
    }

    public bool IsDarkThemeSelected
    {
        get => Options.Theme == AppTheme.Dark;
        set => SelectTheme(value, AppTheme.Dark);
    }

    public bool IsLightThemeSelected
    {
        get => Options.Theme == AppTheme.Light;
        set => SelectTheme(value, AppTheme.Light);
    }

    public bool IsSystemThemeSelected
    {
        get => Options.Theme == AppTheme.System;
        set => SelectTheme(value, AppTheme.System);
    }

    public string DownloadText { get => _downloadText; private set => SetProperty(ref _downloadText, value); }

    public string UploadText { get => _uploadText; private set => SetProperty(ref _uploadText, value); }

    public string CpuLoadText { get => _cpuLoadText; private set => SetProperty(ref _cpuLoadText, value); }

    public string CpuTemperatureText { get => _cpuTemperatureText; private set => SetProperty(ref _cpuTemperatureText, value); }

    public string RamLoadText { get => _ramLoadText; private set => SetProperty(ref _ramLoadText, value); }

    public string RamAmountText { get => _ramAmountText; private set => SetProperty(ref _ramAmountText, value); }

    public string GpuLoadText { get => _gpuLoadText; private set => SetProperty(ref _gpuLoadText, value); }

    public string GpuTemperatureText { get => _gpuTemperatureText; private set => SetProperty(ref _gpuTemperatureText, value); }

    public string GpuMemoryText { get => _gpuMemoryText; private set => SetProperty(ref _gpuMemoryText, value); }

    public ThresholdLevel CpuLoadLevel { get => _cpuLoadLevel; private set => SetProperty(ref _cpuLoadLevel, value); }

    public ThresholdLevel CpuTemperatureLevel { get => _cpuTemperatureLevel; private set => SetProperty(ref _cpuTemperatureLevel, value); }

    public ThresholdLevel RamLoadLevel { get => _ramLoadLevel; private set => SetProperty(ref _ramLoadLevel, value); }

    public ThresholdLevel GpuLoadLevel { get => _gpuLoadLevel; private set => SetProperty(ref _gpuLoadLevel, value); }

    public ThresholdLevel GpuTemperatureLevel { get => _gpuTemperatureLevel; private set => SetProperty(ref _gpuTemperatureLevel, value); }

    public void ApplySnapshot(SystemSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        RefreshReadings();
    }

    /// <summary>Called by the owner when the bar is shown or hidden from anywhere, such as the tray menu.</summary>
    public void UpdateBarVisibility(bool isVisible)
    {
        if (SetProperty(ref _isBarVisible, isVisible, nameof(IsBarVisible)))
        {
            OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>Formats the last reading again, for example after the speed unit or a threshold changed.</summary>
    public void RefreshReadings()
    {
        var network = _lastSnapshot.Network;
        var hardware = _lastSnapshot.Hardware;
        var temperatureUnit = _settings.TemperatureUnit;

        // The bar pads values to fixed widths for its monospaced columns; this window does not need that.
        DownloadText = UnitFormatter.FormatSpeed(network.DownloadBytesPerSecond, _settings.NetworkUnit).Trim();
        UploadText = UnitFormatter.FormatSpeed(network.UploadBytesPerSecond, _settings.NetworkUnit).Trim();
        CpuLoadText = UnitFormatter.FormatPercent(hardware.CpuLoadPercent).Trim();
        CpuTemperatureText = UnitFormatter.FormatTemperature(hardware.CpuTemperatureCelsius, temperatureUnit).Trim();
        RamLoadText = UnitFormatter.FormatPercent(hardware.MemoryLoadPercent).Trim();
        RamAmountText = UnitFormatter.FormatMemory(hardware.MemoryUsedGigabytes, hardware.MemoryTotalGigabytes, useSpacedSeparator: true).Trim();
        GpuLoadText = UnitFormatter.FormatPercent(hardware.GpuLoadPercent).Trim();
        GpuTemperatureText = UnitFormatter.FormatTemperature(hardware.GpuTemperatureCelsius, temperatureUnit).Trim();
        GpuMemoryText = UnitFormatter.FormatMemory(hardware.GpuMemoryUsedGigabytes, hardware.GpuMemoryTotalGigabytes, useSpacedSeparator: true).Trim();

        CpuLoadLevel = ThresholdClassifier.ClassifyUsage(hardware.CpuLoadPercent, _settings);
        RamLoadLevel = ThresholdClassifier.ClassifyUsage(hardware.MemoryLoadPercent, _settings);
        GpuLoadLevel = ThresholdClassifier.ClassifyUsage(hardware.GpuLoadPercent, _settings);
        CpuTemperatureLevel = ThresholdClassifier.ClassifyTemperature(hardware.CpuTemperatureCelsius, _settings);
        GpuTemperatureLevel = ThresholdClassifier.ClassifyTemperature(hardware.GpuTemperatureCelsius, _settings);
    }

    /// <summary>The SDK appends "+commit" to the informational version; only the version number is shown.</summary>
    private static string ReadVersion()
    {
        var assembly = typeof(MainViewModel).Assembly;
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return assembly.GetName().Version?.ToString(3) ?? UnitFormatter.MissingValue;
        }

        var metadataStart = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        return metadataStart >= 0 ? informationalVersion[..metadataStart] : informationalVersion;
    }

    /// <summary>Radio buttons also write false when another one is picked; only the picked one counts.</summary>
    private void SelectLayout(bool isSelected, OverlayLayout layout)
    {
        if (isSelected)
        {
            Options.Layout = layout;
        }
    }

    private void SelectTheme(bool isSelected, AppTheme theme)
    {
        if (isSelected)
        {
            Options.Theme = theme;
        }
    }

    private void OnOptionsPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        var propertyName = eventArgs.PropertyName;
        var refreshesEverything = string.IsNullOrEmpty(propertyName);

        if (refreshesEverything || propertyName == nameof(SettingsViewModel.Layout))
        {
            OnPropertyChanged(nameof(IsCompactLayoutSelected));
            OnPropertyChanged(nameof(IsHorizontalLayoutSelected));
            OnPropertyChanged(nameof(IsVerticalLayoutSelected));
        }

        if (refreshesEverything || propertyName == nameof(SettingsViewModel.Theme))
        {
            OnPropertyChanged(nameof(IsDarkThemeSelected));
            OnPropertyChanged(nameof(IsLightThemeSelected));
            OnPropertyChanged(nameof(IsSystemThemeSelected));
        }

        if (refreshesEverything || propertyName == nameof(SettingsViewModel.DockOnTaskbar))
        {
            OnPropertyChanged(nameof(StatusText));
        }

        if (refreshesEverything || propertyName == nameof(SettingsViewModel.ShowGpu))
        {
            OnPropertyChanged(nameof(IsGpuHintVisible));
        }
    }
}
