using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Services;

namespace NotchWin.Tests;

public class MediaServiceTests
{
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
