using NetSpeedMeter.Models;

namespace NetSpeedMeter.Helpers;

public static class ThresholdClassifier
{
    public static ThresholdLevel ClassifyUsage(double? percent, AppSettings settings) =>
        Classify(percent, settings.UsageWarningPercent, settings.UsageCriticalPercent);

    public static ThresholdLevel ClassifyTemperature(double? celsius, AppSettings settings) =>
        Classify(celsius, settings.TemperatureWarningCelsius, settings.TemperatureCriticalCelsius);

    public static ThresholdLevel Classify(double? value, double warningThreshold, double criticalThreshold)
    {
        if (value is not { } reading)
        {
            return ThresholdLevel.Normal;
        }

        if (reading >= criticalThreshold)
        {
            return ThresholdLevel.Critical;
        }

        return reading >= warningThreshold ? ThresholdLevel.Warning : ThresholdLevel.Normal;
    }
}
