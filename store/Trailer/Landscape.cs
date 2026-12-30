using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Controls;

namespace NotchWin.Trailer;

/// <summary>Mountains in the mist, one ridge behind the other: the wallpaper and the photos of the trailer.</summary>
/// <param name="Sky">Colors from the top down to the horizon.</param>
/// <param name="Mist">What lies between the ridges.</param>
/// <param name="Near">Color of the closest ridge.</param>
/// <param name="Horizon">Where the first ridge starts, as a part of the height.</param>
/// <param name="Rough">How high the ridges are, as a part of the height.</param>
internal sealed record Landscape(int[] Sky, int Mist, int Near, double Horizon, int Ridges, double Rough, double SunX, double SunY, double SunSize, int Sun, int Seed)
{
    public static readonly Landscape
        Wallpaper = new(new[] { 0x5468D4, 0x7F86EA, 0xC9A2DA, 0xFFC3AE }, 0xA58FDC, 0x12123F, 0.21, 7, 0.10, 0.74, 0.235, 0.022, 0xFFF1DC, 11),
        Dawn = new(new[] { 0x8FB9E8, 0xF3D2C1, 0xFFB98A }, 0xE9B7A6, 0x2B2F55, 0.42, 5, 0.17, 0.33, 0.38, 0.045, 0xFFF4DE, 5),
        Forest = new(new[] { 0xDDEDE4, 0xBFDCCB }, 0xBAD6C2, 0x0E3A2B, 0.25, 6, 0.16, 0.7, 0.2, 0.0, 0xFFFFFF, 21),
        Dunes = new(new[] { 0x3F7FC4, 0xA9D3EC }, 0xF7CB8B, 0x9A4B1E, 0.45, 4, 0.13, 0.78, 0.2, 0.05, 0xFFFBEF, 42),
        Night = new(new[] { 0x070B2A, 0x1B2A66, 0x4A5DA8 }, 0x4B5FA8, 0x060817, 0.45, 5, 0.18, 0.24, 0.2, 0.05, 0xF3F0DC, 63),
        Lake = new(new[] { 0x9ED7E8, 0xE4F4EE }, 0xA9DCDC, 0x0F4C63, 0.4, 5, 0.14, 0.6, 0.2, 0.0, 0xFFFFFF, 84);

    public BitmapSource Draw(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        var sky = Sky.Select(Rgb).ToArray();
        var (mist, near, sun) = (Rgb(Mist), Rgb(Near), Rgb(Sun));
        double pixel = 1.0 / height;
        Parallel.For(0, width, x =>
        {
            var random = new Random(x * 7919 + Seed);
            double u = (double)x / height; // so that a wide picture shows more instead of wider mountains
            var crests = new double[Ridges];
            for (int i = 0; i < Ridges; i++)
            {
                double depth = (i + 1.0) / Ridges;
                crests[i] = Horizon + (1.02 - Horizon) * Math.Pow(depth, 1.25) - Rough * (0.45 + depth) * Noise(u * (3.4 - 1.7 * depth), Seed + i * 17);
            }
            for (int y = 0; y < height; y++)
            {
                double v = (double)y / height;
                var c = Gradient(sky, Math.Min(1, v / (Horizon + 0.05)));
                double dx = u - SunX * width / height, dy = v - SunY, away = Math.Sqrt(dx * dx + dy * dy);
                c = Mix(c, sun, 0.55 * Math.Exp(-away * away / 0.035));
                if (SunSize > 0) c = Mix(c, sun, Math.Clamp((SunSize - away) / pixel + 0.5, 0, 1));
                for (int i = 0; i < Ridges; i++)
                {
                    double below = v - crests[i], cover = Math.Clamp(below / pixel + 0.5, 0, 1);
                    if (cover == 0) continue;
                    double depth = (i + 1.0) / Ridges;
                    var rock = Mix(mist, near, 0.16 + 0.84 * Math.Pow(depth, 0.72));
                    // Mist fills the valleys, and less of it the closer they are
                    rock = Mix(rock, mist, (1 - depth) * 0.75 * (1 - Math.Exp(-Math.Max(0, below) * 9)));
                    // The light comes from the side of the sun and catches the crests
                    rock = Mix(rock, sun, 0.20 * (1 - depth * 0.7) * Math.Exp(-Math.Max(0, below) * 46) * Math.Exp(-dx * dx / 0.5));
                    c = Mix(c, rock, cover);
                }
                int at = (y * width + x) * 4;
                double grain = (random.NextDouble() + random.NextDouble() - 1) * 1.6; // or the soft gradients would show steps
                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (Byte(c.B + grain), Byte(c.G + grain), Byte(c.R + grain), 255);
            }
        });
        var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
        picture.Freeze();
        return picture;
    }

    private static byte Byte(double v) => (byte)Math.Clamp(v + 0.5, 0, 255);

    private static (double R, double G, double B) Rgb(int color)
    {
        var c = Ink.Color(color);
        return (c.R, c.G, c.B);
    }

    private static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
        (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    private static (double R, double G, double B) Gradient((double R, double G, double B)[] colors, double t)
    {
        double at = t * (colors.Length - 1);
        int i = Math.Min((int)at, colors.Length - 2);
        return Mix(colors[i], colors[i + 1], at - i);
    }

    /// <summary>Hills from 0 to 1 with smaller hills on them.</summary>
    private static double Noise(double x, int seed)
    {
        double sum = 0, weight = 0;
        for (int octave = 0; octave < 6; octave++)
        {
            double w = Math.Pow(0.46, octave), at = x * Math.Pow(2.05, octave) + octave * 31.7;
            int i = (int)Math.Floor(at);
            double t = at - i, a = Hash(i, seed + octave), b = Hash(i + 1, seed + octave);
            sum += w * (a + (b - a) * t * t * (3 - 2 * t));
            weight += w;
        }
        return sum / weight;
    }

    private static double Hash(int i, int seed)
    {
        uint h = (uint)(i * 374761393 + seed * 668265263);
        h = (h ^ h >> 13) * 1274126177;
        return (h ^ h >> 16) / (double)uint.MaxValue;
    }
}
