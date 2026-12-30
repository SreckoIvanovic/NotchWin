using System.Globalization;
using System.Windows;
using System.Windows.Media;
using NotchWin.Services;

namespace NotchWin.Controls;

/// <summary>The next hours as a line that rises and falls, and turns from cold to warm colors with the temperature.</summary>
internal sealed class TemperatureCurve : FrameworkElement
{
    private const double LineTop = 25, LineBottom = 56, IconTop = 66, IconSize = 23, HourTop = 95;

    private static readonly Brush Label = Ink.Of(0xA6A6AE), Bright = Ink.Of(0xFFFFFF);
    private static readonly Pen Gap = new(Brushes.Black, 3);
    static TemperatureCurve() => Gap.Freeze();

    private static readonly (double Celsius, Color Color)[] Scale =
    {
        (-15, Ink.Color(0xB5A8FF)), (-5, Ink.Color(0x86B6FF)), (5, Ink.Color(0x6FD6F2)), (14, Ink.Color(0x8BE3A8)),
        (22, Ink.Color(0xFFD94A)), (30, Ink.Color(0xFF9A3D)), (38, Ink.Color(0xFF5A46)),
    };

    private IReadOnlyList<HourForecast> _hours = Array.Empty<HourForecast>();
    private bool _fahrenheit;

    public void Show(IReadOnlyList<HourForecast> hours, bool fahrenheit)
    {
        (_hours, _fahrenheit) = (hours, fahrenheit);
        InvalidateVisual();
    }

    internal static Color ColorOf(double celsius)
    {
        if (celsius <= Scale[0].Celsius) return Scale[0].Color;
        for (int i = 1; i < Scale.Length; i++)
        {
            var (a, b) = (Scale[i - 1], Scale[i]);
            if (celsius > b.Celsius) continue;
            double t = (celsius - a.Celsius) / (b.Celsius - a.Celsius);
            byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
            return Color.FromRgb(Mix(a.Color.R, b.Color.R), Mix(a.Color.G, b.Color.G), Mix(a.Color.B, b.Color.B));
        }
        return Scale[^1].Color;
    }

    protected override void OnRender(DrawingContext dc)
    {
        int n = _hours.Count;
        if (n == 0) return;
        double slot = ActualWidth / n, low = _hours.Min(h => h.Temp), high = _hours.Max(h => h.Temp);
        // A change of a degree or two is small, and should look small
        double range = Math.Max(high - low, 5), middle = (high + low) / 2;
        var points = _hours.Select((h, i) => new Point((i + 0.5) * slot,
            LineTop + (LineBottom - LineTop) * (0.5 - (h.Temp - middle) / range))).ToArray();

        if (n > 1)
        {
            Brush Along(double opacity, double atTheEnds)
            {
                var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = points[0], EndPoint = new Point(points[^1].X, points[0].Y) };
                for (int i = 0; i < n; i++)
                {
                    var c = ColorOf(_hours[i].Temp);
                    c.A = (byte)(255 * (i == 0 || i == n - 1 ? atTheEnds : opacity));
                    b.GradientStops.Add(new GradientStop(c, (double)i / (n - 1)));
                }
                b.Freeze();
                return b;
            }

            double bottom = IconTop - 2;
            var fade = new LinearGradientBrush(Colors.White, Colors.Transparent, 90) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, LineTop), EndPoint = new Point(0, bottom) };
            dc.PushOpacityMask(fade);
            dc.DrawGeometry(Along(0.32, atTheEnds: 0.04), null, Curve.Under(points, bottom));
            dc.Pop();
            dc.DrawGeometry(null, new Pen(Along(1, 1), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Curve.Through(points));
        }
        dc.DrawEllipse(Bright, Gap, points[0], 5, 5);

        var culture = CultureInfo.CurrentCulture;
        for (int i = 0; i < n; i++)
        {
            var h = _hours[i];
            void Put(string text, double y, Typeface face, double size, Brush brush, double shift = 0)
            {
                var t = Ink.Write(text, face, size, brush, this);
                dc.DrawText(t, new Point(points[i].X - t.Width / 2 + shift, y));
            }
            Put(Formatting.Degrees(h.Temp, _fahrenheit), points[i].Y - 24, Ink.SemiBold, 13, Bright, shift: 2); // the degree sign doesn't count
            dc.DrawImage(WeatherIcons.For(h.Kind, h.IsDay), new Rect(points[i].X - IconSize / 2, IconTop, IconSize, IconSize));
            Put(i == 0 ? "Now" : Formatting.Hour(h.Time, culture), HourTop, i == 0 ? Ink.SemiBold : Ink.Regular, 12, i == 0 ? Bright : Label);
        }
    }
}
