namespace DiscoClipper;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Local\DiscoClipper", out bool first);
        if (!first)
        {
            MessageBox.Show("Disco Clipper is already running.", "Disco Clipper");
            return;
        }
        Application.Run(new Overlay(AppSettings.Load()));
    }
}
