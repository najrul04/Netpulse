using System.IO;
using NetPulse.Helpers;
using NetPulse.Models;

namespace NetPulse.Services;

/// <summary>
/// NetPulse was called NetSpeedMeter up to version 1.0.2. On start, this carries an old install over to the
/// new name: it copies the settings file and swaps the old startup entry for a new one. The old settings
/// folder is left in place so going back to the old version still works.
/// </summary>
public static class LegacyInstallMigration
{
    /// <summary>Never throws: a failed step is logged and the app starts normally.</summary>
    public static void Run()
    {
        CopySettings();
        MoveStartupEntry();
    }

    private static void CopySettings()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile) || !File.Exists(AppPaths.LegacySettingsFile))
            {
                return;
            }

            AppPaths.EnsureDataDirectoryExists();
            File.Copy(AppPaths.LegacySettingsFile, AppPaths.SettingsFile, overwrite: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLogger.Log(exception, "Could not copy the settings from the old NetSpeedMeter install.");
        }
    }

    private static void MoveStartupEntry()
    {
        var startupWasOn = false;

        try
        {
            startupWasOn |= StartupService.RemoveRunValueNamed(AppPaths.LegacyApplicationName);
        }
        catch (StartupConfigurationException exception)
        {
            ErrorLogger.Log(exception, "Could not remove the old NetSpeedMeter startup entry.");
        }

        // Asking schtasks costs a process start, so only when the old version was ever used on this account.
        try
        {
            if (Directory.Exists(AppPaths.LegacyDataDirectory))
            {
                startupWasOn |= StartupService.RemoveScheduledTaskNamed(AppPaths.LegacyApplicationName);
            }
        }
        catch (StartupConfigurationException exception)
        {
            // An elevated task can only be removed with administrator rights; running as administrator once fixes it.
            ErrorLogger.Log(exception, "Could not remove the old NetSpeedMeter startup task. Run NetPulse as administrator once to remove it.");
        }

        if (!startupWasOn)
        {
            return;
        }

        try
        {
            var startupService = new StartupService();
            if (!startupService.IsEnabled())
            {
                startupService.Enable(runElevated: ElevationHelper.IsElevated);
            }
        }
        catch (StartupConfigurationException exception)
        {
            ErrorLogger.Log(exception, "Could not turn on Start with Windows for NetPulse after removing the old entry.");
        }
    }
}
