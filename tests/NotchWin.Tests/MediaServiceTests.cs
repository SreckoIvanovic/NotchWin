using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Services;

namespace NotchWin.Tests;

public class MediaServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Theory]
    [InlineData(1.0, 40)]  // reported 10 s ago at 30 s
    [InlineData(1.5, 45)]  // a podcast at one and a half speed
    [InlineData(0.0, 30)]  // paused
    public void The_position_moves_on_between_reports(double speed, double expected) =>
        Assert.Equal(S(expected), MediaService.PositionNow(S(30), S(200), Now - S(10), Now, speed));

    [Fact]
    public void The_position_never_passes_the_end() =>
        Assert.Equal(S(200), MediaService.PositionNow(S(195), S(200), Now - S(60), Now, 1));

    [Fact]
    public void A_player_that_never_says_when_is_taken_at_its_word()
    {
        // The time stays at its zero value in 1601; it used to put every song at its end
        Assert.Equal(S(30), MediaService.PositionNow(S(30), S(200), DateTimeOffset.FromFileTime(0), Now, 1));
        Assert.Equal(S(30), MediaService.PositionNow(S(30), S(200), Now + S(5), Now, 1)); // a clock that is ahead
    }

    [Theory]
    [InlineData(1200, 800, 600, 400)] // the shorter side counts, because a cover is cropped to a square
    [InlineData(800, 1200, 400, 600)]
    [InlineData(300, 300, 300, 300)]
    public void Large_covers_are_scaled_down_while_they_load(int width, int height, int expectedWidth, int expectedHeight)
    {
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, new byte[width * height * 3], width * 3)) } };
        using var stream = new MemoryStream();
        png.Save(stream);

        var image = ImageUtil.Decode(stream, maxPixels: 400);

        Assert.Equal((expectedWidth, expectedHeight), (image.PixelWidth, image.PixelHeight));
        Assert.True(image.IsFrozen);
    }
}
