using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;

namespace DiscoClipper;

internal static class Ffmpeg
{
    private const string Version = "8.0.1";
    private const string ZipUrl = $"https://github.com/GyanD/codexffmpeg/releases/download/{Version}/ffmpeg-{Version}-essentials_build.zip";
    private const string ZipHash = "E2AAEAA0FDBC397D4794828086424D4AAA2102CEF1FB6874F6FFD29C0B88B673";
    private static string CachedExe => Path.Combine(AppSettings.Home, "tools", Version, "ffmpeg.exe");

    public static string? Locate()
    {
        var adjacent = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(adjacent)) return adjacent;
        if (File.Exists(CachedExe)) return CachedExe;
        foreach (var part in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string dir = part.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(dir)) continue;
            var file = Path.Combine(dir, "ffmpeg.exe");
            if (File.Exists(file)) return file;
        }
        return null;
    }

    public static async Task InstallAsync(IProgress<int> progress, CancellationToken token)
    {
        string exe = CachedExe;
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        string staging = exe + ".tmp";
        try
        {
            using var http = new HttpClient();
            using var response = await http.GetAsync(ZipUrl, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            await using var zip = new FileStream(exe + ".zip", FileMode.Create, FileAccess.ReadWrite,
                FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            var buffer = new byte[81920];
            int previous = -1;
            int read;
            while ((read = await stream.ReadAsync(buffer, token)) > 0)
            {
                await zip.WriteAsync(buffer.AsMemory(0, read), token);
                int percent = (int)(zip.Position * 100 / Math.Max(1, response.Content.Headers.ContentLength ?? 106259850));
                if (percent != previous)
                {
                    previous = percent;
                    progress.Report(Math.Min(99, percent));
                }
            }

            zip.Position = 0;
            if (Convert.ToHexString(await SHA256.HashDataAsync(zip, token)) != ZipHash)
                throw new InvalidDataException("FFmpeg download failed verification. Please try again.");
            zip.Position = 0;
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
            var entry = archive.Entries.Single(e => e.FullName.EndsWith("/bin/ffmpeg.exe", StringComparison.Ordinal));
            await using (var input = entry.Open())
            await using (var output = File.Create(staging))
                await input.CopyToAsync(output, token);
            File.Move(staging, exe, overwrite: true);
        }
        finally { File.Delete(staging); }
    }

    // A normal stop sends q so FFmpeg flushes its encoder and writes a playable trailer.
    // Cancellation is reserved for discarding a job, including a stalled process.
    public static async Task RunAsync(string executable, string directory, IEnumerable<string> args,
        CancellationToken cancel, Action<string, long>? progress = null, CancellationToken stop = default)
    {
        cancel.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-nostats", "-y",
                     "-stats_period", "0.2", "-progress", "pipe:1" }.Concat(args))
            info.ArgumentList.Add(arg);

        using var process = Process.Start(info) ?? throw new IOException("Could not launch FFmpeg.");
        using var kill = cancel.Register(() =>
        {
            try { process.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        using var quit = stop.Register(() =>
        {
            try { process.StandardInput.WriteLine("q"); }
            catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
        });

        var errors = process.StandardError.ReadToEndAsync();
        while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            int split = line.IndexOf('=');
            if (progress != null && split > 0 &&
                long.TryParse(line.AsSpan(split + 1), CultureInfo.InvariantCulture, out long value))
                progress(line[..split], value);
        }

        await process.WaitForExitAsync().ConfigureAwait(false);
        var error = (await errors.ConfigureAwait(false)).Trim();
        cancel.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
            throw new IOException(error.Length == 0 ? $"FFmpeg exited with code {process.ExitCode}." :
                error[..Math.Min(error.Length, 1200)]);
    }
}
