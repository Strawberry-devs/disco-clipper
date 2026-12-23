using System.Globalization;

namespace DiscoClipper;

internal record struct EncodingPlan(int VideoKbps, int AudioKbps, Size Size, int Fps)
{
    public static EncodingPlan Create(long maxBytes, double seconds, Size input, bool audio, double factor = 1)
    {
        // Allow for MP4 headers, sample tables, interleaving and encoder variation.
        var kbps = (int)((maxBytes - 16_384) * 0.975 * 8 / seconds / 1000);
        int sound = audio ? Math.Clamp(kbps / 10, 32, 128) : 0;
        int video = Math.Clamp((int)((kbps - sound) * factor), 12, 80_000);

        // Allocate fewer pixels per frame at lower bitrates. Preserve small regions at native size.
        int fps = video >= 600 ? 30 : video >= 200 ? 20 : video >= 80 ? 15 : 10;
        double pixels = video * 1000.0 / (0.045 * fps);
        double scale = Math.Min(1, Math.Sqrt(pixels / ((double)input.Width * input.Height)));
        static int Even(double value) => Math.Max(2, (int)Math.Round(value / 2) * 2);
        return new(video, sound, new Size(Even(input.Width * scale), Even(input.Height * scale)), fps);
    }
}

internal static class VideoExport
{
    public static async Task<string> SaveAsync(string ffmpeg, string work, AppSettings options, Size size,
        int frames, IProgress<int> progress, CancellationToken token)
    {
        var seconds = (double)frames / Recorder.Fps;
        var limit = options.TargetMb * 1_000_000L;
        var source = Path.Combine(work, "capture.mp4");
        var output = Path.Combine(work, "ready.mp4");
        var plan = EncodingPlan.Create(limit, seconds, size, options.SystemAudio);
        var audioBytes = plan.AudioKbps * seconds * 125;
        var duration = seconds.ToString("0.######", CultureInfo.InvariantCulture);
        var inputs = new List<string> { "-i", "capture.mp4" };
        var audio = new List<string>();
        if (options.SystemAudio)
        {
            inputs.AddRange(["-i", "audio.wav"]);
            audio.AddRange(["-map", "1:a", "-af", "apad", "-c:a", "aac", "-b:a", $"{plan.AudioKbps}k",
                "-ar", "48000", "-ac", plan.AudioKbps < 64 ? "1" : "2"]);
        }

        // Short or still recordings often fit at capture quality. Avoid an extra lossy generation.
        if (new FileInfo(source).Length + audioBytes + 16_384 < limit)
        {
            await Ffmpeg.RunAsync(ffmpeg, work,
                [.. inputs, "-map", "0:v", "-c:v", "copy", .. audio, "-t", duration,
                 "-movflags", "+faststart", "ready.mp4"], token);
            if (Fits()) return Publish();
        }

        double factor = 1;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            plan = EncodingPlan.Create(limit, seconds, size, options.SystemAudio, factor);
            string filter = $"scale={plan.Size.Width}:{plan.Size.Height}:flags=lanczos,setsar=1";
            if (plan.Fps != Recorder.Fps) filter += $",fps={plan.Fps}";
            string[] video = ["-map", "0:v", "-vf", filter, "-c:v", "libx264", "-pix_fmt", "yuv420p",
                "-preset", "veryfast", "-b:v", $"{plan.VideoKbps}k", "-passlogfile", "stats", "-t", duration];

            progress.Report(0);
            await Ffmpeg.RunAsync(ffmpeg, work,
                ["-i", "capture.mp4", .. video, "-pass", "1", "-an", "-f", "null", "-"],
                token, (key, value) => Report(key, value, 0));
            await Ffmpeg.RunAsync(ffmpeg, work,
                [.. inputs, .. video, "-pass", "2", .. audio, "-movflags", "+faststart", "ready.mp4"],
                token, (key, value) => Report(key, value, 50));

            if (Fits()) return Publish();
            factor *= 0.94 * (limit - audioBytes) / (new FileInfo(output).Length - audioBytes);
        }

        throw new IOException("Could not fit the complete clip within the size limit. Try a larger target.");

        void Report(string key, long value, int offset)
        {
            if (key == "out_time_us")
                progress.Report(offset + Math.Clamp((int)(50 * value / (seconds * 1_000_000)), 0, 49));
        }

        bool Fits()
        {
            long length = new FileInfo(output).Length;
            return length > 0 && length <= limit;
        }

        string Publish()
        {
            token.ThrowIfCancellationRequested();
            Directory.CreateDirectory(options.Folder);
            var stem = $"Disco Clip {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
            int suffix = 0;
            string file;
            do
            {
                file = Path.Combine(options.Folder, stem + (suffix == 0 ? "" : $" ({suffix})") + ".mp4");
                suffix++;
            } while (File.Exists(file));
            File.Move(output, file);
            return file;
        }
    }
}
