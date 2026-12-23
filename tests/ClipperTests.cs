using System.Text.Json;
using Xunit;
using static DiscoClipper.FrameGeometry;

namespace DiscoClipper.Tests;

public class ClipperTests
{
    [Fact]
    public void TheDefaultIsNineteenDecimalMegabytesAndTwoMinutes()
    {
        Assert.Equal(19, new AppSettings().TargetMb);
        Assert.Equal(120, Recorder.Seconds);
        Assert.False(new AppSettings().SystemAudio);
        Assert.True(Hotkey.IsValid(AppSettings.DefaultShortcut));
    }

    [Fact]
    public void SettingsRoundTrip()
    {
        var settings = new AppSettings { LastArea = new(-700, 64, 640, 480), TargetMb = 15, SystemAudio = true };
        Assert.Equal(settings, JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings)));
    }

    [Theory]
    [InlineData(Keys.A, false)]
    [InlineData(Keys.Shift | Keys.D1, false)]
    [InlineData(Keys.Control | Keys.Alt | Keys.K, true)]
    [InlineData(Keys.F8, true)]
    [InlineData(Keys.F12, false)]
    [InlineData(Keys.Alt | Keys.ControlKey, false)]
    public void ChecksShortcut(Keys keys, bool expected) => Assert.Equal(expected, Hotkey.IsValid(keys));

    [Fact]
    public void OpeningExcludesToolbarAndAllFourBorders()
    {
        var bounds = new Rectangle(-900, 0, 808, 640);
        Assert.Equal(new Rectangle(-896, 36, 800, 600), Interior(bounds, 32));
        Assert.Equal(bounds, Surround(Interior(bounds, 32), 32));
    }

    [Fact]
    public void ResizingKeepsTheOppositeCornerAndEvenDimensions()
    {
        var screen = new Rectangle(-1920, 36, 3840, 1040);
        Size min = new(192, 48);
        var start = new Rectangle(500, 300, 640, 480);
        var next = Drag(start, DragEdge.Left | DragEdge.Top, new(-33, 99), screen, min);
        Assert.Equal(start.Right, next.Right);
        Assert.Equal(start.Bottom, next.Bottom);
        Assert.Equal(0, next.Width % 2 + next.Height % 2);
        Assert.Equal(min, Drag(next, DragEdge.Bottom | DragEdge.Right, new(-6000, -6000), screen, min).Size);
        Assert.Equal(screen.Location, Drag(start, DragEdge.Move, new(-6000, -6000), screen, min).Location);
    }

    [Theory]
    [InlineData(1, 120, true)]
    [InlineData(19, 120, true)]
    [InlineData(20, 1, false)]
    [InlineData(500, 1, true)]
    public void BudgetsForAudioAndHeaders(int mb, int seconds, bool audio)
    {
        const int width = 1920, height = 1080;
        var plan = EncodingPlan.Create(mb * 1_000_000L, seconds, new(width, height), audio);
        Assert.InRange(plan.Size.Width, 2, width);
        Assert.InRange(plan.Size.Height, 2, height);
        Assert.Equal(0, plan.Size.Width % 2 + plan.Size.Height % 2);
        Assert.Equal(audio, plan.AudioKbps != 0);
        Assert.True((plan.VideoKbps + plan.AudioKbps) * seconds * 125L < mb * 1_000_000L);
    }
}
