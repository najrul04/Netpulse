using System.Windows.Controls;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.ViewModels;

public sealed class OverlayViewModel : ViewModelBase
{
    private const double SmallFontSize = 11d;
    private const double MediumFontSize = 13d;
    private const double LargeFontSize = 16d;
    private const double PercentPerOpacityUnit = 100d;

    private AppSettings _settings = new();
    private SystemSnapshot _lastSnapshot = SystemSnapshot.Unavailable;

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
    private Orientation _panelOrientation = Orientation.Horizontal;
    private bool _isHorizontalLayout = true;
    private double _textFontSize = MediumFontSize;
    private double _panelOpacity = 1d;
    private bool _showNetwork = true;
    private bool _showCpu = true;
    private bool _showRam = true;
    private bool _showGpu = true;
    private bool _showSeparatorAfterNetwork = true;
    private bool _showSeparatorAfterCpu = true;
    private bool _showSeparatorAfterRam = true;
    private bool _isCompactLayout = true;
    private string _detailsText = string.Empty;
    private bool _isDockedToTaskbar = true;

    public OverlayViewModel() => RenderSnapshot();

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

    public Orientation PanelOrientation { get => _panelOrientation; private set => SetProperty(ref _panelOrientation, value); }

    public bool IsHorizontalLayout { get => _isHorizontalLayout; private set => SetProperty(ref _isHorizontalLayout, value); }

    public bool IsCompactLayout
    {
        get => _isCompactLayout;
        private set
        {
            if (SetProperty(ref _isCompactLayout, value))
            {
                OnPropertyChanged(nameof(IsRowLayout));
            }
        }
    }

    /// <summary>True for the one-row and the stacked layouts, which share one panel.</summary>
    public bool IsRowLayout => !IsCompactLayout;

    public string DetailsText { get => _detailsText; private set => SetProperty(ref _detailsText, value); }

    public bool ShowCpuRamColumn => ShowCpu || ShowRam;

    /// <summary>On the taskbar the panel drops its dark box so the text reads as part of the taskbar.</summary>
    public bool IsDockedToTaskbar { get => _isDockedToTaskbar; private set => SetProperty(ref _isDockedToTaskbar, value); }

    public double TextFontSize { get => _textFontSize; private set => SetProperty(ref _textFontSize, value); }

    public double PanelOpacity { get => _panelOpacity; private set => SetProperty(ref _panelOpacity, value); }

    public bool ShowNetwork { get => _showNetwork; private set => SetProperty(ref _showNetwork, value); }

    public bool ShowCpu { get => _showCpu; private set => SetProperty(ref _showCpu, value); }

    public bool ShowRam { get => _showRam; private set => SetProperty(ref _showRam, value); }

    public bool ShowGpu { get => _showGpu; private set => SetProperty(ref _showGpu, value); }

    public bool ShowSeparatorAfterNetwork { get => _showSeparatorAfterNetwork; private set => SetProperty(ref _showSeparatorAfterNetwork, value); }

    public bool ShowSeparatorAfterCpu { get => _showSeparatorAfterCpu; private set => SetProperty(ref _showSeparatorAfterCpu, value); }

    public bool ShowSeparatorAfterRam { get => _showSeparatorAfterRam; private set => SetProperty(ref _showSeparatorAfterRam, value); }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings.Clone();

        IsDockedToTaskbar = settings.DockOnTaskbar;
        IsCompactLayout = settings.Layout == OverlayLayout.Compact;
        IsHorizontalLayout = settings.Layout == OverlayLayout.Horizontal;
        PanelOrientation = IsHorizontalLayout ? Orientation.Horizontal : Orientation.Vertical;
        TextFontSize = settings.FontSize switch
        {
            OverlayFontSize.Small => SmallFontSize,
            OverlayFontSize.Large => LargeFontSize,
            _ => MediumFontSize,
        };
        PanelOpacity = settings.OpacityPercent / PercentPerOpacityUnit;
        ShowNetwork = settings.ShowNetwork;
        ShowCpu = settings.ShowCpu;
        ShowRam = settings.ShowRam;
        ShowGpu = settings.ShowGpu;
        OnPropertyChanged(nameof(ShowCpuRamColumn));

        // A separator only sits between two visible groups, and only in the one-row layout.
        ShowSeparatorAfterNetwork = IsHorizontalLayout && ShowNetwork && (ShowCpu || ShowRam || ShowGpu);
        ShowSeparatorAfterCpu = IsHorizontalLayout && ShowCpu && (ShowRam || ShowGpu);
        ShowSeparatorAfterRam = IsHorizontalLayout && ShowRam && ShowGpu;

        RenderSnapshot();
    }

    public void ApplySnapshot(SystemSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        RenderSnapshot();
    }

    private void RenderSnapshot()
    {
        var network = _lastSnapshot.Network;
        var hardware = _lastSnapshot.Hardware;
        var useSpacedSeparator = _settings.Layout == OverlayLayout.Vertical;

        DownloadText = UnitFormatter.FormatSpeed(network.DownloadBytesPerSecond, _settings.NetworkUnit);
        UploadText = UnitFormatter.FormatSpeed(network.UploadBytesPerSecond, _settings.NetworkUnit);

        CpuLoadText = UnitFormatter.FormatPercent(hardware.CpuLoadPercent);
        CpuTemperatureText = UnitFormatter.FormatTemperature(hardware.CpuTemperatureCelsius, _settings.TemperatureUnit);
        RamLoadText = UnitFormatter.FormatPercent(hardware.MemoryLoadPercent);
        RamAmountText = UnitFormatter.FormatMemory(hardware.MemoryUsedGigabytes, hardware.MemoryTotalGigabytes, useSpacedSeparator);
        GpuLoadText = UnitFormatter.FormatPercent(hardware.GpuLoadPercent);
        GpuTemperatureText = UnitFormatter.FormatTemperature(hardware.GpuTemperatureCelsius, _settings.TemperatureUnit);
        GpuMemoryText = UnitFormatter.FormatMemory(hardware.GpuMemoryUsedGigabytes, hardware.GpuMemoryTotalGigabytes, useSpacedSeparator);
        DetailsText = UnitFormatter.FormatDetails(_lastSnapshot, _settings);

        CpuLoadLevel = ClassifyUsage(hardware.CpuLoadPercent);
        RamLoadLevel = ClassifyUsage(hardware.MemoryLoadPercent);
        GpuLoadLevel = ClassifyUsage(hardware.GpuLoadPercent);
        CpuTemperatureLevel = ClassifyTemperature(hardware.CpuTemperatureCelsius);
        GpuTemperatureLevel = ClassifyTemperature(hardware.GpuTemperatureCelsius);
    }

    private ThresholdLevel ClassifyUsage(double? percent) =>
        ThresholdClassifier.Classify(percent, _settings.UsageWarningPercent, _settings.UsageCriticalPercent);

    private ThresholdLevel ClassifyTemperature(double? celsius) =>
        ThresholdClassifier.Classify(celsius, _settings.TemperatureWarningCelsius, _settings.TemperatureCriticalCelsius);
}
