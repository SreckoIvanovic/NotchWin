using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using NotchWin.Controls;

namespace NotchWin.Trailer;

/// <summary>The other things on the desktop. They are drawn once, because nothing in them moves.</summary>
internal static class Mock
{
    public const double Margin = 40;

    public static readonly (string Name, BitmapSource Picture)[] Photos =
    {
        ("Morning.jpg", Landscape.Dawn.Draw(640, 480)), ("Forest.jpg", Landscape.Forest.Draw(640, 480)), ("Dunes.jpg", Landscape.Dunes.Draw(640, 480)),
        ("Night.jpg", Landscape.Night.Draw(640, 480)), ("Lake.jpg", Landscape.Lake.Draw(640, 480)), ("Bay.jpg", Covers.Coast()),
    };

    /// <summary>A photo with a white edge, as it hangs on the pointer.</summary>
    public static ImageSource Print(BitmapSource photo) => Draw(192, 144, 2, dc =>
    {
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, 192, 144), 12, 12);
        dc.DrawRoundedRectangle(new ImageBrush(photo) { Stretch = Stretch.UniformToFill }, null, new Rect(5, 5, 182, 134), 8, 8);
    });

    public static FrameworkElement Folder() => Window(420, 314, "Holiday", dc =>
    {
        for (int i = 0; i < Photos.Length; i++)
        {
            var box = PhotoAt(i);
            dc.DrawRoundedRectangle(new ImageBrush(Photos[i].Picture) { Stretch = Stretch.UniformToFill }, null, box, 6, 6);
            Write(dc, Photos[i].Name, 11.5, 0x3C3C46, new Point(box.X + box.Width / 2, box.Bottom + 6), centered: true);
        }
    });

    /// <summary>Where a photo is in the folder.</summary>
    public static Rect PhotoAt(int i) => new(24 + i % 3 * 128, 58 + i / 3 * 132, 116, 90);

    public static FrameworkElement Message() => Window(420, 314, "New message", dc =>
    {
        var line = new Pen(Ink.Of(0xE6E6EC), 1);
        Write(dc, "To", 13, 0x85858F, new Point(24, 56));
        dc.DrawRoundedRectangle(Ink.Of(0xE7ECFF), null, new Rect(80, 52, 46, 26), 13, 13);
        Write(dc, "Lea", 13, 0x2B46C9, new Point(92, 56));
        dc.DrawLine(line, new Point(24, 88), new Point(396, 88));
        Write(dc, "Subject", 13, 0x85858F, new Point(24, 98));
        Write(dc, "This morning", 13, 0x1B1B22, new Point(80, 98));
        dc.DrawLine(line, new Point(24, 128), new Point(396, 128));
        Write(dc, "The view from the cabin. You have to come next time!", 13, 0x1B1B22, new Point(24, 142));
    });

    /// <summary>Where the attachment goes in the message.</summary>
    public static readonly Rect Attachment = new(24, 176, 160, 120);

    private static FrameworkElement Window(double width, double height, string title, Action<DrawingContext> content)
    {
        var picture = Draw(width + 2 * Margin, height + 2 * Margin, 2.5, dc => dc.PushTransform(new TranslateTransform(Margin, Margin)), dc =>
        {
            dc.DrawRoundedRectangle(Ink.Of(0xFBFBFD), new Pen(Ink.Of(0x000000, 0.18), 1), new Rect(0, 0, width, height), 9, 9);
            Write(dc, title, 13, 0x1B1B22, new Point(18, 11), bold: true);
            string[] buttons = { "\uE921", "\uE922", "\uE8BB" };
            for (int i = 0; i < 3; i++)
            {
                var t = new FormattedText(buttons[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Icons, 10, Ink.Of(0x3C3C46), 1);
                dc.DrawText(t, new Point(width - 112 + i * 42, 15));
            }
            content(dc);
        });
        return new Image { Source = picture, Width = width + 2 * Margin, Height = height + 2 * Margin };
    }

    private static void Write(DrawingContext dc, string text, double size, int color, Point at, bool centered = false, bool bold = false)
    {
        var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold ? Ink.SemiBold : Ink.Regular, size, Ink.Of(color), 1);
        dc.DrawText(t, centered ? new Point(at.X - t.Width / 2, at.Y) : at);
    }

    private static BitmapSource Draw(double width, double height, double scale, Action<DrawingContext> draw) => Draw(width, height, scale, _ => { }, draw, shadow: false);

    private static BitmapSource Draw(double width, double height, double scale, Action<DrawingContext> prepare, Action<DrawingContext> draw, bool shadow = true)
    {
        DrawingVisual Visual()
        {
            var v = new DrawingVisual();
            using var dc = v.RenderOpen();
            prepare(dc);
            draw(dc);
            return v;
        }
        var b = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        if (shadow)
        {
            var below = Visual();
            below.Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 9, Direction = 270, Opacity = 0.42 };
            b.Render(below);
        }
        b.Render(Visual());
        b.Freeze();
        return b;
    }
}

/// <summary>A taskbar with a few made-up apps.</summary>
internal sealed class Taskbar : FrameworkElement
{
    private static readonly ImageSource[] Apps =
    {
        Icons.App("\uE8B7", 0xFFD666, 0xF0A020), Icons.App("\uE774", 0x5AB2FF, 0x1766E8), Icons.App("\uE715", 0x7FD3FF, 0x2787D9),
        Icons.App("\uE8D6", 0xFF7BB0, 0xD42A6B), Icons.App("\uE8BD", 0x4BE37B, 0x12A150), Icons.App("\uE70F", 0xB79CFF, 0x6D48E5),
    };

    protected override void OnRender(DrawingContext dc)
    {
        const double top = Scene.DeskHeight - 46;
        dc.DrawRectangle(Ink.Of(0x15152B, 0.78), null, new Rect(0, top, Scene.DeskWidth, 46));
        dc.DrawRectangle(Ink.Of(0xFFFFFF, 0.10), null, new Rect(0, top, Scene.DeskWidth, 0.7));
        double x = Scene.DeskWidth / 2 - Apps.Length * 40 / 2.0;
        foreach (var app in Apps)
        {
            dc.DrawRoundedRectangle(new ImageBrush(app), null, new Rect(x + 8, top + 11, 24, 24), 6, 6);
            x += 40;
        }
        void Write(string text, double y)
        {
            var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Regular, 11, Brushes.White, 1);
            dc.DrawText(t, new Point(Scene.DeskWidth - 16 - t.Width, top + y));
        }
        Write(Demo.Now.ToString("HH:mm"), 7);
        Write(Demo.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), 22);
    }
}

/// <summary>A film in a film: waves on a beach. It can fill the display.</summary>
internal sealed class Player : FrameworkElement
{
    private readonly Scene _scene;
    private readonly DropShadowEffect _shadow = new() { BlurRadius = 34, ShadowDepth = 9, Direction = 270, Opacity = 0.42 };

    public Player(Scene scene)
    {
        _scene = scene;
        scene.EveryFrame(InvalidateVisual);
    }

    /// <summary>0 is a window, 1 fills the display.</summary>
    public Tween Full { get; } = new(0);

    public static readonly Rect Small = new(400, 238, 480, 300);
    public static readonly Point FullscreenButton = new(858, 519);

    protected override void OnRender(DrawingContext dc)
    {
        double full = Full.At(_scene.Now), t = _scene.Now;
        double Between(double a, double b) => a + (b - a) * full;
        var box = new Rect(Between(Small.X, 0), Between(Small.Y, 0), Between(Small.Width, Scene.DeskWidth), Between(Small.Height, Scene.DeskHeight));
        double corner = 10 * (1 - full);
        if (full < 1)
            for (int i = 12; i > 0; i--) dc.DrawRoundedRectangle(Ink.Of(0x000000, 0.030), null, new Rect(box.X - i * 1.6, box.Y - i * 1.6 + 7, box.Width + i * 3.2, box.Height + i * 3.2), corner + i * 1.6, corner + i * 1.6);
        dc.PushClip(new RectangleGeometry(box, corner, corner));
        double scale = Math.Max(box.Width / 1280, box.Height / 720);
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, box.X + (box.Width - 1280 * scale) / 2, box.Y + (box.Height - 720 * scale) / 2));
        Beach(dc, t);
        dc.Pop();
        // The controls of the player
        double bar = 1 - full;
        if (bar > 0)
        {
            dc.PushOpacity(bar);
            dc.DrawRectangle(new LinearGradientBrush(Ink.Color(0x000000, 0), Ink.Color(0x000000, 0.6), 90), null, new Rect(box.X, box.Bottom - 70, box.Width, 70));
            void Icon(string glyph, double x)
            {
                var g = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Icons, 15, Brushes.White, 1);
                dc.DrawText(g, new Point(x - g.Width / 2, box.Bottom - 19 - g.Height / 2));
            }
            Icon("\uE769", box.X + 24);
            Icon("\uE740", box.Right - 22);
            dc.DrawRoundedRectangle(Ink.Of(0xFFFFFF, 0.35), null, new Rect(box.X + 46, box.Bottom - 21, box.Width - 92, 4), 2, 2);
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(box.X + 46, box.Bottom - 21, (box.Width - 92) * 0.36, 4), 2, 2);
            dc.Pop();
        }
        dc.Pop();
    }

    private static Brush Fade(int top, int bottom)
    {
        var b = new LinearGradientBrush(Ink.Color(top), Ink.Color(bottom), 90);
        b.Freeze();
        return b;
    }

    private static readonly Brush Sky = Fade(0x6FB7E9, 0xFFE3C2), Sea = Fade(0x2FA6B8, 0x0E5C86), Sand = Fade(0xF7E3BC, 0xE0B97F), WetSand = Fade(0xCFA877, 0xE0BE8E);
    private static readonly Brush Far = Fade(0x8093B8, 0x6A7FA6), Close = Fade(0x5C5A7C, 0x3A395C);

    private static void Beach(DrawingContext dc, double t)
    {
        dc.DrawRectangle(Sky, null, new Rect(0, 0, 1280, 330));
        dc.DrawEllipse(new RadialGradientBrush(Ink.Color(0xFFF6E0, 0.9), Ink.Color(0xFFF6E0, 0)), null, new Point(1040, 188), 210, 210);
        dc.DrawEllipse(Ink.Of(0xFFFBF0), null, new Point(1040, 188), 38, 38);
        dc.DrawGeometry(Far, null, Geometry.Parse("M700,322 C800,270 880,292 960,262 C1060,226 1150,250 1280,206 V322 Z"));
        dc.DrawRectangle(Sea, null, new Rect(0, 318, 1280, 402));
        var glint = Ink.Of(0xFFF6E0, 0.5);
        for (int i = 0; i < 26; i++)
        {
            double y = 326 + i * 8.5, w = (14 + i * 3.4) * (0.6 + 0.4 * Math.Sin(t * 2.1 + i * 1.9)), x = 1040 + Math.Sin(t * 0.8 + i * 2.3) * (6 + i * 1.6);
            dc.DrawRoundedRectangle(glint, null, new Rect(x - w / 2, y, w, 2.2), 1.1, 1.1);
        }
        dc.DrawGeometry(Close, null, Geometry.Parse("M0,150 C70,160 120,214 190,222 C250,230 270,292 330,304 C380,314 400,338 420,356 C320,372 180,380 0,372 Z"));
        Geometry Shore(double shift, double swing)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double Y(double x) => 612 - x * 0.085 + shift + swing * Math.Sin(x / 150 + t * 0.9) + swing * 0.5 * Math.Sin(x / 63 - t * 1.3);
                c.BeginFigure(new Point(0, 720), true, true);
                for (double x = 0; x <= 1280; x += 16) c.LineTo(new Point(x, Y(x)), true, true);
                c.LineTo(new Point(1280, 720), true, false);
            }
            return g;
        }
        double tide = 20 * Math.Sin(t * 1.15);
        dc.DrawGeometry(WetSand, null, Shore(-14, 5));
        dc.DrawGeometry(null, new Pen(Ink.Of(0xFFFFFF, 0.85), 9), Shore(tide - 2, 7));
        dc.DrawGeometry(Sand, null, Shore(tide + 6, 7));
    }
}
