using System.Windows;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Services;

namespace NotchWin;

/// <summary>Weather symbols and the light that goes with them.</summary>
internal static class WeatherIcons
{
    private static readonly Dictionary<(WeatherKind, bool, Palette), ImageSource> Cache = new();

    private static readonly Brush Sun = Fade(Ink.Color(0xFFE257), Ink.Color(0xFFB51F));

    private const string Cloud = "M7.2,19 H17 A4.1,4.1 0 0 0 17.4,10.85 A5.7,5.7 0 0 0 6.5,12.4 A3.35,3.35 0 0 0 7.2,19 Z";
    private const string Bolt = "M13.3,11.4 L8.9,17.6 H11.9 L10.7,22.4 L15.4,15.9 H12.3 Z";

    /// <param name="colors">Of the notch it is for.</param>
    public static ImageSource For(WeatherKind kind, bool day, Palette colors)
    {
        if (!Cache.TryGetValue((kind, day, colors), out var icon)) Cache[(kind, day, colors)] = icon = Draw(kind, day, colors);
        return icon;
    }

    /// <summary>The color of the sky, as it shines into the notch.</summary>
    public static Color Sky(WeatherKind kind, bool day) => Ink.Color((kind, day) switch
    {
        (WeatherKind.Clear, true) => 0x4DA3FF,
        (WeatherKind.PartlyCloudy, true) => 0x6CA8E8,
        (WeatherKind.Clear or WeatherKind.PartlyCloudy, false) => 0x5560C8,
        (WeatherKind.Rain, _) => 0x3F7FC4,
        (WeatherKind.Snow, _) => 0xA8CBEB,
        (WeatherKind.Thunder, _) => 0x7A5CE0,
        _ => 0x7F8DA6,
    });

    private static ImageSource Draw(WeatherKind kind, bool day, Palette colors)
    {
        Brush moon = Fade(colors[Tone.MoonTop].Color, colors[Tone.MoonBottom].Color);
        Brush cloud = Fade(colors[Tone.CloudTop].Color, colors[Tone.CloudBottom].Color), storm = Fade(colors[Tone.StormTop].Color, colors[Tone.StormBottom].Color);
        Pen Gap(double width) => new(colors[Tone.Gap], width) { LineJoin = PenLineJoin.Round };
        var icon = new DrawingGroup();
        using (var dc = icon.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 24, 24)); // all icons are equally large
            switch (kind)
            {
                case WeatherKind.Clear when day:
                    DrawSun(dc, new Point(12, 12), 4.7, 7.4, 9.9);
                    break;
                case WeatherKind.Clear:
                    dc.DrawGeometry(moon, null, Geometry.Parse("M20.3,14.3 A8.6,8.6 0 1 1 9.7,3.7 A7,7 0 0 0 20.3,14.3 Z"));
                    break;
                case WeatherKind.PartlyCloudy:
                    if (day) DrawSun(dc, new Point(8.6, 8.8), 3.7, 5.7, 7.6);
                    else dc.DrawGeometry(moon, null, Geometry.Parse("M14.2,9.9 A5.6,5.6 0 1 1 7.3,3 A4.6,4.6 0 0 0 14.2,9.9 Z"));
                    DrawCloud(dc, cloud, 2.6, 2.6, 0.86, Gap(2.6));
                    break;
                case WeatherKind.Cloudy:
                    DrawCloud(dc, cloud, 0, -1.6, 1);
                    break;
                case WeatherKind.Fog:
                    DrawCloud(dc, storm, 0, -5.4, 1);
                    Lines(dc, colors[Tone.Mist], "M5,17.2 H19 M7.5,21 H16.5");
                    break;
                case WeatherKind.Rain:
                    DrawCloud(dc, storm, 0, -5.4, 1);
                    Lines(dc, colors[Tone.Rain], "M8.6,17.4 L7.4,20.8 M12.9,17.4 L11.7,20.8 M17.2,17.4 L16,20.8");
                    break;
                case WeatherKind.Snow:
                    DrawCloud(dc, storm, 0, -5.4, 1);
                    foreach (var p in new[] { new Point(7.8, 17.6), new Point(12.2, 20.9), new Point(16.6, 17.6) }) dc.DrawEllipse(colors[Tone.Snow], null, p, 1.35, 1.35);
                    break;
                case WeatherKind.Thunder:
                    DrawCloud(dc, storm, 0, -5.4, 1);
                    dc.DrawGeometry(null, Gap(2.2), Geometry.Parse(Bolt));
                    dc.DrawGeometry(Sun, null, Geometry.Parse(Bolt));
                    break;
            }
        }
        var image = new DrawingImage(icon);
        image.Freeze();
        return image;
    }

    private static void DrawSun(DrawingContext dc, Point c, double radius, double from, double to)
    {
        dc.DrawEllipse(Sun, null, c, radius, radius);
        // A plain color: a gradient has no extent on a straight line
        var ray = new Pen(Ink.Of(0xFFCB3C), 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (int i = 0; i < 8; i++)
        {
            var d = new Vector(Math.Cos(i * Math.PI / 4), Math.Sin(i * Math.PI / 4));
            dc.DrawLine(ray, c + d * from, c + d * to);
        }
    }

    private static void DrawCloud(DrawingContext dc, Brush brush, double x, double y, double scale, Pen? gap = null)
    {
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
        var cloud = Geometry.Parse(Cloud);
        if (gap != null) dc.DrawGeometry(null, gap, cloud);
        dc.DrawGeometry(brush, null, cloud);
        dc.Pop();
    }

    private static void Lines(DrawingContext dc, Brush brush, string data) =>
        dc.DrawGeometry(null, new Pen(brush, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse(data));

    private static Brush Fade(Color top, Color bottom)
    {
        var b = new LinearGradientBrush(top, bottom, 90);
        b.Freeze();
        return b;
    }
}
