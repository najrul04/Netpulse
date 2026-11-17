using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Helpers;

/// <summary>
/// Turns a threshold level into a text colour from the active theme. Pass ConverterParameter=Bar for the bar,
/// whose colours suit what it sits on (the taskbar) rather than the app windows.
/// </summary>
[ValueConversion(typeof(ThresholdLevel), typeof(Brush))]
public sealed class ThresholdColorConverter : IValueConverter
{
    public const string BarParameter = "Bar";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isBar = string.Equals(parameter as string, BarParameter, StringComparison.Ordinal);
        var resourceKey = value switch
        {
            ThresholdLevel.Critical => isBar ? "BarCriticalBrush" : "CriticalTextBrush",
            ThresholdLevel.Warning => isBar ? "BarWarningBrush" : "WarningTextBrush",
            _ => isBar ? "BarTextBrush" : "NormalTextBrush",
        };

        return Application.Current?.TryFindResource(resourceKey) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
