using System.Diagnostics;
using NAudio.Wave;

namespace DiscoClipper;

// WASAPI loopback has no microphone input. Some endpoints emit no packets during silence.
internal sealed class DesktopAudio : IDisposable
{
    private readonly WasapiLoopbackCapture capture;
    private readonly WaveFileWriter writer;
    private readonly Stopwatch clock = new();
    private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DesktopAudio(string file)
    {
        capture = new WasapiLoopbackCapture();
        try { writer = new WaveFileWriter(file, capture.WaveFormat); }
        catch { capture.Dispose(); throw; }
        capture.DataAvailable += WriteSamples;
        capture.RecordingStopped += (_, e) =>
        {
            if (e.Exception != null) stopped.TrySetException(e.Exception);
            else stopped.TrySetResult();
        };
    }

    public void Start()
    {
        clock.Start();
        capture.StartRecording();
    }

    public async Task StopAsync()
    {
        capture.StopRecording();
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
        PadTo(clock.Elapsed.TotalSeconds);
    }

    private void WriteSamples(object? sender, WaveInEventArgs e)
    {
        var rate = writer.WaveFormat.AverageBytesPerSecond;
        double packetStart = clock.Elapsed.TotalSeconds - (double)e.BytesRecorded / rate;
        if (packetStart - (double)writer.Length / rate > 0.15)
            PadTo(packetStart);
        writer.Write(e.Buffer, 0, e.BytesRecorded);
    }

    private void PadTo(double seconds)
    {
        var format = writer.WaveFormat;
        long bytes = (long)(seconds * format.SampleRate) * format.BlockAlign - writer.Length;
        if (bytes <= 0) return;
        byte[] zeros = new byte[8192 * format.BlockAlign];
        while (bytes > 0)
        {
            int count = (int)Math.Min(bytes, zeros.Length);
            writer.Write(zeros, 0, count);
            bytes -= count;
        }
    }

    public void Dispose()
    {
        capture.Dispose();
        writer.Dispose();
    }
}
