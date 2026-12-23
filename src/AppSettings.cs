using System.Text.Json;

namespace DiscoClipper;

internal sealed record AppSettings
{
    public const int MinMb = 1;
    public const int MaxMb = 500;
    public const Keys DefaultShortcut = Keys.Control | Keys.Shift | Keys.F9;

    public int TargetMb { get; init; } = 19;
    public Keys Shortcut { get; init; } = DefaultShortcut;
    public bool IncludeCursor { get; init; } = true;
    public bool SystemAudio { get; init; }
    public string Folder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos, Environment.SpecialFolderOption.DoNotVerify),
        "Disco Clipper");
    public Rectangle? LastArea { get; init; }

    public static string Home => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiscoClipper");
    private static string FileName => Path.Combine(Home, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FileName) && JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FileName)) is { } s)
            {
                return s with
                {
                    TargetMb = Math.Clamp(s.TargetMb, MinMb, MaxMb),
                    Folder = !string.IsNullOrWhiteSpace(s.Folder) && Path.IsPathFullyQualified(s.Folder)
                        ? s.Folder : new AppSettings().Folder,
                    Shortcut = Hotkey.IsValid(s.Shortcut) ? s.Shortcut : DefaultShortcut
                };
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Home);
        var temp = FileName + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, FileName, overwrite: true);
    }
}
