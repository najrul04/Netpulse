using LibreHardwareMonitor.Hardware;

namespace NetSpeedMeter.Models;

/// <summary>Sensors resolved once by name matching, so each tick only reads values.</summary>
public sealed record HardwareSensorSet(
    IReadOnlyList<IHardware> HardwareToUpdate,
    ISensor? CpuLoad,
    ISensor? CpuPackageTemperature,
    IReadOnlyList<ISensor> CpuCoreTemperatures,
    ISensor? MemoryLoad,
    ISensor? MemoryUsed,
    ISensor? MemoryAvailable,
    ISensor? GpuLoad,
    ISensor? GpuTemperature,
    ISensor? GpuMemoryUsed,
    ISensor? GpuMemoryTotal);
