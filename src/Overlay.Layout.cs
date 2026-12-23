using static DiscoClipper.FrameGeometry;

namespace DiscoClipper;

internal sealed partial class Overlay
{
    private DragEdge drag;
    private Point anchor;
    private Rectangle startingArea;
    private Font labelFont = null!, iconFont = null!, timerFont = null!;
    private bool Compact => Width < Px(384);

    private void ApplyFonts()
    {
        ReleaseFonts();
        labelFont = Theme.Font(Px(13), "Segoe UI Semibold");
        iconFont = Theme.Font(Px(15), "Segoe MDL2 Assets");
        timerFont = Theme.Font(Px(14), "Consolas");
        record.Font = labelFont;
        folder.Font = audio.Font = gear.Font = close.Font = iconFont;
    }

    private void ReleaseFonts()
    {
        labelFont?.Dispose();
        iconFont?.Dispose();
        timerFont?.Dispose();
    }

    private void RefreshBar()
    {
        bool ready = phase == Phase.Ready;
        bool active = phase == Phase.Recording;
        record.Recording = active;
        record.Enabled = ready || active;
        record.AccessibleName = active ? "Stop recording" : "Record";
        record.Text = Compact ? "" : phase switch
        {
            Phase.Recording => "Stop",
            Phase.Installing => "Setup",
            Phase.Encoding or Phase.Stopping => "Saving",
            _ => "Record"
        };
        record.Invalidate();
        folder.Enabled = gear.Enabled = audio.Enabled = ready;
        audio.Text = settings.SystemAudio ? "\uE767" : "\uE74F";
        tips.SetToolTip(audio, settings.SystemAudio ? "System audio on" : "System audio off");
        tips.SetToolTip(record, registered ? $"{record.AccessibleName}  ({Hotkey.Format(settings.Shortcut)})" :
            "Shortcut unavailable. Choose another in Settings.");
        tips.SetToolTip(close, ready ? "Close" : phase == Phase.Installing ? "Cancel and close" : "Save and close");
        LayoutButtons();
        Invalidate(new Rectangle(0, 0, Width, BarHeight));
    }

    private void LayoutButtons()
    {
        int pad = Px(4), step = Px(32), height = BarHeight - pad * 2;
        record.SetBounds(Px(19), pad, Px(Compact ? 31 : 82), height);
        close.SetBounds(Width - step, pad, step - pad, height);
        gear.SetBounds(close.Left - step, pad, step - pad, height);
        folder.SetBounds(gear.Left - step, pad, step - pad, height);
        audio.SetBounds(folder.Left - step, pad, step - pad, height);
        audio.Visible = Width >= Px(308);
        folder.Visible = Width >= Px(254);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var bar = new SolidBrush(Theme.Ink);
        g.FillRectangle(bar, 0, 0, Width, BarHeight);
        using var dots = new SolidBrush(Theme.Muted);
        for (int i = 0; i < 6; i++)
            g.FillEllipse(dots, Px(6 + i % 2 * 5), Px(10 + i / 2 * 5), Px(2), Px(2));

        int right = (audio.Visible ? audio : folder.Visible ? folder : gear).Left;
        int left = record.Right + Px(10);
        var rect = new Rectangle(left, 0, right - left, BarHeight);
        if (phase is Phase.Encoding or Phase.Installing or Phase.Stopping)
        {
            var text = phase switch
            {
                Phase.Stopping => "Saving…",
                Phase.Installing => $"FFmpeg  {percent}%",
                _ => $"{percent}%"
            };
            Theme.Text(g, text, labelFont, Theme.Yellow, rect, TextFormatFlags.Left);
            int start = left + Px(52);
            if (phase == Phase.Encoding && right - start > Px(70))
            {
                int width = right - start - Px(16);
                using var rail = new SolidBrush(Theme.Panel);
                using var progress = new SolidBrush(Theme.Yellow);
                g.FillRectangle(rail, start, Px(15), width, Px(3));
                g.FillRectangle(progress, start, Px(15), width * percent / 100, Px(3));
            }
            return;
        }
        bool showNotice = phase == Phase.Ready && notice != null;
        if (showNotice && Width < Px(500))
        {
            Theme.Text(g, rect.Width > Px(130) ? notice! : notice!.Split(' ')[0],
                labelFont, Theme.Green, rect, TextFormatFlags.Left);
            return;
        }
        var time = TimeSpan.FromSeconds(Math.Min(Recorder.Seconds, elapsed.Elapsed.TotalSeconds));
        Theme.Text(g, time.ToString(@"mm\:ss"), timerFont, Theme.White, rect, TextFormatFlags.Left);
        left += Px(44);
        if (!Compact)
        {
            Theme.Text(g, "/ 02:00", timerFont, Theme.Muted, new Rectangle(left, 0, Px(70), BarHeight), TextFormatFlags.Left);
            left += Px(65);
        }
        int space = right - left;
        if (space > Px(90))
        {
            string dimensions = $"{Area.Width} × {Area.Height}";
            string caption = showNotice ? notice! : dimensions +
                (space > Px(165) ? $"   ·   {settings.TargetMb} MB" : "");
            Theme.Text(g, caption, labelFont, showNotice ? Theme.Green : Theme.Muted,
                new Rectangle(left, 0, space, BarHeight));
        }
    }

    // Only the toolbar and the four yellow strips are part of the window. Mouse input
    // and screen pixels in the opening belong directly to the underlying applications.
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width <= Border * 2 || Height <= BarHeight + Border * 2) return;
        var shape = new Region(ClientRectangle);
        shape.Exclude(Interior(ClientRectangle, BarHeight));
        Region = shape;
        if (labelFont != null) RefreshBar();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        var previous = Interior(Bounds, (int)Math.Round(e.DeviceDpiOld * 32 / 96.0));
        base.OnDpiChanged(e);
        ApplyFonts();
        e.Cancel = true;
        SetArea(previous);
        drag = DragEdge.None;
        Capture = false;
        RefreshBar();
    }

    private Size MinimumArea => new((Px(192) + 1) & ~1, 48);

    private Rectangle AvailableArea
    {
        get
        {
            var screen = SystemInformation.VirtualScreen;
            return Interior(screen, BarHeight);
        }
    }

    private void SetArea(Rectangle desired)
    {
        Rectangle area = Fit(desired, AvailableArea, MinimumArea);
        if (!Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(Surround(area, BarHeight) with { Height = BarHeight })))
            area = Fit(area, Interior(Screen.PrimaryScreen!.Bounds, BarHeight), MinimumArea);
        Bounds = Surround(area, BarHeight);
    }

    private DragEdge Hit(Point p)
    {
        if (phase != Phase.Ready) return DragEdge.None;
        bool top = p.Y < Px(3) || p.Y >= BarHeight && p.Y < BarHeight + Border;
        bool bottom = p.Y >= Height - Border;
        bool left = p.X < Border, right = p.X >= Width - Border;
        if (!(left || right || top || bottom)) return DragEdge.Move;

        int grip = Px(14);
        var x = p.X < grip ? DragEdge.Left : p.X >= Width - grip ? DragEdge.Right : DragEdge.None;
        var y = p.Y < BarHeight + grip ? DragEdge.Top :
            p.Y >= Height - grip ? DragEdge.Bottom : DragEdge.None;
        return x | y;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || phase != Phase.Ready) return;
        drag = Hit(e.Location);
        startingArea = Area;
        anchor = Cursor.Position;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag == DragEdge.None)
        {
            Cursor = Hit(e.Location) switch
            {
                DragEdge.Move => Cursors.SizeAll,
                DragEdge.Left or DragEdge.Right => Cursors.SizeWE,
                DragEdge.Top or DragEdge.Bottom => Cursors.SizeNS,
                (DragEdge.Left | DragEdge.Top) or (DragEdge.Right | DragEdge.Bottom) => Cursors.SizeNWSE,
                (DragEdge.Right | DragEdge.Top) or (DragEdge.Left | DragEdge.Bottom) => Cursors.SizeNESW,
                _ => Cursors.Default
            };
            return;
        }
        var delta = Cursor.Position - (Size)anchor;
        SetArea(FrameGeometry.Drag(startingArea, drag, delta, AvailableArea, MinimumArea));
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture) drag = DragEdge.None;
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
        drag = DragEdge.None;
    }
}
