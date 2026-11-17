using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Services;

/// <summary>
/// Switches every window between the dark and light palettes, and gives the bar colours that suit what it
/// sits on: the taskbar's own colour while docked, the app theme while floating.
/// </summary>
public static class ThemeService
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private const string TaskbarUsesLightThemeValue = "SystemUsesLightTheme";
    private const int PaletteSlot = 0;

    /// <summary>Bar brush keys used by OverlayWindow, and the palette brush each one copies.</summary>
    private static readonly (string BarKey, string PaletteKey)[] BarBrushes =
    [
        ("BarTextBrush", "NormalTextBrush"),
        ("BarLabelTextBrush", "LabelTextBrush"),
        ("BarWarningBrush", "WarningTextBrush"),
        ("BarCriticalBrush", "CriticalTextBrush"),
        ("BarPanelBackgroundBrush", "PanelBackgroundBrush"),
        ("BarPanelBorderBrush", "CardBorderBrush"),
    ];

    private static readonly ResourceDictionary DarkPalette = LoadPalette("Dark");
    private static readonly ResourceDictionary LightPalette = LoadPalette("Light");
    private static bool _isApplied;

    /// <summary>Raised after the colours changed, so view models can re-read colour-dependent bindings.</summary>
    public static event EventHandler? Changed;

    public static bool IsDark { get; private set; } = true;

    public static bool IsBarDark { get; private set; } = true;

    /// <summary>Applies the chosen theme. Cheap when nothing changed, so it can run on every Windows setting change.</summary>
    public static void Apply(AppTheme theme, bool isBarDockedOnTaskbar)
    {
        var isDark = theme switch
        {
            AppTheme.Light => false,
            AppTheme.System => !ReadPersonalizeFlag(AppsUseLightThemeValue),
            _ => true,
        };
        var isBarDark = isBarDockedOnTaskbar ? !ReadPersonalizeFlag(TaskbarUsesLightThemeValue) : isDark;

        if (_isApplied && isDark == IsDark && isBarDark == IsBarDark)
        {
            return;
        }

        var resources = Application.Current.Resources;
        resources.MergedDictionaries[PaletteSlot] = isDark ? DarkPalette : LightPalette;

        var barPalette = isBarDark ? DarkPalette : LightPalette;
        foreach (var (barKey, paletteKey) in BarBrushes)
        {
            resources[barKey] = barPalette[paletteKey];
        }

        IsDark = isDark;
        IsBarDark = isBarDark;
        _isApplied = true;

        foreach (Window window in Application.Current.Windows)
        {
            ApplyTitleBar(window);
        }

        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Matches a window's title bar to the theme. Call once its handle exists (SourceInitialized).</summary>
    public static void ApplyTitleBar(Window window)
    {
        if (window.WindowStyle == WindowStyle.None)
        {
            return;
        }

        NativeWindowHelper.SetDarkTitleBar(new WindowInteropHelper(window).Handle, IsDark);
    }

    private static ResourceDictionary LoadPalette(string name) =>
        new() { Source = new Uri($"pack://application:,,,/Themes/Palette.{name}.xaml", UriKind.Absolute) };

    /// <summary>Windows' own default is light, so a missing value counts as light.</summary>
    private static bool ReadPersonalizeFlag(string valueName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
            return key?.GetValue(valueName) is not int value || value != 0;
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
