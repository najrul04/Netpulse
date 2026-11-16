using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace NetSpeedMeter.Helpers;

public static class ErrorLogger
{
    private const long MaximumLogSizeBytes = 1024 * 1024;
    private const int RetainedTailBytes = 512 * 1024;
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss.fff zzz";

    private static readonly object LogFileLock = new();

    public static void Log(Exception exception, string context)
    {
        var entry = new StringBuilder()
            .Append('[').Append(DateTimeOffset.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture)).Append("] ")
            .AppendLine(context)
            .AppendLine(exception.ToString())
            .AppendLine()
            .ToString();

        try
        {
            lock (LogFileLock)
            {
                AppPaths.EnsureDataDirectoryExists();
                TrimLogIfTooLarge();
                File.AppendAllText(AppPaths.ErrorLogFile, entry, Encoding.UTF8);
            }
        }
        catch (Exception loggingFailure)
        {
            Debug.WriteLine($"Could not write the error log: {loggingFailure}");
        }
    }

    private static void TrimLogIfTooLarge()
    {
        var logFile = new FileInfo(AppPaths.ErrorLogFile);
        if (!logFile.Exists || logFile.Length <= MaximumLogSizeBytes)
        {
            return;
        }

        var tail = new byte[RetainedTailBytes];
        using (var stream = logFile.OpenRead())
        {
            stream.Seek(-RetainedTailBytes, SeekOrigin.End);
            stream.ReadExactly(tail);
        }

        File.WriteAllBytes(AppPaths.ErrorLogFile, tail);
    }
}
