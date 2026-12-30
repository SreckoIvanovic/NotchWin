using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>Brushes and text for the elements that draw themselves.</summary>
internal static class Ink
{
    public static readonly Typeface Regular = Face("Segoe UI Variable Text, Segoe UI", FontWeights.Normal);
    public static readonly Typeface SemiBold = Face("Segoe UI Variable Text, Segoe UI", FontWeights.SemiBold);
    public static readonly Typeface Icons = Face("Segoe Fluent Icons, Segoe MDL2 Assets", FontWeights.Normal);

    private static Typeface Face(string family, FontWeight weight) =>
        new(new FontFamily(family), FontStyles.Normal, weight, FontStretches.Normal);

    public static Color FromArgb(uint c) => System.Windows.Media.Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

    /// <param name="rgb">0xRRGGBB</param>
    public static Color Color(int rgb, double opacity = 1) =>
        System.Windows.Media.Color.FromArgb((byte)Math.Round(255 * opacity), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static SolidColorBrush Of(int rgb, double opacity = 1) => Of(Color(rgb, opacity));

    public static SolidColorBrush Of(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static FormattedText Write(string text, Typeface face, double size, Brush brush, Visual target) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, VisualTreeHelper.GetDpi(target).PixelsPerDip);
}
