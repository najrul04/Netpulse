using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Services;

public sealed class SettingsService : IDisposable
{
    private static readonly TimeSpan SaveDebounceDelay = TimeSpan.FromMilliseconds(750);
    private const string TemporaryFileSuffix = ".tmp";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly DispatcherTimer _saveDebounceTimer;
    private AppSettings? _pendingSettings;

    public SettingsService()
    {
        _saveDebounceTimer = new DispatcherTimer { Interval = SaveDebounceDelay };
        _saveDebounceTimer.Tick += OnSaveDebounceElapsed;
    }

    /// <summary>Never throws: a missing, unreadable or corrupt file gives defaults and is rewritten.</summary>
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            ErrorLogger.Log(exception, "The settings file could not be read. Defaults were used and the file was rewritten.");
        }

        var defaults = new AppSettings();
        SaveNow(defaults);
        return defaults;
    }

    public void RequestSave(AppSettings settings)
    {
        _pendingSettings = settings.Clone();
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    public void SaveNow(AppSettings settings)
    {
        _saveDebounceTimer.Stop();
        _pendingSettings = null;
        WriteToDisk(settings);
    }

    public void Dispose()
    {
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Tick -= OnSaveDebounceElapsed;
    }

    private void OnSaveDebounceElapsed(object? sender, EventArgs eventArgs)
    {
        _saveDebounceTimer.Stop();
        if (_pendingSettings is { } pending)
        {
            _pendingSettings = null;
            WriteToDisk(pending);
        }
    }

    private static void WriteToDisk(AppSettings settings)
    {
        try
        {
            AppPaths.EnsureDataDirectoryExists();
            var temporaryFile = AppPaths.SettingsFile + TemporaryFileSuffix;
            File.WriteAllText(temporaryFile, JsonSerializer.Serialize(settings, SerializerOptions), Encoding.UTF8);
            File.Move(temporaryFile, AppPaths.SettingsFile, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorLogger.Log(exception, "The settings file could not be saved.");
        }
    }
}
