using System.Globalization;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Helpers;

/// <summary>The only place where raw readings become display text.</summary>
public static class UnitFormatter
{
    public const string MissingValue = "n/a";

    public const int BitsStepSize = 1000;
    public const int BytesStepSize = 1024;
    private const int BitsPerByte = 8;
    private const int UnitSwitchThreshold = 1000;
    private const double MemoryDecimalLimitGigabytes = 100d;
    private const double SmallestWholeGigabyteTotal = 1d;
    private const int MaximumTooltipLength = 127;

    private const int SpeedFieldWidth = 10;
    private const int PercentFieldWidth = 4;
    private const int TemperatureFieldWidth = 5;
    private const int CompactMemoryFieldWidth = 12;
    private const int SpacedMemoryFieldWidth = 14;

    private static readonly string[] BitUnits = ["Kbps", "Mbps", "Gbps"];
    private static readonly string[] ByteUnits = ["KB/s", "MB/s", "GB/s"];
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static string FormatSpeed(double? bytesPerSecond, NetworkSpeedUnit unit) =>
        FormatSpeedText(bytesPerSecond, unit).PadLeft(SpeedFieldWidth);

    public static string FormatPercent(double? percent) =>
        FormatPercentText(percent).PadLeft(PercentFieldWidth);

    public static string FormatTemperature(double? celsius, TemperatureUnit unit)
    {
        if (celsius is not { } value)
        {
            return MissingValue.PadLeft(TemperatureFieldWidth);
        }

        var converted = unit == TemperatureUnit.Fahrenheit ? ConvertCelsiusToFahrenheit(value) : value;
        var symbol = unit == TemperatureUnit.Fahrenheit ? "°F" : "°C";
        return string.Create(Culture, $"{Math.Round(converted):0}{symbol}").PadLeft(TemperatureFieldWidth);
    }

    public static string FormatMemory(double? usedGigabytes, double? totalGigabytes, bool useSpacedSeparator)
    {
        var width = useSpacedSeparator ? SpacedMemoryFieldWidth : CompactMemoryFieldWidth;
        if (usedGigabytes is not { } used || totalGigabytes is not { } total)
        {
            return MissingValue.PadLeft(width);
        }

        var separator = useSpacedSeparator ? " / " : "/";
        var usedText = used < MemoryDecimalLimitGigabytes ? used.ToString("0.0", Culture) : used.ToString("0", Culture);
        return $"{usedText}{separator}{FormatMemoryTotal(total)} GB".PadLeft(width);
    }

    public static string FormatTooltip(SystemSnapshot snapshot, NetworkSpeedUnit networkUnit)
    {
        var tooltip = string.Create(
            Culture,
            $"↓ {FormatSpeedText(snapshot.Network.DownloadBytesPerSecond, networkUnit)}  ↑ {FormatSpeedText(snapshot.Network.UploadBytesPerSecond, networkUnit)}\nCPU {FormatPercentText(snapshot.Hardware.CpuLoadPercent)}  RAM {FormatPercentText(snapshot.Hardware.MemoryLoadPercent)}");

        return tooltip.Length <= MaximumTooltipLength ? tooltip : tooltip[..MaximumTooltipLength];
    }

    /// <summary>The full reading list shown when hovering over the bar. GPU is listed only while it is monitored.</summary>
    public static string FormatDetails(SystemSnapshot snapshot, AppSettings settings)
    {
        var network = snapshot.Network;
        var hardware = snapshot.Hardware;
        var temperatureUnit = settings.TemperatureUnit;
        var lines = new List<string>
        {
            $"Download   {FormatSpeedText(network.DownloadBytesPerSecond, settings.NetworkUnit)}",
            $"Upload     {FormatSpeedText(network.UploadBytesPerSecond, settings.NetworkUnit)}",
            $"CPU        {FormatPercentText(hardware.CpuLoadPercent).Trim()}   {FormatTemperature(hardware.CpuTemperatureCelsius, temperatureUnit).Trim()}",
            $"RAM        {FormatPercentText(hardware.MemoryLoadPercent).Trim()}   {FormatMemory(hardware.MemoryUsedGigabytes, hardware.MemoryTotalGigabytes, useSpacedSeparator: true).Trim()}",
        };

        if (settings.ShowGpu)
        {
            lines.Add($"GPU        {FormatPercentText(hardware.GpuLoadPercent).Trim()}   {FormatTemperature(hardware.GpuTemperatureCelsius, temperatureUnit).Trim()}   {FormatMemory(hardware.GpuMemoryUsedGigabytes, hardware.GpuMemoryTotalGigabytes, useSpacedSeparator: true).Trim()}");
        }

        return string.Join('\n', lines);
    }

    public static double ConvertMegabytesToGigabytes(double megabytes) => megabytes / BytesStepSize;

    private static string FormatSpeedText(double? bytesPerSecond, NetworkSpeedUnit unit)
    {
        if (bytesPerSecond is not { } value)
        {
            return MissingValue;
        }

        var (amount, stepSize, unitNames) = unit == NetworkSpeedUnit.Bits
            ? (Math.Max(0d, value) * BitsPerByte, (double)BitsStepSize, BitUnits)
            : (Math.Max(0d, value), (double)BytesStepSize, ByteUnits);

        var kilo = amount / stepSize;
        if (Math.Round(kilo) < UnitSwitchThreshold)
        {
            return string.Create(Culture, $"{kilo:0} {unitNames[0]}");
        }

        var mega = kilo / stepSize;
        if (Math.Round(mega, 1) < UnitSwitchThreshold)
        {
            return string.Create(Culture, $"{mega:0.0} {unitNames[1]}");
        }

        return string.Create(Culture, $"{mega / stepSize:0.00} {unitNames[2]}");
    }

    private static string FormatPercentText(double? percent) =>
        percent is { } value ? string.Create(Culture, $"{Math.Round(value),3:0}%") : MissingValue;

    private static string FormatMemoryTotal(double totalGigabytes) =>
        totalGigabytes >= SmallestWholeGigabyteTotal
            ? Math.Round(totalGigabytes).ToString("0", Culture)
            : totalGigabytes.ToString("0.0", Culture);

    private static double ConvertCelsiusToFahrenheit(double celsius) => (celsius * 9d / 5d) + 32d;
}
