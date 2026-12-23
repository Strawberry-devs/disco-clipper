namespace DiscoClipper;

[Flags]
internal enum DragEdge { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8, Move = 16 }

internal static class FrameGeometry
{
    public const int Border = 4;

    public static Rectangle Interior(Rectangle window, int barHeight) => Rectangle.FromLTRB(
        window.Left + Border, window.Top + barHeight + Border, window.Right - Border, window.Bottom - Border);

    public static Rectangle Surround(Rectangle area, int barHeight) => Rectangle.FromLTRB(
        area.Left - Border, area.Top - barHeight - Border, area.Right + Border, area.Bottom + Border);

    public static Rectangle Fit(Rectangle area, Rectangle screen, Size minimum)
    {
        int width = Math.Clamp(area.Width, minimum.Width, screen.Width) & ~1;
        int height = Math.Clamp(area.Height, minimum.Height, screen.Height) & ~1;
        return new(Math.Clamp(area.X, screen.Left, screen.Right - width),
            Math.Clamp(area.Y, screen.Top, screen.Bottom - height), width, height);
    }

    public static Rectangle Drag(Rectangle start, DragEdge edge, Point delta, Rectangle screen, Size minimum)
    {
        if (edge == DragEdge.Move)
        {
            start.Offset(delta);
            return Fit(start, screen, minimum);
        }

        int left = start.Left, right = start.Right, top = start.Top, bottom = start.Bottom;
        if (edge.HasFlag(DragEdge.Left))
            left = right - (Math.Clamp(start.Width - delta.X, minimum.Width, right - screen.Left) & ~1);
        if (edge.HasFlag(DragEdge.Right))
            right = left + (Math.Clamp(start.Width + delta.X, minimum.Width, screen.Right - left) & ~1);
        if (edge.HasFlag(DragEdge.Top))
            top = bottom - (Math.Clamp(start.Height - delta.Y, minimum.Height, bottom - screen.Top) & ~1);
        if (edge.HasFlag(DragEdge.Bottom))
            bottom = top + (Math.Clamp(start.Height + delta.Y, minimum.Height, screen.Bottom - top) & ~1);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }
}
