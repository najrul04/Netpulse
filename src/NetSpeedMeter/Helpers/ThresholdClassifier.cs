using NetSpeedMeter.Models;

namespace NetSpeedMeter.Helpers;

public static class ThresholdClassifier
{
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
