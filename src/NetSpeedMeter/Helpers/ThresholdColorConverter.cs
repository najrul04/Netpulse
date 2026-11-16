using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Helpers;

[ValueConversion(typeof(ThresholdLevel), typeof(Brush))]
public sealed class ThresholdColorConverter : IValueConverter
{
    public static readonly Brush NormalBrush = CreateFrozenBrush(0xED, 0xED, 0xED);
    public static readonly Brush WarningBrush = CreateFrozenBrush(0xFF, 0xB0, 0x20);
    public static readonly Brush CriticalBrush = CreateFrozenBrush(0xFF, 0x4D, 0x4D);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value switch
        {
            ThresholdLevel.Critical => CriticalBrush,
            ThresholdLevel.Warning => WarningBrush,
            _ => NormalBrush,
        };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
