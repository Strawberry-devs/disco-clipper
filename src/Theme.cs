using System.Drawing.Drawing2D;

namespace DiscoClipper;

internal static class Theme
{
    public static readonly Color Ink = Color.FromArgb(24, 26, 31);
    public static readonly Color Panel = Color.FromArgb(44, 47, 55);
    public static readonly Color Hover = Color.FromArgb(61, 65, 75);
    public static readonly Color White = Color.FromArgb(247, 248, 250);
    public static readonly Color Muted = Color.FromArgb(171, 178, 191);
    public static readonly Color Yellow = Color.FromArgb(255, 222, 36);
    public static readonly Color Red = Color.FromArgb(255, 87, 94);
    public static readonly Color Green = Color.FromArgb(120, 229, 174);

    public static Font Font(int pixels, string face = "Segoe UI") => new(face, pixels, FontStyle.Regular, GraphicsUnit.Pixel);

    public static void Text(Graphics g, string text, Font font, Color color, Rectangle rect,
        TextFormatFlags align = TextFormatFlags.HorizontalCenter)
    {
        TextRenderer.DrawText(g, text, font, rect, color, align | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

internal class ToolButton : Button
{
    private bool hovered;
    internal bool Recording;
    internal bool IsRecordButton;
    internal Color HoverColor = Theme.Hover;
    internal Color Fill = Theme.Ink;
    internal Color TextColor = Theme.White;

    public ToolButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Ink;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color surface = hovered && Enabled ? HoverColor : Fill;
        using var fill = new SolidBrush(surface);
        int radius = Height / 4;
        var rect = ClientRectangle;
        g.FillRoundedRectangle(fill, rect, new Size(radius, radius));
        if (IsRecordButton)
        {
            int d = (int)Math.Round(Height * 0.43);
            int x = Text.Length == 0 ? (Width - d) / 2 : d;
            var dot = new Rectangle(x, (Height - d) / 2, d, d);
            using var brush = new SolidBrush(Enabled ? Theme.Red : Theme.Muted);
            if (Recording) g.FillRoundedRectangle(brush, dot, new Size(2, 2));
            else g.FillEllipse(brush, dot);
            rect.X += d + d / 2;
            rect.Width -= d + d / 2;
        }
        Theme.Text(g, Text, Font, Enabled ? TextColor : Theme.Muted, rect);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -2, -2));
    }
}
