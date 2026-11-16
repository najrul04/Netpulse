namespace NetSpeedMeter.Models;

public sealed class StartupConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
