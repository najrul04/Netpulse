using System.Runtime.CompilerServices;
using System.Windows.Input;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.ViewModels;

/// <summary>Edits the live settings object; every change is applied and saved by the owner immediately.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    public const string AutoAdapterOption = "Auto (all physical adapters)";
    public const string AutoGpuOption = "Auto (card with the most video memory)";

    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private readonly Func<bool> _readStartWithWindows;
    private readonly Action<bool> _writeStartWithWindows;
    private bool _isStartWithWindowsEnabled;

    public SettingsViewModel(
        AppSettings settings,
        IReadOnlyList<string> adapterNames,
        IReadOnlyList<string> gpuNames,
        bool isElevated,
        bool isPawnIoDriverInstalled,
        Action onSettingsChanged,
        Func<bool> readStartWithWindows,
        Action<bool> writeStartWithWindows,
        Action restartAsAdministrator,
        Action resetToDefaults)
    {
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;
        _readStartWithWindows = readStartWithWindows;
        _writeStartWithWindows = writeStartWithWindows;
        _isStartWithWindowsEnabled = readStartWithWindows();

        AdapterOptions = BuildOptions(AutoAdapterOption, adapterNames, settings.NetworkAdapterName);
        GpuOptions = BuildOptions(AutoGpuOption, gpuNames, settings.GpuName);
        ShowAdministratorHint = !isElevated;
        ShowDriverHint = isElevated && !isPawnIoDriverInstalled;
        RestartAsAdministratorCommand = new RelayCommand(restartAsAdministrator);
        ResetToDefaultsCommand = new RelayCommand(() =>
        {
            resetToDefaults();
            RefreshAll();
        });
    }

    public IReadOnlyList<int> RefreshIntervalOptions => AppSettings.AllowedRefreshIntervalsMilliseconds;

    public IReadOnlyList<OverlayLayout> LayoutOptions { get; } = Enum.GetValues<OverlayLayout>();

    public IReadOnlyList<AppTheme> ThemeOptions { get; } = Enum.GetValues<AppTheme>();

    public IReadOnlyList<OverlayFontSize> FontSizeOptions { get; } = Enum.GetValues<OverlayFontSize>();

    public IReadOnlyList<NetworkSpeedUnit> NetworkUnitOptions { get; } = Enum.GetValues<NetworkSpeedUnit>();

    public IReadOnlyList<TemperatureUnit> TemperatureUnitOptions { get; } = Enum.GetValues<TemperatureUnit>();

    public IReadOnlyList<string> AdapterOptions { get; }

    public IReadOnlyList<string> GpuOptions { get; }

    public int MinimumOpacityPercent => AppSettings.MinimumOpacityPercent;

    public int MaximumOpacityPercent => AppSettings.MaximumOpacityPercent;

    public int MinimumThresholdPercent => AppSettings.MinimumThresholdPercent;

    public int MaximumThresholdPercent => AppSettings.MaximumThresholdPercent;

    public int MinimumThresholdCelsius => AppSettings.MinimumThresholdCelsius;

    public int MaximumThresholdCelsius => AppSettings.MaximumThresholdCelsius;

    public bool ShowAdministratorHint { get; }

    public bool ShowDriverHint { get; }

    public ICommand RestartAsAdministratorCommand { get; }

    public ICommand ResetToDefaultsCommand { get; }

    public int RefreshIntervalMilliseconds
    {
        get => _settings.RefreshIntervalMilliseconds;
        set => UpdateSetting(_settings.RefreshIntervalMilliseconds, value, v => _settings.RefreshIntervalMilliseconds = v);
    }

    public OverlayLayout Layout
    {
        get => _settings.Layout;
        set => UpdateSetting(_settings.Layout, value, v => _settings.Layout = v);
    }

    public AppTheme Theme
    {
        get => _settings.Theme;
        set => UpdateSetting(_settings.Theme, value, v => _settings.Theme = v);
    }

    public OverlayFontSize FontSize
    {
        get => _settings.FontSize;
        set => UpdateSetting(_settings.FontSize, value, v => _settings.FontSize = v);
    }

    public int OpacityPercent
    {
        get => _settings.OpacityPercent;
        set => UpdateSetting(_settings.OpacityPercent, value, v => _settings.OpacityPercent = v);
    }

    public bool ShowNetwork
    {
        get => _settings.ShowNetwork;
        set => UpdateSetting(_settings.ShowNetwork, value, v => _settings.ShowNetwork = v);
    }

    public bool ShowCpu
    {
        get => _settings.ShowCpu;
        set => UpdateSetting(_settings.ShowCpu, value, v => _settings.ShowCpu = v);
    }

    public bool ShowRam
    {
        get => _settings.ShowRam;
        set => UpdateSetting(_settings.ShowRam, value, v => _settings.ShowRam = v);
    }

    public bool ShowGpu
    {
        get => _settings.ShowGpu;
        set => UpdateSetting(_settings.ShowGpu, value, v => _settings.ShowGpu = v);
    }

    public string SelectedAdapterOption
    {
        get => _settings.NetworkAdapterName ?? AutoAdapterOption;
        set => UpdateSetting(_settings.NetworkAdapterName, ToSettingValue(value, AutoAdapterOption), v => _settings.NetworkAdapterName = v);
    }

    public NetworkSpeedUnit NetworkUnit
    {
        get => _settings.NetworkUnit;
        set => UpdateSetting(_settings.NetworkUnit, value, v => _settings.NetworkUnit = v);
    }

    public string SelectedGpuOption
    {
        get => _settings.GpuName ?? AutoGpuOption;
        set => UpdateSetting(_settings.GpuName, ToSettingValue(value, AutoGpuOption), v => _settings.GpuName = v);
    }

    public TemperatureUnit TemperatureUnit
    {
        get => _settings.TemperatureUnit;
        set => UpdateSetting(_settings.TemperatureUnit, value, v => _settings.TemperatureUnit = v);
    }

    public int UsageWarningPercent
    {
        get => _settings.UsageWarningPercent;
        set => UpdateSetting(_settings.UsageWarningPercent, value, v => _settings.UsageWarningPercent = v);
    }

    public int UsageCriticalPercent
    {
        get => _settings.UsageCriticalPercent;
        set => UpdateSetting(_settings.UsageCriticalPercent, value, v => _settings.UsageCriticalPercent = v);
    }

    public int TemperatureWarningCelsius
    {
        get => _settings.TemperatureWarningCelsius;
        set => UpdateSetting(_settings.TemperatureWarningCelsius, value, v => _settings.TemperatureWarningCelsius = v);
    }

    public int TemperatureCriticalCelsius
    {
        get => _settings.TemperatureCriticalCelsius;
        set => UpdateSetting(_settings.TemperatureCriticalCelsius, value, v => _settings.TemperatureCriticalCelsius = v);
    }

    public bool IsPositionLocked
    {
        get => _settings.IsPositionLocked;
        set => UpdateSetting(_settings.IsPositionLocked, value, v => _settings.IsPositionLocked = v);
    }

    public bool DockOnTaskbar
    {
        get => _settings.DockOnTaskbar;
        set => UpdateSetting(_settings.DockOnTaskbar, value, v => _settings.DockOnTaskbar = v);
    }

    /// <summary>Graphics cards are only listed while GPU monitoring is on.</summary>
    public bool ShowGpuListHint => GpuOptions.Count <= 1;

    public bool IsClickThrough
    {
        get => _settings.IsClickThrough;
        set => UpdateSetting(_settings.IsClickThrough, value, v => _settings.IsClickThrough = v);
    }

    /// <summary>Reflects what really exists in the registry or Task Scheduler, not a stored flag.</summary>
    public bool IsStartWithWindowsEnabled
    {
        get => _isStartWithWindowsEnabled;
        set
        {
            if (value == _isStartWithWindowsEnabled)
            {
                return;
            }

            _writeStartWithWindows(value);
            RefreshStartWithWindows();
        }
    }

    /// <summary>Called when the tray menu changes something this window also shows.</summary>
    public void RefreshAll()
    {
        _isStartWithWindowsEnabled = _readStartWithWindows();
        RefreshSettingValues();
    }

    /// <summary>
    /// Re-reads every setting after another window or the tray menu changed it. Unlike RefreshAll it does
    /// not re-check Start with Windows, which runs schtasks.exe and is too slow for every slider step.
    /// </summary>
    public void RefreshSettingValues() => OnPropertyChanged(string.Empty);

    private void RefreshStartWithWindows()
    {
        _isStartWithWindowsEnabled = _readStartWithWindows();
        OnPropertyChanged(nameof(IsStartWithWindowsEnabled));
    }

    private void UpdateSetting<T>(T currentValue, T newValue, Action<T> assign, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return;
        }

        assign(newValue);
        OnPropertyChanged(propertyName);
        _onSettingsChanged();
    }

    private static string? ToSettingValue(string? option, string autoOption) =>
        option is null || option == autoOption ? null : option;

    private static List<string> BuildOptions(string autoOption, IReadOnlyList<string> names, string? savedName)
    {
        var options = new List<string> { autoOption };
        options.AddRange(names);
        if (savedName is not null && !options.Contains(savedName))
        {
            options.Add(savedName);
        }

        return options;
    }
}
