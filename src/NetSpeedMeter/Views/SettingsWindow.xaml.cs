using System.Windows;
using System.Windows.Media;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Services;

namespace NetSpeedMeter.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        Title = $"{AppPaths.ApplicationName} settings";
        SourceInitialized += (_, _) => ThemeService.ApplyTitleBar(this);
    }

    /// <summary>Centres this window on the monitor that shows the reference window.</summary>
    public void CenterOnScreenOf(Window referenceWindow, IntPtr referenceWindowHandle)
    {
        var workAreaInPixels = NativeWindowHelper.GetWorkAreaInPixels(referenceWindowHandle);
        var dpi = VisualTreeHelper.GetDpi(referenceWindow);
        var left = workAreaInPixels.Left / dpi.DpiScaleX;
        var top = workAreaInPixels.Top / dpi.DpiScaleY;
        var width = workAreaInPixels.Width / dpi.DpiScaleX;
        var height = workAreaInPixels.Height / dpi.DpiScaleY;

        Height = Math.Min(Height, height);
        Left = left + ((width - Width) / 2d);
        Top = top + ((height - Height) / 2d);
    }

    private void OnCloseClick(object sender, RoutedEventArgs eventArgs) => Close();
}
