namespace NetSpeedMeter.Models;

public sealed record HardwareSample(
    double? CpuLoadPercent,
    double? CpuTemperatureCelsius,
    double? MemoryLoadPercent,
    double? MemoryUsedGigabytes,
    double? MemoryTotalGigabytes,
    double? GpuLoadPercent,
    double? GpuTemperatureCelsius,
    double? GpuMemoryUsedGigabytes,
    double? GpuMemoryTotalGigabytes)
{
    public static HardwareSample Unavailable { get; } = new(null, null, null, null, null, null, null, null, null);
}
