using System.IO;

namespace NetPulse.Helpers;

/// <summary>
/// Names and paths that differ per release channel. Every per-app identity (settings folder,
/// startup entry, scheduled task, single-instance lock) derives from these, so staging and
/// production never collide.
/// </summary>
public static class AppPaths
{
#if STAGING
    public const string ApplicationName = "NetPulse Staging";
    public const string ChannelIdentifier = "NetPulse.Staging";
    public const bool IsStagingChannel = true;
    public const string TooltipChannelPrefix = "[Staging]\n";
    public const string LegacyApplicationName = "NetSpeedMeter Staging";
#else
    public const string ApplicationName = "NetPulse";
    public const string ChannelIdentifier = "NetPulse";
    public const bool IsStagingChannel = false;
    public const string TooltipChannelPrefix = "";
    public const string LegacyApplicationName = "NetSpeedMeter";
#endif

    private const string SettingsFileName = "settings.json";
    private const string ErrorLogFileName = "error.log";
    private const string StartupTaskXmlFileName = "startup-task.xml";

    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ApplicationName);

    /// <summary>
    /// The app was called NetSpeedMeter up to version 1.0.2. The legacy name only exists to carry
    /// settings and the startup entry of an old install over to the new name.
    /// </summary>
    public static string LegacyDataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        LegacyApplicationName);

    public static string LegacySettingsFile { get; } = Path.Combine(LegacyDataDirectory, SettingsFileName);

    public static string SettingsFile { get; } = Path.Combine(DataDirectory, SettingsFileName);

    public static string ErrorLogFile { get; } = Path.Combine(DataDirectory, ErrorLogFileName);

    public static string StartupTaskXmlFile { get; } = Path.Combine(DataDirectory, StartupTaskXmlFileName);

    public static string ExecutablePath =>
        Environment.ProcessPath ?? throw new InvalidOperationException("The path of the running executable is unknown.");

    public static void EnsureDataDirectoryExists() => Directory.CreateDirectory(DataDirectory);
}
