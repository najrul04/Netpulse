namespace NetSpeedMeter.Models;

public sealed class AppSettings
{
    public const int DefaultRefreshIntervalMilliseconds = 1000;
    public const int MinimumOpacityPercent = 40;
    public const int MaximumOpacityPercent = 100;
    public const int MinimumThresholdPercent = 1;
    public const int MaximumThresholdPercent = 100;
    public const int MinimumThresholdCelsius = 30;
    public const int MaximumThresholdCelsius = 110;
    public const int DefaultUsageWarningPercent = 75;
    public const int DefaultUsageCriticalPercent = 90;
    public const int DefaultTemperatureWarningCelsius = 75;
    public const int DefaultTemperatureCriticalCelsius = 88;

    /// <summary>Just right of the Windows 11 weather widget at the left end of the taskbar.</summary>
    public const double DefaultTaskbarOffset = 120d;

    public static readonly IReadOnlyList<int> AllowedRefreshIntervalsMilliseconds = [500, 1000, 2000];

    public int RefreshIntervalMilliseconds { get; set; } = DefaultRefreshIntervalMilliseconds;

    public OverlayLayout Layout { get; set; } = OverlayLayout.Compact;

    public AppTheme Theme { get; set; } = AppTheme.Dark;

    public OverlayFontSize FontSize { get; set; } = OverlayFontSize.Medium;

    public int OpacityPercent { get; set; } = MaximumOpacityPercent;

    public bool ShowNetwork { get; set; } = true;

    public bool ShowCpu { get; set; } = true;

    public bool ShowRam { get; set; } = true;

    public bool ShowGpu { get; set; }

    /// <summary>Null means Auto: sum every physical adapter that is up.</summary>
    public string? NetworkAdapterName { get; set; }

    public NetworkSpeedUnit NetworkUnit { get; set; } = NetworkSpeedUnit.Bits;

    /// <summary>Null means Auto: the GPU with the most dedicated memory.</summary>
    public string? GpuName { get; set; }

    public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Celsius;

    public int UsageWarningPercent { get; set; } = DefaultUsageWarningPercent;

    public int UsageCriticalPercent { get; set; } = DefaultUsageCriticalPercent;

    public int TemperatureWarningCelsius { get; set; } = DefaultTemperatureWarningCelsius;

    public int TemperatureCriticalCelsius { get; set; } = DefaultTemperatureCriticalCelsius;

    public bool IsPositionLocked { get; set; }

    public bool IsClickThrough { get; set; }

    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    /// <summary>When true the bar sits on the taskbar and only moves sideways along it.</summary>
    public bool DockOnTaskbar { get; set; } = true;

    /// <summary>Distance in device-independent pixels from the left end of the taskbar.</summary>
    public double TaskbarOffset { get; set; } = DefaultTaskbarOffset;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void CopyFrom(AppSettings source)
    {
        RefreshIntervalMilliseconds = source.RefreshIntervalMilliseconds;
        Layout = source.Layout;
        Theme = source.Theme;
        FontSize = source.FontSize;
        OpacityPercent = source.OpacityPercent;
        ShowNetwork = source.ShowNetwork;
        ShowCpu = source.ShowCpu;
        ShowRam = source.ShowRam;
        ShowGpu = source.ShowGpu;
        NetworkAdapterName = source.NetworkAdapterName;
        NetworkUnit = source.NetworkUnit;
        GpuName = source.GpuName;
        TemperatureUnit = source.TemperatureUnit;
        UsageWarningPercent = source.UsageWarningPercent;
        UsageCriticalPercent = source.UsageCriticalPercent;
        TemperatureWarningCelsius = source.TemperatureWarningCelsius;
        TemperatureCriticalCelsius = source.TemperatureCriticalCelsius;
        IsPositionLocked = source.IsPositionLocked;
        IsClickThrough = source.IsClickThrough;
        WindowLeft = source.WindowLeft;
        WindowTop = source.WindowTop;
        DockOnTaskbar = source.DockOnTaskbar;
        TaskbarOffset = source.TaskbarOffset;
    }

    /// <summary>Repairs out-of-range values from a hand-edited or old settings file.</summary>
    public void Normalize()
    {
        if (!AllowedRefreshIntervalsMilliseconds.Contains(RefreshIntervalMilliseconds))
        {
            RefreshIntervalMilliseconds = DefaultRefreshIntervalMilliseconds;
        }

        Layout = Enum.IsDefined(Layout) ? Layout : OverlayLayout.Compact;
        Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.Dark;
        FontSize = Enum.IsDefined(FontSize) ? FontSize : OverlayFontSize.Medium;
        NetworkUnit = Enum.IsDefined(NetworkUnit) ? NetworkUnit : NetworkSpeedUnit.Bits;
        TemperatureUnit = Enum.IsDefined(TemperatureUnit) ? TemperatureUnit : TemperatureUnit.Celsius;
        OpacityPercent = Math.Clamp(OpacityPercent, MinimumOpacityPercent, MaximumOpacityPercent);
        UsageWarningPercent = Math.Clamp(UsageWarningPercent, MinimumThresholdPercent, MaximumThresholdPercent);
        UsageCriticalPercent = Math.Clamp(UsageCriticalPercent, MinimumThresholdPercent, MaximumThresholdPercent);
        TemperatureWarningCelsius = Math.Clamp(TemperatureWarningCelsius, MinimumThresholdCelsius, MaximumThresholdCelsius);
        TemperatureCriticalCelsius = Math.Clamp(TemperatureCriticalCelsius, MinimumThresholdCelsius, MaximumThresholdCelsius);
        NetworkAdapterName = string.IsNullOrWhiteSpace(NetworkAdapterName) ? null : NetworkAdapterName;
        GpuName = string.IsNullOrWhiteSpace(GpuName) ? null : GpuName;

        if (WindowLeft is { } left && !double.IsFinite(left))
        {
            WindowLeft = null;
        }

        if (WindowTop is { } top && !double.IsFinite(top))
        {
            WindowTop = null;
        }

        if (!double.IsFinite(TaskbarOffset) || TaskbarOffset < 0d)
        {
            TaskbarOffset = DefaultTaskbarOffset;
        }
    }
}
