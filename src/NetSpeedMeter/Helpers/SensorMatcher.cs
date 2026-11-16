using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace NetSpeedMeter.Helpers;

public static class SensorMatcher
{
    /// <summary>Returns the sensor matching the earliest candidate name, searching sub-hardware too.</summary>
    public static ISensor? FindFirstByCandidateNames(IHardware? hardware, SensorType sensorType, IReadOnlyList<string> candidateNames)
    {
        if (hardware is null)
        {
            return null;
        }

        var sensorsOfType = EnumerateSensors(hardware).Where(sensor => sensor.SensorType == sensorType).ToList();
        foreach (var candidateName in candidateNames)
        {
            var match = sensorsOfType.FirstOrDefault(sensor =>
                string.Equals(sensor.Name, candidateName, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    public static IReadOnlyList<ISensor> FindAllByNamePrefixes(IHardware? hardware, SensorType sensorType, IReadOnlyList<string> namePrefixes)
    {
        if (hardware is null)
        {
            return [];
        }

        return EnumerateSensors(hardware)
            .Where(sensor => sensor.SensorType == sensorType
                && namePrefixes.Any(prefix => sensor.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public static void LogSelection(string readingName, ISensor? sensor)
    {
        var description = sensor is null ? "none found" : $"'{sensor.Name}' on '{sensor.Hardware.Name}'";
        Debug.WriteLine($"[{AppPaths.ApplicationName}] Sensor for {readingName}: {description}");
    }

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hardware) =>
        hardware.Sensors.Concat(hardware.SubHardware.SelectMany(EnumerateSensors));
}
