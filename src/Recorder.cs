namespace DiscoClipper;

internal static class Recorder
{
    public const int Fps = 30;
    public const int Seconds = 120;

    public static async Task<string> RecordAsync(string ffmpeg, Rectangle area, AppSettings options,
        CancellationToken stop, CancellationToken cancel, IProgress<int> encoding)
    {
        Directory.CreateDirectory(options.Folder);
        var work = Directory.CreateTempSubdirectory("DiscoClipper-").FullName;
        bool keepSource = false;
        try
        {
            int frames = 0;
            using (var sound = options.SystemAudio ? new DesktopAudio(Path.Combine(work, "audio.wav")) : null)
            {
                sound?.Start();
                await Ffmpeg.RunAsync(ffmpeg, work,
                    ["-f", "gdigrab", "-framerate", Fps.ToString(), "-draw_mouse", options.IncludeCursor ? "1" : "0",
                     "-offset_x", area.X.ToString(), "-offset_y", area.Y.ToString(),
                     "-video_size", $"{area.Width}x{area.Height}", "-i", "desktop",
                     "-t", Seconds.ToString(), "-r", Fps.ToString(), "-fps_mode", "cfr",
                     "-c:v", "libx264", "-tune", "zerolatency", "-preset", "ultrafast", "-crf", "15",
                     "-pix_fmt", "yuv420p", "capture.mp4"],
                    cancel, (key, value) => { if (key == "frame") frames = (int)value; }, stop);
                keepSource = frames > 0;
                if (sound != null) await sound.StopAsync();
            }
            if (frames <= 0) throw new IOException("No frames were captured. Try a slightly longer recording.");
            encoding.Report(0);
            // File moves to slow drives must not block the overlay.
            var result = await Task.Run(() => VideoExport.SaveAsync(ffmpeg, work, options, area.Size, frames,
                encoding, cancel), cancel);
            keepSource = false;
            return result;
        }
        catch (Exception ex) when (keepSource && !cancel.IsCancellationRequested)
        {
            throw new IOException($"{ex.Message}\n\nYour original recording is available in\n{work}", ex);
        }
        finally
        {
            if (!keepSource || cancel.IsCancellationRequested)
            {
                try { Directory.Delete(work, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
