using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace DiscoClipper.Tests;

public class ExportTests(ITestOutputHelper log)
{
    [Theory]
    [InlineData(19, 120, true)]
    [InlineData(1, 120, true)]
    [InlineData(1, 12, false)]
    [InlineData(19, 1, false)]
    public async Task ExportsWholeClipWithinBudget(int mb, int seconds, bool audio)
    {
        var ffmpeg = Ffmpeg.Locate() ?? throw new FileNotFoundException("Tests need ffmpeg.exe on PATH.");
        var ffprobe = Path.Combine(Path.GetDirectoryName(ffmpeg)!, "ffprobe.exe");
        var work = Directory.CreateTempSubdirectory("Clipper test ").FullName;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(6));
            var token = timeout.Token;
            var options = new AppSettings { TargetMb = mb, Folder = Path.Combine(work, "Saved clips"), SystemAudio = audio };
            await Ffmpeg.RunAsync(ffmpeg, work, ["-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30",
                "-t", seconds.ToString(), "-c:v", "libx264", "-crf", "15", "-preset", "ultrafast", "capture.mp4"], token);
            if (audio)
                await Ffmpeg.RunAsync(ffmpeg, work, ["-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000",
                    "-t", (seconds - 1).ToString(), "audio.wav"], token);

            var result = await VideoExport.SaveAsync(ffmpeg, work, options, new(1280, 720), seconds * Recorder.Fps,
                new Progress<int>(), token);
            long bytes = new FileInfo(result).Length;
            Assert.InRange(bytes, 1000, mb * 1_000_000L);
            using var probe = Process.Start(new ProcessStartInfo(ffprobe)
            {
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                ArgumentList = { "-v", "error", "-show_entries", "stream=codec_name,duration,width,height,pix_fmt",
                    "-of", "json", result }
            })!;
            using var data = JsonDocument.Parse(await probe.StandardOutput.ReadToEndAsync(token));
            await probe.WaitForExitAsync(token);
            Assert.Equal(0, probe.ExitCode);
            var streams = data.RootElement.GetProperty("streams");
            log.WriteLine($"{bytes:N0} bytes at {mb} MB cap. {streams}");
            Assert.Equal(audio ? 2 : 1, streams.GetArrayLength());
            Assert.Equal("h264", streams[0].GetProperty("codec_name").GetString());
            Assert.Equal("yuv420p", streams[0].GetProperty("pix_fmt").GetString());
            if (audio) Assert.Equal("aac", streams[1].GetProperty("codec_name").GetString());
            foreach (var stream in streams.EnumerateArray())
            {
                var duration = double.Parse(stream.GetProperty("duration").GetString()!, CultureInfo.InvariantCulture);
                Assert.InRange(duration, seconds - 0.1, seconds + 0.1);
            }
        }
        finally { Directory.Delete(work, recursive: true); }
    }

    [Fact]
    public async Task GracefulStopFlushesTheFile()
    {
        var work = Directory.CreateTempSubdirectory("Clipper test ").FullName;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var stop = new CancellationTokenSource();
            int frames = 0;
            await Ffmpeg.RunAsync(Ffmpeg.Locate()!, work, ["-re", "-f", "lavfi", "-i",
                "testsrc2=size=640x480:rate=30", "-t", "8", "-c:v", "libx264", "-tune", "zerolatency",
                "-preset", "ultrafast", "capture.mp4"], timeout.Token, (key, value) =>
                {
                    if (key != "frame") return;
                    frames = (int)value;
                    if (frames >= 20) stop.Cancel();
                }, stop.Token);
            Assert.InRange(frames, 20, 180);
            Assert.True(new FileInfo(Path.Combine(work, "capture.mp4")).Length > 0);
        }
        finally { Directory.Delete(work, recursive: true); }
    }
}
