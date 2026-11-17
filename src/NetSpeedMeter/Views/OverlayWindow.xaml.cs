using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using NetSpeedMeter.Helpers;

namespace NetSpeedMeter.Views;

/// <summary>Code-behind holds window chrome only: dragging, placement and native window styles.</summary>
public partial class OverlayWindow : Window
{
    private const double ScreenEdgeMargin = 12d;
    private const int DoubleClickCount = 2;

    private bool _isClickThrough;
    private bool _hasSavedPosition;
    private bool _isHiddenForFullscreenApp;

    public OverlayWindow()
    {
        InitializeComponent();
        // The installer finds the running copy by this title to close it before upgrading or uninstalling.
        Title = AppPaths.ApplicationName;
        SourceInitialized += OnSourceInitialized;
        // ContentRendered, not Loaded: only then has SizeToContent produced the real size.
        ContentRendered += (_, _) => PlaceOnScreen();
        SizeChanged += (_, _) => OnSizeChanged();
        LocationChanged += (_, _) => PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? PositionChanged;

    /// <summary>Raised on a double-click on the bar.</summary>
    public event EventHandler? MainWindowRequested;

    public event EventHandler? MenuRequested;

    public bool IsPositionLocked { get; set; }

    public bool IsDockedToTaskbar { get; private set; }

    public double TaskbarOffset { get; private set; }

    public IntPtr WindowHandle => new WindowInteropHelper(this).Handle;

    /// <summary>What the user chose: true while the bar is shown, including while it steps aside for a fullscreen app.</summary>
    public bool IsShownByUser => IsVisible || _isHiddenForFullscreenApp;

    public void RestorePosition(double? left, double? top)
    {
        if (left is { } savedLeft && top is { } savedTop)
        {
            Left = savedLeft;
            Top = savedTop;
            _hasSavedPosition = true;
        }
    }

    public void SetDocking(bool isDockedToTaskbar, double taskbarOffset)
    {
        var dockingChanged = isDockedToTaskbar != IsDockedToTaskbar;
        IsDockedToTaskbar = isDockedToTaskbar;
        TaskbarOffset = taskbarOffset;
        if (dockingChanged && IsLoaded)
        {
            PlaceOnScreen();
        }
    }

    public void SetClickThrough(bool isClickThrough)
    {
        _isClickThrough = isClickThrough;
        NativeWindowHelper.SetClickThrough(WindowHandle, isClickThrough);
    }

    /// <summary>Moves the bar back to the primary screen if it ended up on no monitor at all.</summary>
    public void EnsureOnScreen()
    {
        if (!IsLoaded)
        {
            return;
        }

        if (IsDockedToTaskbar)
        {
            DockToTaskbar();
        }
        else if (!NativeWindowHelper.IsOnAnyMonitor(WindowHandle))
        {
            MoveToDefaultPosition();
        }
    }

    public void ShowAndBringToFront()
    {
        _isHiddenForFullscreenApp = false;
        Show();
        EnsureOnScreen();
        NativeWindowHelper.ReassertTopmost(WindowHandle);
    }

    public void HideByUser()
    {
        _isHiddenForFullscreenApp = false;
        Hide();
    }

    /// <summary>
    /// Called once per sample while docked: stays above the taskbar, and steps aside while a
    /// fullscreen video or game is in front, as the taskbar itself does.
    /// </summary>
    public void KeepAboveTaskbar()
    {
        if (!IsDockedToTaskbar || !IsLoaded)
        {
            return;
        }

        var isFullscreenAppInFront = NativeWindowHelper.IsFullscreenAppInForeground(WindowHandle);
        if (isFullscreenAppInFront && IsVisible)
        {
            _isHiddenForFullscreenApp = true;
            Hide();
            return;
        }

        if (!isFullscreenAppInFront && _isHiddenForFullscreenApp)
        {
            _isHiddenForFullscreenApp = false;
            Show();
        }

        if (IsVisible)
        {
            NativeWindowHelper.ReassertTopmost(WindowHandle);
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs eventArgs)
    {
        NativeWindowHelper.ApplyOverlayStyles(WindowHandle);
        NativeWindowHelper.SetClickThrough(WindowHandle, _isClickThrough);
    }

    private void OnSizeChanged()
    {
        if (IsDockedToTaskbar)
        {
            DockToTaskbar();
        }
        else
        {
            KeepWithinWorkArea();
        }
    }

    private void PlaceOnScreen()
    {
        if (IsDockedToTaskbar)
        {
            DockToTaskbar();
        }
        else if (_hasSavedPosition)
        {
            EnsureOnScreen();
            KeepWithinWorkArea();
        }
        else
        {
            MoveToDefaultPosition();
        }
    }

    /// <summary>Centres the bar vertically on the taskbar, at the saved distance from its left end.</summary>
    private void DockToTaskbar()
    {
        if (!IsLoaded)
        {
            return;
        }

        if (GetTaskbarBounds() is not { } taskbar)
        {
            MoveToDefaultPosition();
            return;
        }

        var maximumOffset = Math.Max(0d, taskbar.Width - ActualWidth);
        TaskbarOffset = Math.Clamp(TaskbarOffset, 0d, maximumOffset);
        Left = taskbar.Left + TaskbarOffset;
        Top = taskbar.Top + ((taskbar.Height - ActualHeight) / 2d);
    }

    private Rect? GetTaskbarBounds()
    {
        if (NativeWindowHelper.GetTaskbarBoundsInPixels() is not { } pixels)
        {
            return null;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect(
            pixels.Left / dpi.DpiScaleX,
            pixels.Top / dpi.DpiScaleY,
            pixels.Width / dpi.DpiScaleX,
            pixels.Height / dpi.DpiScaleY);
    }

    private void MoveToDefaultPosition()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - ActualWidth - ScreenEdgeMargin;
        Top = workArea.Bottom - ActualHeight - ScreenEdgeMargin;
    }

    /// <summary>When the bar grows (layout, font or value change), pull it back so no part leaves its monitor.</summary>
    private void KeepWithinWorkArea()
    {
        if (!IsLoaded)
        {
            return;
        }

        var workAreaInPixels = NativeWindowHelper.GetWorkAreaInPixels(WindowHandle);
        var dpi = VisualTreeHelper.GetDpi(this);
        var right = workAreaInPixels.Right / dpi.DpiScaleX;
        var bottom = workAreaInPixels.Bottom / dpi.DpiScaleY;
        var left = workAreaInPixels.Left / dpi.DpiScaleX;
        var top = workAreaInPixels.Top / dpi.DpiScaleY;

        if (Left + ActualWidth > right)
        {
            Left = Math.Max(left, right - ActualWidth);
        }

        if (Top + ActualHeight > bottom)
        {
            Top = Math.Max(top, bottom - ActualHeight);
        }
    }

    private void OnPanelMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ClickCount == DoubleClickCount)
        {
            MainWindowRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (IsPositionLocked || eventArgs.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        DragMove();
        if (IsDockedToTaskbar && GetTaskbarBounds() is { } taskbar)
        {
            // Docked bars only travel sideways: keep the new horizontal spot and snap back onto the taskbar.
            TaskbarOffset = Left - taskbar.Left;
            DockToTaskbar();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPanelMouseRightButtonUp(object sender, MouseButtonEventArgs eventArgs)
    {
        eventArgs.Handled = true;
        MenuRequested?.Invoke(this, EventArgs.Empty);
    }
}
