using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NotchWin.Tests;

public class CoverColorTests
{
    private const int Size = 64;

    private static BitmapSource Cover(Func<int, int, Color> pixel)
    {
        var data = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var c = pixel(x, y);
                int i = (y * Size + x) * 4;
                (data[i], data[i + 1], data[i + 2], data[i + 3]) = (c.B, c.G, c.R, c.A);
            }
        return BitmapSource.Create(Size, Size, 96, 96, PixelFormats.Bgra32, null, data, Size * 4);
    }

    [Fact]
    public void Takes_the_color_that_stands_out()
    {
        // A small orange sun over a large, dull blue
        var c = CoverColor.From(Cover((x, y) => x is > 20 and < 44 && y is > 20 and < 44 ? Color.FromRgb(255, 140, 20) : Color.FromRgb(70, 75, 90)));

        Assert.NotNull(c);
        Assert.True(c.Value.R > c.Value.G && c.Value.G > c.Value.B, c.ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(255)]
    public void Covers_without_a_color_have_none(byte grey) =>
        Assert.Null(CoverColor.From(Cover((x, _) => x % 2 == 0 ? Color.FromRgb(grey, grey, grey) : Colors.Black)));

    [Fact]
    public void Transparent_pixels_do_not_count() => Assert.Null(CoverColor.From(Cover((_, _) => Color.FromArgb(0, 255, 0, 0))));

    [Theory]
    [InlineData(0, 0, 60)]
    [InlineData(40, 0, 50)]
    [InlineData(0, 30, 0)]
    public void Dark_covers_still_give_a_light_that_shows_on_black(byte r, byte g, byte b)
    {
        var c = CoverColor.From(Cover((_, _) => Color.FromRgb(r, g, b)))!.Value;

        Assert.True(CoverColor.Luma(c.R / 255.0, c.G / 255.0, c.B / 255.0) >= 0.54, c.ToString());
    }
}
