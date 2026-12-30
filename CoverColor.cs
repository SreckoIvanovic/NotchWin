using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NotchWin;

/// <summary>Picks the light that an album cover throws into the notch: its most striking color, bright enough for black.</summary>
internal static class CoverColor
{
    private const int Side = 32, Hues = 12;

    /// <returns>Null for covers without a color of their own, such as black and white ones.</returns>
    public static Color? From(BitmapSource cover)
    {
        if (cover.PixelWidth < 1 || cover.PixelHeight < 1) return null;
        var small = new FormatConvertedBitmap(
            new TransformedBitmap(cover, new ScaleTransform((double)Side / cover.PixelWidth, (double)Side / cover.PixelHeight)),
            PixelFormats.Bgra32, null, 0);
        int w = small.PixelWidth, h = small.PixelHeight;
        var pixels = new byte[w * h * 4];
        small.CopyPixels(pixels, w * 4, 0);

        // Similar hues are added up, and vivid pixels count more, so a small bright area can win over a large dull one
        var sums = new (double R, double G, double B, double Weight)[Hues];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            double b = pixels[i] / 255.0, g = pixels[i + 1] / 255.0, r = pixels[i + 2] / 255.0, a = pixels[i + 3] / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double saturation = max > 0 ? (max - min) / max : 0;
            double weight = saturation * saturation * max * a;
            if (weight < 0.02) continue;
            int k = (int)(Hue(r, g, b, max, min) / 360 * Hues) % Hues;
            sums[k] = (sums[k].R + r * weight, sums[k].G + g * weight, sums[k].B + b * weight, sums[k].Weight + weight);
        }

        var best = sums.MaxBy(s => s.Weight);
        if (best.Weight < w * h * 0.01) return null;
        return Brighten(best.R / best.Weight, best.G / best.Weight, best.B / best.Weight);
    }

    private static double Hue(double r, double g, double b, double max, double min)
    {
        double d = max - min;
        if (d == 0) return 0;
        double h = max == r ? (g - b) / d : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h * 60 + 360) % 360;
    }

    /// <summary>Full strength first, then towards white until it is light enough to be seen on black.</summary>
    private static Color Brighten(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b));
        (r, g, b) = (r / max, g / max, b / max);
        const double enough = 0.55;
        double light = Luma(r, g, b);
        if (light < enough)
        {
            double t = (enough - light) / (1 - light);
            (r, g, b) = (r + (1 - r) * t, g + (1 - g) * t, b + (1 - b) * t);
        }
        return Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
    }

    internal static double Luma(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
}
