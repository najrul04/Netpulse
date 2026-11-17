using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Services;

namespace NetSpeedMeter.Views;

/// <summary>
/// The app's main window. Code-behind holds window chrome only: placement, the themed title bar, and telling
/// a user's close (which only closes this window) apart from a close request sent from outside.
/// </summary>
public partial class MainWindow : Window
{
    private const int SystemCommandMessage = 0x0112;
    private const int SystemCommandMask = 0xFFF0;
    private const int CloseSystemCommand = 0xF060;
    private const double WorkAreaMargin = 24d;
    private static readonly Uri AppIconUri = new("pack://application:,,,/Assets/app.ico", UriKind.Absolute);

    private bool _isUserClosing;
    private bool _isClosingForShutdown;

    public MainWindow()
    {
        InitializeComponent();
        Title = AppPaths.ApplicationName;
        HeaderIcon.Source = LoadLargestIconFrame();
        SourceInitialized += OnSourceInitialized;
    }

    /// <summary>
    /// Raised when something outside the app (the installer, taskkill, End task) asks this window to close.
    /// The window stays open; the owner quits the whole app instead.
    /// </summary>
    public event EventHandler? CloseRequestedFromOutside;

    /// <summary>Size and position when the window closed, so reopening it puts it back in the same place.</summary>
    public Rect? LastBounds { get; private set; }

    /// <summary>Puts the window where it last was, or centred on the primary monitor's work area the first time.</summary>
    public void PlaceOnScreen(Rect? previousBounds)
    {
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        if (previousBounds is { IsEmpty: false } bounds && virtualScreen.IntersectsWith(bounds))
        {
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
            return;
        }

        var workArea = SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(Width, workArea.Width - WorkAreaMargin));
        Height = Math.Max(MinHeight, Math.Min(Height, workArea.Height - WorkAreaMargin));
        Left = workArea.Left + ((workArea.Width - Width) / 2d);
        Top = workArea.Top + ((workArea.Height - Height) / 2d);
    }

    public void ShowAndActivate()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    /// <summary>Closes the window while the app shuts down; no close request is passed on.</summary>
    public void CloseForShutdown()
    {
        _isClosingForShutdown = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var isUserClosing = _isUserClosing;
        _isUserClosing = false;

        if (!isUserClosing && !_isClosingForShutdown)
        {
            e.Cancel = true;
            CloseRequestedFromOutside?.Invoke(this, EventArgs.Empty);
        }

        base.OnClosing(e);
        if (!e.Cancel)
        {
            LastBounds = RestoreBounds;
        }
    }

    /// <summary>The largest frame stays sharp when scaled down; WPF would otherwise pick the 16-pixel one.</summary>
    private static BitmapFrame LoadLargestIconFrame()
    {
        var decoder = BitmapDecoder.Create(AppIconUri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return decoder.Frames.MaxBy(frame => frame.PixelWidth) ?? decoder.Frames[0];
    }

    private void OnSourceInitialized(object? sender, EventArgs eventArgs)
    {
        var handle = new WindowInteropHelper(this).Handle;
        ThemeService.ApplyTitleBar(this);
        HwndSource.FromHwnd(handle)?.AddHook(WindowMessageHook);
    }

    /// <summary>
    /// The close button, Alt+F4 and the taskbar's "Close window" all arrive as the SC_CLOSE system command
    /// before WM_CLOSE. A bare WM_CLOSE posted by another program does not, which is how the two are told apart.
    /// </summary>
    private IntPtr WindowMessageHook(IntPtr windowHandle, int message, IntPtr wordParameter, IntPtr longParameter, ref bool handled)
    {
        if (message == SystemCommandMessage && (wordParameter.ToInt64() & SystemCommandMask) == CloseSystemCommand)
        {
            _isUserClosing = true;
        }

        return IntPtr.Zero;
    }
}
