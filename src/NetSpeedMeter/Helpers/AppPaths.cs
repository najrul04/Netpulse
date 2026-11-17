using System.IO;

namespace NetSpeedMeter.Helpers;

/// <summary>
/// Names and paths that differ per release channel. Every per-app identity (settings folder,
/// startup entry, scheduled task, single-instance lock) derives from these, so staging and
/// production never collide.
/// </summary>
public static class AppPaths
{
#if STAGING
    public const string ApplicationName = "NetSpeedMeter Staging";
    public const string ChannelIdentifier = "NetSpeedMeter.Staging";
    public const bool IsStagingChannel = true;
    public const string TooltipChannelPrefix = "[Staging]\n";
#else
    public const string ApplicationName = "NetSpeedMeter";
    public const string ChannelIdentifier = "NetSpeedMeter";
    public const bool IsStagingChannel = false;
    public const string TooltipChannelPrefix = "";
#endif

    private const string SettingsFileName = "settings.json";
    private const string ErrorLogFileName = "error.log";
    private const string StartupTaskXmlFileName = "startup-task.xml";

    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ApplicationName);

    public static string SettingsFile { get; } = Path.Combine(DataDirectory, SettingsFileName);

    public static string ErrorLogFile { get; } = Path.Combine(DataDirectory, ErrorLogFileName);

    public static string StartupTaskXmlFile { get; } = Path.Combine(DataDirectory, StartupTaskXmlFileName);

    public static string ExecutablePath =>
        Environment.ProcessPath ?? throw new InvalidOperationException("The path of the running executable is unknown.");

    public static void EnsureDataDirectoryExists() => Directory.CreateDirectory(DataDirectory);
}
