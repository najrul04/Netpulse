using NetSpeedMeter.Models;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace NetSpeedMeter.Services;

public sealed class TrayIconService : IDisposable
{
    private const int MaximumTooltipLength = 127;
    private const string ShowOverlayText = "Show bar";
    private const string HideOverlayText = "Hide bar";
    private const string AdminHintText = "Run as administrator to see temperatures";

    private readonly Func<TrayMenuState> _menuStateProvider;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _toggleOverlayItem;
    private readonly Forms.ToolStripMenuItem _lockPositionItem;
    private readonly Forms.ToolStripMenuItem _clickThroughItem;
    private readonly Forms.ToolStripMenuItem _startWithWindowsItem;
    private string _currentTooltip = string.Empty;

    public TrayIconService(Func<TrayMenuState> menuStateProvider, bool isElevated, Drawing.Icon icon)
    {
        _menuStateProvider = menuStateProvider;

        // Bold marks the default item, the one a left-click on the icon performs.
        var openItem = CreateItem($"Open {Helpers.AppPaths.ApplicationName}", () => OpenRequested?.Invoke(this, EventArgs.Empty));
        openItem.Font = new Drawing.Font(openItem.Font, Drawing.FontStyle.Bold);

        _toggleOverlayItem = CreateItem(ShowOverlayText, () => ToggleOverlayRequested?.Invoke(this, EventArgs.Empty));
        _lockPositionItem = CreateItem("Lock position", () => LockPositionToggled?.Invoke(this, EventArgs.Empty));
        _clickThroughItem = CreateItem("Click-through", () => ClickThroughToggled?.Invoke(this, EventArgs.Empty));
        _startWithWindowsItem = CreateItem("Start with Windows", () => StartWithWindowsToggled?.Invoke(this, EventArgs.Empty));

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add(openItem);
        _menu.Items.Add(_toggleOverlayItem);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(_lockPositionItem);
        _menu.Items.Add(_clickThroughItem);
        _menu.Items.Add(_startWithWindowsItem);
        _menu.Items.Add(new Forms.ToolStripSeparator());

        if (!isElevated)
        {
            _menu.Items.Add(new Forms.ToolStripMenuItem(AdminHintText) { Enabled = false });
            _menu.Items.Add(CreateItem("Restart as administrator", () => RestartAsAdministratorRequested?.Invoke(this, EventArgs.Empty)));
            _menu.Items.Add(new Forms.ToolStripSeparator());
        }

        _menu.Items.Add(CreateItem("Settings...", () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        _menu.Items.Add(CreateItem("Exit", () => ExitRequested?.Invoke(this, EventArgs.Empty)));
        _menu.Opening += (_, _) => RefreshMenuState();

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = AppNameForTooltip,
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += OnNotifyIconMouseClick;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ToggleOverlayRequested;

    public event EventHandler? LockPositionToggled;

    public event EventHandler? ClickThroughToggled;

    public event EventHandler? StartWithWindowsToggled;

    public event EventHandler? RestartAsAdministratorRequested;

    public event EventHandler? SettingsRequested;

    public event EventHandler? ExitRequested;

    private static string AppNameForTooltip => Helpers.AppPaths.ApplicationName;

    public void UpdateTooltip(string tooltip)
    {
        var labelled = Helpers.AppPaths.TooltipChannelPrefix + tooltip;
        var limited = labelled.Length <= MaximumTooltipLength ? labelled : labelled[..MaximumTooltipLength];
        if (string.Equals(limited, _currentTooltip, StringComparison.Ordinal))
        {
            return;
        }

        _currentTooltip = limited;
        _notifyIcon.Text = limited;
    }

    /// <summary>Redraws the right-click menu in the dark or light colours.</summary>
    public void ApplyTheme(bool isDark)
    {
        var renderer = new TrayMenuRenderer(isDark);
        _menu.Renderer = renderer;
        _menu.BackColor = renderer.BackgroundColor;
        _menu.ForeColor = renderer.TextColor;
    }

    public void ShowMenuAtCursor()
    {
        RefreshMenuState();
        _menu.Show(Forms.Cursor.Position);
    }

    public void Dispose()
    {
        _notifyIcon.MouseClick -= OnNotifyIconMouseClick;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }

    private static Forms.ToolStripMenuItem CreateItem(string text, Action onClick)
    {
        var item = new Forms.ToolStripMenuItem(text);
        item.Click += (_, _) => onClick();
        return item;
    }

    private void RefreshMenuState()
    {
        var state = _menuStateProvider();
        _toggleOverlayItem.Text = state.IsOverlayVisible ? HideOverlayText : ShowOverlayText;
        _lockPositionItem.Checked = state.IsPositionLocked;
        _clickThroughItem.Checked = state.IsClickThrough;
        _startWithWindowsItem.Checked = state.IsStartWithWindowsEnabled;
    }

    private void OnNotifyIconMouseClick(object? sender, Forms.MouseEventArgs eventArgs)
    {
        if (eventArgs.Button == Forms.MouseButtons.Left)
        {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
