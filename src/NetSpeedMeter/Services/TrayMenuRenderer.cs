using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace NetSpeedMeter.Services;

/// <summary>Draws the tray icon's right-click menu in the app's dark or light colours instead of the classic grey.</summary>
internal sealed class TrayMenuRenderer : Forms.ToolStripProfessionalRenderer
{
    private readonly TrayMenuColors _colors;

    public TrayMenuRenderer(bool isDark)
        : this(isDark ? TrayMenuColors.Dark : TrayMenuColors.Light)
    {
    }

    private TrayMenuRenderer(TrayMenuColors colors)
        : base(new TrayMenuColorTable(colors))
    {
        _colors = colors;
        RoundedEdges = false;
    }

    public Drawing.Color BackgroundColor => _colors.Background;

    public Drawing.Color TextColor => _colors.Text;

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _colors.Text : _colors.DisabledText;
        base.OnRenderItemText(e);
    }

    /// <summary>The stock tick is a black bitmap that disappears on a dark menu, so it is drawn as a line instead.</summary>
    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e)
    {
        var bounds = e.ImageRectangle;
        var graphics = e.Graphics;
        var previousSmoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Drawing.Pen(_colors.Text, Math.Max(1.5f, bounds.Width / 9f));
        graphics.DrawLines(pen,
        [
            new Drawing.PointF(bounds.Left + (bounds.Width * 0.22f), bounds.Top + (bounds.Height * 0.52f)),
            new Drawing.PointF(bounds.Left + (bounds.Width * 0.42f), bounds.Top + (bounds.Height * 0.72f)),
            new Drawing.PointF(bounds.Left + (bounds.Width * 0.80f), bounds.Top + (bounds.Height * 0.30f)),
        ]);
        graphics.SmoothingMode = previousSmoothing;
    }

    private sealed record TrayMenuColors(
        Drawing.Color Background,
        Drawing.Color Hover,
        Drawing.Color Border,
        Drawing.Color Separator,
        Drawing.Color Text,
        Drawing.Color DisabledText)
    {
        public static readonly TrayMenuColors Dark = new(
            Drawing.Color.FromArgb(0x2B, 0x2B, 0x2E),
            Drawing.Color.FromArgb(0x3D, 0x3E, 0x43),
            Drawing.Color.FromArgb(0x48, 0x49, 0x4F),
            Drawing.Color.FromArgb(0x48, 0x49, 0x4F),
            Drawing.Color.FromArgb(0xED, 0xED, 0xED),
            Drawing.Color.FromArgb(0x8A, 0x8F, 0x97));

        public static readonly TrayMenuColors Light = new(
            Drawing.Color.FromArgb(0xFA, 0xFA, 0xFB),
            Drawing.Color.FromArgb(0xE6, 0xE8, 0xEC),
            Drawing.Color.FromArgb(0xC9, 0xCE, 0xD6),
            Drawing.Color.FromArgb(0xDD, 0xE0, 0xE5),
            Drawing.Color.FromArgb(0x1F, 0x23, 0x28),
            Drawing.Color.FromArgb(0x80, 0x86, 0x8F));
    }

    private sealed class TrayMenuColorTable : Forms.ProfessionalColorTable
    {
        private readonly TrayMenuColors _colors;

        public TrayMenuColorTable(TrayMenuColors colors)
        {
            _colors = colors;
            UseSystemColors = false;
        }

        public override Drawing.Color ToolStripDropDownBackground => _colors.Background;

        public override Drawing.Color ImageMarginGradientBegin => _colors.Background;

        public override Drawing.Color ImageMarginGradientMiddle => _colors.Background;

        public override Drawing.Color ImageMarginGradientEnd => _colors.Background;

        public override Drawing.Color MenuBorder => _colors.Border;

        public override Drawing.Color MenuItemBorder => _colors.Hover;

        public override Drawing.Color MenuItemSelected => _colors.Hover;

        public override Drawing.Color MenuItemSelectedGradientBegin => _colors.Hover;

        public override Drawing.Color MenuItemSelectedGradientEnd => _colors.Hover;

        public override Drawing.Color SeparatorDark => _colors.Separator;

        public override Drawing.Color SeparatorLight => _colors.Separator;
    }
}
