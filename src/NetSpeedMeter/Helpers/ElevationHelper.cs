using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace NetSpeedMeter.Helpers;

public static class ElevationHelper
{
    private const int UserCancelledUacErrorCode = 1223;
    private const string RunAsVerb = "runas";

    public static bool IsElevated { get; } = DetectElevation();

    /// <summary>Returns true when the elevated copy started; false when the user declined the UAC prompt.</summary>
    public static bool TryStartElevatedInstance(string arguments)
    {
        try
        {
            Process.Start(new ProcessStartInfo(AppPaths.ExecutablePath, arguments)
            {
                UseShellExecute = true,
                Verb = RunAsVerb,
            });
            return true;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == UserCancelledUacErrorCode)
        {
            return false;
        }
    }

    private static bool DetectElevation()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
