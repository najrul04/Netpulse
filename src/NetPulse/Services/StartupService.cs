using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;
using NetPulse.Helpers;
using NetPulse.Models;

namespace NetPulse.Services;

/// <summary>
/// A Run key cannot start an elevated app without a UAC prompt, so the elevated case uses a
/// logon task with highest privileges instead. Only one of the two exists at a time.
/// </summary>
public sealed class StartupService
{
    /// <summary>
    /// Marks an automatic start (Windows sign-in, Restart as administrator): only the bar and the tray
    /// icon appear. A launch without it (Start menu, desktop shortcut) also opens the main window.
    /// </summary>
    public const string MinimizedArgument = "--minimized";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = AppPaths.ApplicationName;
    private const string ScheduledTaskName = AppPaths.ApplicationName;
    private const string SchedulerExecutable = "schtasks.exe";
    private const int SchedulerTimeoutMilliseconds = 15000;
    private const string TaskSchemaNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private const string TaskSchemaVersion = "1.2";
    private const string UnlimitedExecutionTime = "PT0S";

    public bool IsEnabled() => RunValueExists(RunValueName) || ScheduledTaskExists(ScheduledTaskName);

    public void Enable(bool runElevated)
    {
        if (runElevated)
        {
            CreateElevatedLogonTask();
            DeleteRunValue();
        }
        else
        {
            WriteRunValue();
            if (ScheduledTaskExists(ScheduledTaskName))
            {
                DeleteScheduledTask(ScheduledTaskName);
            }
        }
    }

    public void Disable()
    {
        DeleteRunValue();
        if (ScheduledTaskExists(ScheduledTaskName))
        {
            DeleteScheduledTask(ScheduledTaskName);
        }
    }

    /// <summary>Removes a Run value written under another name (the app's old name). Returns true if one was there.</summary>
    internal static bool RemoveRunValueNamed(string valueName)
    {
        if (!RunValueExists(valueName))
        {
            return false;
        }

        DeleteRunValue(valueName);
        return true;
    }

    /// <summary>
    /// Removes a logon task registered under another name (the app's old name). Returns true if one was removed.
    /// Deleting an elevated task needs administrator rights, so this throws when not elevated.
    /// </summary>
    internal static bool RemoveScheduledTaskNamed(string taskName)
    {
        if (!ScheduledTaskExists(taskName))
        {
            return false;
        }

        DeleteScheduledTask(taskName);
        return true;
    }

    private static string BuildQuotedExecutablePath() => $"\"{AppPaths.ExecutablePath}\"";

    private static bool RunValueExists(string valueName)
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return runKey?.GetValue(valueName) is not null;
    }

    private static void WriteRunValue()
    {
        try
        {
            using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            runKey.SetValue(RunValueName, $"{BuildQuotedExecutablePath()} {MinimizedArgument}", RegistryValueKind.String);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            throw new StartupConfigurationException($"Could not write the Windows startup entry: {exception.Message}", exception);
        }
    }

    private static void DeleteRunValue() => DeleteRunValue(RunValueName);

    private static void DeleteRunValue(string valueName)
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            runKey?.DeleteValue(valueName, throwOnMissingValue: false);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            throw new StartupConfigurationException($"Could not remove the Windows startup entry: {exception.Message}", exception);
        }
    }

    private static bool ScheduledTaskExists(string taskName) =>
        RunScheduler($"/Query /TN \"{taskName}\"").ExitCode == 0;

    private static void DeleteScheduledTask(string taskName) =>
        RunSchedulerOrThrow($"/Delete /TN \"{taskName}\" /F", "remove the startup task");

    private static void CreateElevatedLogonTask()
    {
        AppPaths.EnsureDataDirectoryExists();
        var taskXmlPath = AppPaths.StartupTaskXmlFile;
        try
        {
            // schtasks only reads task XML as UTF-16.
            File.WriteAllText(taskXmlPath, BuildTaskXml().ToString(), Encoding.Unicode);
            RunSchedulerOrThrow($"/Create /TN \"{ScheduledTaskName}\" /XML \"{taskXmlPath}\" /F", "create the startup task");
        }
        catch (IOException exception)
        {
            throw new StartupConfigurationException($"Could not prepare the startup task: {exception.Message}", exception);
        }
        finally
        {
            File.Delete(taskXmlPath);
        }
    }

    /// <summary>Task XML is used because plain schtasks switches cannot remove the default 72-hour run limit.</summary>
    private static XDocument BuildTaskXml()
    {
        XNamespace ns = TaskSchemaNamespace;
        using var identity = WindowsIdentity.GetCurrent();
        var userId = identity.Name;

        return new XDocument(
            new XElement(ns + "Task",
                new XAttribute("version", TaskSchemaVersion),
                new XElement(ns + "RegistrationInfo",
                    new XElement(ns + "Description", $"Starts {AppPaths.ApplicationName} with administrator rights when you sign in.")),
                new XElement(ns + "Triggers",
                    new XElement(ns + "LogonTrigger",
                        new XElement(ns + "Enabled", "true"),
                        new XElement(ns + "UserId", userId))),
                new XElement(ns + "Principals",
                    new XElement(ns + "Principal",
                        new XAttribute("id", "Author"),
                        new XElement(ns + "UserId", userId),
                        new XElement(ns + "LogonType", "InteractiveToken"),
                        new XElement(ns + "RunLevel", "HighestAvailable"))),
                new XElement(ns + "Settings",
                    new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                    new XElement(ns + "DisallowStartIfOnBatteries", "false"),
                    new XElement(ns + "StopIfGoingOnBatteries", "false"),
                    new XElement(ns + "ExecutionTimeLimit", UnlimitedExecutionTime),
                    new XElement(ns + "Enabled", "true")),
                new XElement(ns + "Actions",
                    new XAttribute("Context", "Author"),
                    new XElement(ns + "Exec",
                        new XElement(ns + "Command", AppPaths.ExecutablePath),
                        new XElement(ns + "Arguments", MinimizedArgument)))));
    }

    private static void RunSchedulerOrThrow(string arguments, string actionDescription)
    {
        var result = RunScheduler(arguments);
        if (result.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(result.Output) ? $"exit code {result.ExitCode}" : result.Output.Trim();
            throw new StartupConfigurationException($"Could not {actionDescription}: {details}");
        }
    }

    private static (int ExitCode, string Output) RunScheduler(string arguments)
    {
        var startInfo = new ProcessStartInfo(SchedulerExecutable, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        try
        {
            using var process = Process.Start(startInfo)
                ?? throw new StartupConfigurationException("Could not start schtasks.exe.");
            var errorTask = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(SchedulerTimeoutMilliseconds))
            {
                process.Kill();
                throw new StartupConfigurationException("schtasks.exe did not finish in time.");
            }

            return (process.ExitCode, errorTask.Result + output);
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new StartupConfigurationException($"Could not run schtasks.exe: {exception.Message}", exception);
        }
    }
}
