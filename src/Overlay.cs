using System.Diagnostics;
using static DiscoClipper.FrameGeometry;

namespace DiscoClipper;

internal sealed partial class Overlay : Form
{
    private enum Phase { Ready, Installing, Recording, Stopping, Encoding }
    private Phase phase;
    private AppSettings settings;
    private readonly ToolButton record = new() { IsRecordButton = true, Fill = Theme.Panel };
    private readonly ToolButton folder = new() { Text = "\uE838", AccessibleName = "Open recordings" };
    private readonly ToolButton audio = new() { AccessibleName = "Toggle system sound" };
    private readonly ToolButton gear = new() { Text = "\uE713", AccessibleName = "Settings" };
    private readonly ToolButton close = new()
    {
        Text = "\uE8BB", AccessibleName = "Close", HoverColor = Color.FromArgb(188, 50, 64)
    };
    private readonly ToolTip tips = new() { InitialDelay = 400, ShowAlways = true };
    private readonly System.Windows.Forms.Timer tick = new() { Interval = 100 };
    private readonly Stopwatch elapsed = new();
    private CancellationTokenSource? stop;
    private CancellationTokenSource? cancel;
    private int percent;
    private bool closing, modal, registered;
    private string? latest;
    private string? notice;
    private long noticeUntil;

    private int BarHeight => Px(32);
    internal Rectangle Area => Interior(Bounds, BarHeight);
    private int Px(int units) => (int)Math.Round(units * DeviceDpi / 96.0);

    public Overlay(AppSettings initial)
    {
        settings = initial;
        Text = "Disco Clipper";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Theme.Yellow;
        Controls.AddRange([record, audio, folder, gear, close]);
        record.Click += (_, _) => Toggle();
        close.Click += (_, _) => Close();
        gear.Click += (_, _) => Configure();
        folder.Click += (_, _) => ShowFolder();
        audio.Click += (_, _) => UpdateSettings(settings with { SystemAudio = !settings.SystemAudio });
        tips.SetToolTip(gear, "Settings");
        tips.SetToolTip(folder, "Show latest clip in folder");
        tick.Tick += (_, _) => OnTick();
        ApplyFonts();
        var working = Screen.FromPoint(Cursor.Position).WorkingArea;
        int w = Math.Min(960, working.Width * 2 / 3), h = Math.Min(540, working.Height * 2 / 3);
        var area = initial.LastArea ?? new Rectangle(working.X + (working.Width - w) / 2,
            working.Y + (working.Height - h) / 2, w, h);
        SetArea(area);
        RefreshBar();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        registered = Hotkey.Register(Handle, settings.Shortcut);
        if (!registered) Notify("Shortcut busy · open settings");
        RefreshBar();
        tick.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Hotkey.Message)
        {
            if (!modal && !closing && drag == DragEdge.None) Toggle();
            return;
        }
        base.WndProc(ref m);
    }

    private void OnTick()
    {
        if (notice != null && Environment.TickCount64 >= noticeUntil)
        {
            notice = null;
            RefreshBar();
        }
        if (phase != Phase.Recording) return;
        if (elapsed.Elapsed.TotalSeconds >= Recorder.Seconds) RequestStop();
        else Invalidate(new Rectangle(0, 0, Width, BarHeight));
    }

    private void RequestStop()
    {
        phase = Phase.Stopping;
        elapsed.Stop();
        stop?.Cancel();
        RefreshBar();
    }

    private async void Toggle()
    {
        if (phase == Phase.Recording)
        {
            RequestStop();
            return;
        }
        if (phase != Phase.Ready || modal || closing || drag != DragEdge.None) return;

        notice = null;
        stop = new();
        cancel = new();
        try
        {
            var executable = Ffmpeg.Locate();
            if (executable == null)
            {
                phase = Phase.Installing;
                if (MessageBox.Show(this, "Recording needs FFmpeg. Download and verify the Windows build from " +
                    "GyanD on GitHub (106 MB)?\n\nYou can also put ffmpeg.exe next to DiscoClipper.exe.",
                    "Set up FFmpeg", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                    return;
                percent = 0;
                RefreshBar();
                await Ffmpeg.InstallAsync(new Progress<int>(value =>
                {
                    if (phase == Phase.Installing) { percent = value; RefreshBar(); }
                }), cancel.Token);
                Notify("Ready · press Record");
                return;
            }

            phase = Phase.Recording;
            tips.Active = false;
            elapsed.Restart();
            RefreshBar();
            var progress = new Progress<int>(value =>
            {
                if (phase is Phase.Ready or Phase.Installing) return;
                phase = Phase.Encoding;
                elapsed.Stop();
                percent = value;
                RefreshBar();
            });
            latest = await Recorder.RecordAsync(executable, Area, settings, stop.Token, cancel.Token, progress);
            Notify($"Saved  ·  {new FileInfo(latest).Length / 1_000_000.0:0.00} MB");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex) { Error(ex.Message); }
        finally
        {
            elapsed.Reset();
            stop.Dispose();
            cancel.Dispose();
            stop = cancel = null;
            tips.Active = true;
            phase = Phase.Ready;
            RefreshBar();
            if (closing) Close();
        }
    }

    private void Configure()
    {
        if (phase != Phase.Ready) return;
        modal = true;
        if (registered) Hotkey.Unregister(Handle);
        registered = false;
        try
        {
            using var dialog = new SettingsDialog(settings, candidate =>
            {
                if (!Hotkey.Register(Handle, candidate.Shortcut)) return false;
                registered = true;
                UpdateSettings(candidate);
                return true;
            });
            dialog.ShowDialog(this);
        }
        finally
        {
            if (!registered) registered = Hotkey.Register(Handle, settings.Shortcut);
            if (!registered) Notify("Shortcut busy · open settings");
            modal = false;
            RefreshBar();
        }
    }

    private void UpdateSettings(AppSettings value)
    {
        if (settings.Folder != value.Folder) latest = null;
        settings = value with { LastArea = Area };
        try { settings.Save(); }
        catch (Exception ex) { Error("Unable to save settings.\n\n" + ex.Message); }
        RefreshBar();
    }

    private void ShowFolder()
    {
        try
        {
            Directory.CreateDirectory(settings.Folder);
            var info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
            if (File.Exists(latest)) info.Arguments = $"/select,\"{latest}\"";
            else info.ArgumentList.Add(settings.Folder);
            Process.Start(info)?.Dispose();
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private void Notify(string message)
    {
        notice = message;
        noticeUntil = Environment.TickCount64 + 6000;
        RefreshBar();
    }

    private void Error(string message)
    {
        bool wasModal = modal;
        modal = true;
        MessageBox.Show(this, message, "Disco Clipper", MessageBoxButtons.OK, MessageBoxIcon.Error);
        modal = wasModal;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        closing = true;
        if (phase != Phase.Ready && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (phase == Phase.Recording) RequestStop();
            if (phase == Phase.Installing) cancel?.Cancel();
            return;
        }
        if (registered) Hotkey.Unregister(Handle);
        UpdateSettings(settings);
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tick.Dispose();
            tips.Dispose();
            ReleaseFonts();
        }
        base.Dispose(disposing);
    }
}
