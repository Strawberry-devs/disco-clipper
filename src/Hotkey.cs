using System.Runtime.InteropServices;

namespace DiscoClipper;

internal static class Hotkey
{
    public const int Message = 0x0312;
    private const int Id = 1;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    public static bool Register(IntPtr hwnd, Keys shortcut)
    {
        uint flags = 0x4000; // MOD_NOREPEAT
        if (shortcut.HasFlag(Keys.Alt)) flags |= 1;
        if (shortcut.HasFlag(Keys.Control)) flags |= 2;
        if (shortcut.HasFlag(Keys.Shift)) flags |= 4;
        return RegisterHotKey(hwnd, Id, flags, (uint)(shortcut & Keys.KeyCode));
    }

    public static void Unregister(IntPtr hwnd) => UnregisterHotKey(hwnd, Id);

    public static bool IsValid(Keys shortcut)
    {
        var key = shortcut & Keys.KeyCode;
        return key is >= Keys.F1 and <= Keys.F24 && key != Keys.F12 ||
            (shortcut & (Keys.Control | Keys.Alt)) != 0 &&
            key is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 or >= Keys.NumPad0 and <= Keys.NumPad9
                or Keys.Space or Keys.Insert or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown;
    }

    public static string Format(Keys shortcut)
    {
        var key = shortcut & Keys.KeyCode;
        var name = key is >= Keys.D0 and <= Keys.D9 ? (key - Keys.D0).ToString() : key.ToString();
        return (shortcut.HasFlag(Keys.Control) ? "Ctrl + " : "") +
               (shortcut.HasFlag(Keys.Alt) ? "Alt + " : "") +
               (shortcut.HasFlag(Keys.Shift) ? "Shift + " : "") + name;
    }
}
