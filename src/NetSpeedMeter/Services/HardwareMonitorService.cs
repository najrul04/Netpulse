using System.Diagnostics;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Services;

public sealed class HardwareMonitorService : IDisposable
{
    private const float MinimumPlausibleTemperatureCelsius = 1f;
    private const float MaximumPlausibleTemperatureCelsius = 150f;
    private const float MinimumPercent = 0f;
    private const float MaximumPercent = 100f;
    private const string PawnIoUninstallRegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    private static readonly HardwareType[] GpuHardwareTypes =
        [HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel];

    private readonly object _computerLock = new();
    // GPU monitoring loads every vendor's driver library (about 40 MB), so it is only on while GPU is shown.
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsMemoryEnabled = true,
    };

    private bool _isOpen;
    private bool _isDisposed;
    private string? _preferredGpuName;
    private HardwareSensorSet? _sensors;
    private volatile IReadOnlyList<string> _gpuNames = [];

    /// <summary>Filled once the library has finished opening on the sampling thread.</summary>
    public IReadOnlyList<string> GpuNames => _gpuNames;

    public static bool IsPawnIoDriverInstalled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PawnIoUninstallRegistryKey);
            return key is not null;
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public HardwareSample Sample()
    {
        lock (_computerLock)
        {
            if (_isDisposed)
            {
                return HardwareSample.Unavailable;
            }

            EnsureOpen();
            _sensors ??= ResolveSensors();
            UpdateHardware(_sensors.HardwareToUpdate);
            return ReadSample(_sensors);
        }
    }

    public void SelectGpu(string? gpuName)
    {
        lock (_computerLock)
        {
            if (string.Equals(_preferredGpuName, gpuName, StringComparison.Ordinal))
            {
                return;
            }

            _preferredGpuName = gpuName;
            _sensors = null;
        }
    }

    public void SetGpuMonitoringEnabled(bool isEnabled)
    {
        lock (_computerLock)
        {
            if (_isDisposed || _computer.IsGpuEnabled == isEnabled)
            {
                return;
            }

            _computer.IsGpuEnabled = isEnabled;
            _sensors = null;
            if (_isOpen)
            {
                _gpuNames = FindGpuHardware().Select(gpu => gpu.Name).ToList();
            }
        }
    }

    public void Dispose()
    {
        lock (_computerLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            if (_isOpen)
            {
                _computer.Close();
            }
        }
    }

    private void EnsureOpen()
    {
        if (_isOpen)
        {
            return;
        }

        _computer.Open();
        _isOpen = true;
        _gpuNames = FindGpuHardware().Select(gpu => gpu.Name).ToList();
    }

    private HardwareSensorSet ResolveSensors()
    {
        var cpu = _computer.Hardware.FirstOrDefault(hardware => hardware.HardwareType == HardwareType.Cpu);
        var memory = FindPhysicalMemoryHardware();
        var gpu = SelectGpuHardware();
        var hardwareToUpdate = new[] { cpu, memory, gpu }.OfType<IHardware>().ToList();

        // Some sensors only appear after the first update, so refresh before matching names.
        UpdateHardware(hardwareToUpdate);

        var sensors = new HardwareSensorSet(
            hardwareToUpdate,
            CpuLoad: SensorMatcher.FindFirstByCandidateNames(cpu, SensorType.Load, SensorNames.CpuLoad),
            CpuPackageTemperature: SensorMatcher.FindFirstByCandidateNames(cpu, SensorType.Temperature, SensorNames.CpuPackageTemperature),
            CpuCoreTemperatures: SensorMatcher.FindAllByNamePrefixes(cpu, SensorType.Temperature, SensorNames.CpuCoreTemperaturePrefixes),
            MemoryLoad: SensorMatcher.FindFirstByCandidateNames(memory, SensorType.Load, SensorNames.MemoryLoad),
            MemoryUsed: SensorMatcher.FindFirstByCandidateNames(memory, SensorType.Data, SensorNames.MemoryUsed),
            MemoryAvailable: SensorMatcher.FindFirstByCandidateNames(memory, SensorType.Data, SensorNames.MemoryAvailable),
            GpuLoad: SensorMatcher.FindFirstByCandidateNames(gpu, SensorType.Load, SensorNames.GpuLoad),
            GpuTemperature: SensorMatcher.FindFirstByCandidateNames(gpu, SensorType.Temperature, SensorNames.GpuTemperature),
            GpuMemoryUsed: SensorMatcher.FindFirstByCandidateNames(gpu, SensorType.SmallData, SensorNames.GpuMemoryUsed),
            GpuMemoryTotal: SensorMatcher.FindFirstByCandidateNames(gpu, SensorType.SmallData, SensorNames.GpuMemoryTotal));

        LogSensorSelection(sensors);
        return sensors;
    }

    private IHardware? FindPhysicalMemoryHardware() =>
        _computer.Hardware.FirstOrDefault(hardware =>
            hardware.HardwareType == HardwareType.Memory
            && !hardware.Name.Contains(SensorNames.VirtualMemoryHardwareKeyword, StringComparison.OrdinalIgnoreCase));

    private List<IHardware> FindGpuHardware() =>
        _computer.Hardware.Where(hardware => GpuHardwareTypes.Contains(hardware.HardwareType)).ToList();

    /// <summary>
    /// A named choice wins; otherwise the GPU with the most dedicated memory, which picks the
    /// discrete card over an integrated one from any vendor.
    /// </summary>
    private IHardware? SelectGpuHardware()
    {
        var gpus = FindGpuHardware();
        var preferred = gpus.FirstOrDefault(gpu => string.Equals(gpu.Name, _preferredGpuName, StringComparison.Ordinal));
        if (preferred is not null)
        {
            return preferred;
        }

        UpdateHardware(gpus);
        return gpus
            .OrderByDescending(ReadDedicatedMemoryMegabytes)
            .ThenBy(gpu => gpu.HardwareType == HardwareType.GpuIntel)
            .FirstOrDefault();
    }

    private static float ReadDedicatedMemoryMegabytes(IHardware gpu) =>
        SensorMatcher.FindFirstByCandidateNames(gpu, SensorType.SmallData, SensorNames.GpuMemoryTotal)?.Value ?? 0f;

    private static void UpdateHardware(IEnumerable<IHardware> hardwareItems)
    {
        foreach (var hardware in hardwareItems)
        {
            try
            {
                hardware.Update();
            }
            catch (Exception exception)
            {
                Debug.WriteLine($"[{AppPaths.ApplicationName}] Update failed for '{hardware.Name}': {exception.Message}");
            }
        }
    }

    private static HardwareSample ReadSample(HardwareSensorSet sensors)
    {
        var memoryUsed = ReadNonNegative(sensors.MemoryUsed);
        var memoryAvailable = ReadNonNegative(sensors.MemoryAvailable);
        var memoryTotal = memoryUsed + memoryAvailable;

        return new HardwareSample(
            CpuLoadPercent: ReadPercent(sensors.CpuLoad),
            CpuTemperatureCelsius: ReadCpuTemperature(sensors),
            MemoryLoadPercent: ReadPercent(sensors.MemoryLoad) ?? CalculatePercent(memoryUsed, memoryTotal),
            MemoryUsedGigabytes: memoryUsed,
            MemoryTotalGigabytes: memoryTotal,
            GpuLoadPercent: ReadPercent(sensors.GpuLoad),
            GpuTemperatureCelsius: ReadTemperature(sensors.GpuTemperature),
            GpuMemoryUsedGigabytes: ConvertToGigabytes(ReadNonNegative(sensors.GpuMemoryUsed)),
            GpuMemoryTotalGigabytes: ConvertToGigabytes(ReadNonNegative(sensors.GpuMemoryTotal)));
    }

    private static double? ReadCpuTemperature(HardwareSensorSet sensors)
    {
        var packageTemperature = ReadTemperature(sensors.CpuPackageTemperature);
        if (packageTemperature is not null)
        {
            return packageTemperature;
        }

        var coreTemperatures = sensors.CpuCoreTemperatures
            .Select(ReadTemperature)
            .OfType<double>()
            .ToList();
        return coreTemperatures.Count > 0 ? coreTemperatures.Average() : null;
    }

    /// <summary>Without the kernel driver the library reports 0 °C, which is treated as unreadable.</summary>
    private static double? ReadTemperature(ISensor? sensor) =>
        sensor?.Value is { } value && value is >= MinimumPlausibleTemperatureCelsius and <= MaximumPlausibleTemperatureCelsius
            ? value
            : null;

    private static double? ReadPercent(ISensor? sensor) =>
        sensor?.Value is { } value && float.IsFinite(value) ? Math.Clamp(value, MinimumPercent, MaximumPercent) : null;

    private static double? ReadNonNegative(ISensor? sensor) =>
        sensor?.Value is { } value && float.IsFinite(value) && value >= 0f ? value : null;

    private static double? ConvertToGigabytes(double? megabytes) =>
        megabytes is { } value ? UnitFormatter.ConvertMegabytesToGigabytes(value) : null;

    private static double? CalculatePercent(double? part, double? whole) =>
        part is { } used && whole is { } total && total > 0d ? used / total * MaximumPercent : null;

    private static void LogSensorSelection(HardwareSensorSet sensors)
    {
        SensorMatcher.LogSelection("CPU load", sensors.CpuLoad);
        SensorMatcher.LogSelection("CPU package temperature", sensors.CpuPackageTemperature);
        Debug.WriteLine($"[{AppPaths.ApplicationName}] CPU core temperature fallback sensors: {sensors.CpuCoreTemperatures.Count}");
        SensorMatcher.LogSelection("memory load", sensors.MemoryLoad);
        SensorMatcher.LogSelection("memory used", sensors.MemoryUsed);
        SensorMatcher.LogSelection("memory available", sensors.MemoryAvailable);
        SensorMatcher.LogSelection("GPU load", sensors.GpuLoad);
        SensorMatcher.LogSelection("GPU temperature", sensors.GpuTemperature);
        SensorMatcher.LogSelection("GPU memory used", sensors.GpuMemoryUsed);
        SensorMatcher.LogSelection("GPU memory total", sensors.GpuMemoryTotal);
    }
}
