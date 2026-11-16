namespace NetSpeedMeter.Models;

/// <summary>
/// Candidate sensor names in priority order. Names differ by vendor and library version,
/// so each reading tries several before giving up.
/// </summary>
public static class SensorNames
{
    public static readonly IReadOnlyList<string> CpuLoad = ["CPU Total"];

    public static readonly IReadOnlyList<string> CpuPackageTemperature =
        ["CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Package", "CPU Cores"];

    public static readonly IReadOnlyList<string> CpuCoreTemperaturePrefixes = ["CPU Core #", "Core #", "CCD"];

    public static readonly IReadOnlyList<string> MemoryLoad = ["Memory"];

    public static readonly IReadOnlyList<string> MemoryUsed = ["Memory Used", "Used Memory"];

    public static readonly IReadOnlyList<string> MemoryAvailable = ["Memory Available", "Available Memory"];

    public const string VirtualMemoryHardwareKeyword = "Virtual";

    public static readonly IReadOnlyList<string> GpuLoad = ["GPU Core", "D3D 3D"];

    public static readonly IReadOnlyList<string> GpuTemperature = ["GPU Core", "GPU Temperature", "GPU SoC"];

    // D3D dedicated usage first: it is the figure Task Manager shows as "Dedicated GPU memory".
    public static readonly IReadOnlyList<string> GpuMemoryUsed = ["D3D Dedicated Memory Used", "GPU Memory Used"];

    public static readonly IReadOnlyList<string> GpuMemoryTotal = ["GPU Memory Total", "D3D Dedicated Memory Total"];
}
