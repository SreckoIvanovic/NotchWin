using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Trailer;

/// <summary>Everything the notch shows here is made up: songs, messages, files and the weather.</summary>
internal static class Demo
{
    public static readonly DateTime Now = new(2026, 12, 30, 10, 24, 0);

    public static readonly NowPlaying[] Tracks =
    {
        Track("Midnight Drive", "Neon Harbor", Covers.NightDrive()),
        Track("Paper Lanterns", "Mira Vale", Covers.Lanterns()),
        Track("Slow Tides", "Ona Lind", Covers.Tides()),
    };

    public const byte Percent = 82;
    public static readonly SwitchState Wifi = new(true, "Home 5G"), Bluetooth = new(true, "Headphones"), Awake = SwitchState.KeepAwake(true, Now.AddHours(1), 60);

    public static readonly IReadOnlyList<Connection> Networks = WifiNetworks.Sort(new WifiNetwork[]
    {
        new("Home 5G", 4, true, true, "Home 5G"), new("Home", 4, true, false, "Home"), new("Studio", 3, true, false, "Studio"),
        new("Corner Café", 3, false, false, ""), new("Upstairs", 2, true, false, ""), new("Garden house", 1, true, false, ""),
    }).Select(Connection.Of).ToList();

    public static readonly IReadOnlyList<Connection> Devices = BluetoothDevices.Sort(new PairedDevice[]
    {
        new("1", "Headphones", DeviceKind.Headphones, true, 80), new("2", "Mouse", DeviceKind.Mouse, true, null), new("3", "Kitchen speaker", DeviceKind.Speaker, false, null),
        new("4", "Phone", DeviceKind.Phone, false, null), new("5", "Keyboard", DeviceKind.Keyboard, false, null),
    }).Select(Connection.Of).ToList();

    private static NowPlaying Track(string title, string artist, BitmapSource cover) => new()
    {
        Title = title, Artist = artist, Cover = cover, Accent = CoverColor.From(cover), Playing = true,
        CanSeek = true, CanShuffle = true, CanRepeat = true, Shuffle = true,
    };

    public static NotifItem[] Notifications()
    {
        NotifItem Item(uint id, string app, string title, string body, double hoursAgo, ImageSource icon) =>
            new(id, app, title, body, Now.AddHours(-hoursAgo), icon);
        return new[]
        {
            Item(5, "Messages", "Lea", "What a view! Dinner at eight? I want to hear everything.", 0, Icons.App("\uE8BD", 0x4BE37B, 0x12A150)),
            Item(4, "Mail", "Your photos are ready", "The album from the coast has 84 pictures.", 0.6, Icons.App("\uE715", 0x5AB2FF, 0x1766E8)),
            Item(3, "Calendar", "Design review in 15 minutes", "Room 2, first floor", 1.4, Icons.App("\uE787", 0xFF7A6B, 0xE0303A)),
            Item(2, "Parcel", "Out for delivery", "It arrives between 14:00 and 16:00.", 3.2, Icons.App("\uE7B8", 0xFFC24D, 0xEE8A12)),
            Item(1, "Notes", "Shared with you", "Packing list for Friday", 19, Icons.App("\uE70B", 0xB79CFF, 0x6D48E5)),
        };
    }

    /// <summary>The banner of a timer that has run for 25 minutes.</summary>
    public static NotifItem TimeIsUp => new(0, "Timer", "Time is up", "The timer ran for 25 min.", Now, Tile.Of("\uE916", Palette.Black[Tone.Orange].Color));

    public static (string Path, ImageSource Picture)[] Files() => new (string, ImageSource)[]
    {
        (@"C:\Demo\Coastline.jpg", Icons.Photo(Covers.Coast())),
        (@"C:\Demo\Offer 2027.pdf", Icons.Document("PDF", 0xE5484D)),
        (@"C:\Demo\Budget.xlsx", Icons.Document("XLS", 0x2E9E5B)),
        (@"C:\Demo\Poster final.png", Icons.Photo(Covers.Lanterns())),
        (@"C:\Demo\Speech.docx", Icons.Document("DOC", 0x3B7DE0)),
        (@"C:\Demo\Sunrise.mov", Icons.Photo(Covers.NightDrive())),
    };

    public static SystemStats Stats(int seconds = 0)
    {
        var s = new SystemStats();
        for (int i = -59; i <= 0; i++) s.AddCpu(Cpu(seconds + i));
        s.SetMemory((ulong)(9.8 * (1L << 30)), 16UL << 30);
        s.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { ACLineStatus = 0, BatteryFlag = 1, BatteryLifePercent = Percent, BatteryLifeTime = 5 * 3600 + 20 * 60 });
        return s;
    }

    private static int Cpu(int t) => (int)Math.Clamp(
        16 + 9 * Math.Sin(t / 4.1) + 7 * Math.Sin(t / 1.7 + 1) + 38 * Math.Exp(-Math.Pow((t + 24) / 4.5, 2)) + 22 * Math.Exp(-Math.Pow((t + 7) / 3.0, 2)), 2, 97);

    /// <param name="left">How many seconds of it.</param>
    public static Countdown Timer(int left, int minutes = 25)
    {
        var time = Now.ToUniversalTime().AddSeconds(left - minutes * 60);
        var timer = new Countdown(() => time);
        timer.Start(TimeSpan.FromMinutes(minutes));
        time = Now.ToUniversalTime();
        return timer;
    }

    public static WeatherService Weather()
    {
        var w = new WeatherService(new HttpClient(new Sky()));
        w.RefreshAsync("Vienna").GetAwaiter().GetResult();
        return w;
    }

    /// <summary>Answers like the weather service.</summary>
    private sealed class Sky : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string body = request.RequestUri!.Host.StartsWith("geocoding")
                ? """{ "results": [{ "name": "Vienna", "latitude": 48.2, "longitude": 16.4, "country_code": "AT" }] }"""
                : Forecast();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }

        private static string Forecast()
        {
            double[] temps = { 6, 8.4, 11.2, 13.1, 14, 13.2, 10.8, 8.2, 7 };
            int[] codes = { 1, 1, 0, 0, 2, 3, 61, 61, 3 };
            string Join<T>(IEnumerable<T> items) => string.Join(",", items.Select(i => string.Format(CultureInfo.InvariantCulture, "{0}", i)));
            var hours = Enumerable.Range(0, temps.Length).Select(i => $"\"{Now.Date.AddHours(Now.Hour + i):yyyy-MM-ddTHH:mm}\"");
            return $$"""
                {
                  "current": { "time": "{{Now:yyyy-MM-ddTHH:mm}}", "temperature_2m": 6.4, "weather_code": 1, "is_day": 1, "relative_humidity_2m": 61, "wind_speed_10m": 11 },
                  "hourly": { "time": [{{Join(hours)}}], "temperature_2m": [{{Join(temps)}}], "weather_code": [{{Join(codes)}}], "is_day": [1,1,1,1,1,1,1,0,0] },
                  "daily": { "temperature_2m_max": [14.2], "temperature_2m_min": [3.1], "uv_index_max": [2.4] }
                }
                """;
        }
    }

    /// <summary>What the notches from here on look like.</summary>
    public static Theme Theme { get; set; }

    /// <summary>A notch that is full of demo data.</summary>
    public static NotchView Notch()
    {
        var notch = new NotchView();
        notch.Motion.Manual = true;
        notch.ShowTheme(Theme, WindowsColors.Default);
        notch.ShowTime(Now);
        var stats = Stats();
        notch.ShowBattery(stats.BatteryPercent, stats.PluggedIn);
        notch.ShowControls(Wifi, Bluetooth, SwitchState.Of(false), SwitchState.Of(false));
        notch.SystemPage.Show(stats);
        notch.SystemPage.ShowVolume(0.42, false);
        notch.SystemPage.ShowBrightness(75);
        notch.CalendarPage.Show(Now);
        notch.ShowWeather(Weather(), fahrenheit: false);
        notch.NotificationsPage.Show(Notifications(), allowed: true, Now);
        notch.MusicPage.ShowTime(TimeSpan.FromSeconds(74), TimeSpan.FromSeconds(222));
        notch.Motion.Finish();
        return notch;
    }

    /// <summary>Lets the equalizer run to a natural pose.</summary>
    public static void Dance(this NotchView notch, double seconds = 0.9, bool playing = true)
    {
        for (double t = 0; t < seconds; t += 1 / 60.0) notch.Equalizer.Step(1 / 60.0, playing ? 0.55 + 0.4 * Math.Sin(t * 9) : 0, playing);
    }
}

/// <summary>Pictures drawn from a few shapes.</summary>
internal static class Covers
{
    public static BitmapSource Draw(int size, Action<DrawingContext> draw)
    {
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, size, size)));
            draw(dc);
            dc.Pop();
        }
        var b = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        b.Freeze();
        return b;
    }

    private static Brush Fade(double angle, params int[] colors)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 0 ? new Point(1, 0) : new Point(0, 1) };
        for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(Ink.Color(colors[i]), (double)i / (colors.Length - 1)));
        b.Freeze();
        return b;
    }

    public static BitmapSource NightDrive() => Draw(480, dc =>
    {
        dc.DrawRectangle(Fade(90, 0x1B0B3B, 0x5A1A7A, 0xE8447A, 0xFF9A5A), null, new Rect(0, 0, 480, 300));
        // A sun that sets behind the road, cut into stripes
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, 480, 286)));
        dc.DrawEllipse(Fade(90, 0xFFE27A, 0xFF7A59, 0xFF3D8B), null, new Point(240, 230), 118, 118);
        for (int i = 0; i < 5; i++) dc.DrawRectangle(Ink.Of(0xC93A7C), null, new Rect(110, 214 + i * 16, 260, 2 + i * 1.6));
        dc.Pop();
        dc.DrawGeometry(Fade(90, 0x3A1266, 0x240A47), null, Geometry.Parse("M0,286 L70,226 L130,268 L196,240 L240,286 L290,250 L350,212 L410,262 L480,232 V300 H0 Z"));
        dc.DrawRectangle(Fade(90, 0x2A0C52, 0x0A0416), null, new Rect(0, 284, 480, 196));
        var line = new Pen(Fade(90, 0xFF5FC4, 0x7A3BFF), 2.4);
        for (int i = -9; i <= 9; i++) dc.DrawLine(line, new Point(240 + i * 16, 286), new Point(240 + i * 96, 480));
        for (int i = 0; i < 7; i++) dc.DrawLine(line, new Point(0, 286 + Math.Pow(i, 1.9) * 5.6), new Point(480, 286 + Math.Pow(i, 1.9) * 5.6));
    });

    public static BitmapSource Lanterns() => Draw(480, dc =>
    {
        dc.DrawRectangle(Fade(90, 0x0C3B3A, 0x0A5F57, 0x139084), null, new Rect(0, 0, 480, 480));
        void Lantern(double x, double y, double r)
        {
            dc.DrawLine(new Pen(Ink.Of(0xFFE7B0, 0.55), 2), new Point(x, 0), new Point(x, y - r));
            dc.DrawEllipse(new RadialGradientBrush(Ink.Color(0xFFB347, 0.55), Ink.Color(0xFFB347, 0)), null, new Point(x, y), r * 2, r * 2);
            dc.DrawEllipse(Fade(90, 0xFFD36B, 0xFF9A3C, 0xF2652E), null, new Point(x, y), r, r * 0.88);
            var rib = new Pen(Ink.Of(0xFFF1CE, 0.55), 2);
            foreach (double k in new[] { 0.35, 0.72 }) dc.DrawEllipse(null, rib, new Point(x, y), r * k, r * 0.88);
            dc.DrawRoundedRectangle(Ink.Of(0x3A2418), null, new Rect(x - r * 0.34, y - r * 0.98, r * 0.68, r * 0.15), 3, 3);
            dc.DrawRoundedRectangle(Ink.Of(0x3A2418), null, new Rect(x - r * 0.34, y + r * 0.83, r * 0.68, r * 0.15), 3, 3);
        }
        Lantern(118, 214, 66);
        Lantern(372, 156, 54);
        Lantern(262, 330, 88);
    });

    public static BitmapSource Tides() => Draw(480, dc =>
    {
        dc.DrawRectangle(Fade(90, 0xDDF1FF, 0x9CD3FF, 0x5AA9F0), null, new Rect(0, 0, 480, 480));
        dc.DrawEllipse(Ink.Of(0xFFFFFF), null, new Point(338, 128), 52, 52);
        int[] colors = { 0x4C97E8, 0x2F78D6, 0x1D5BBD, 0x12409A, 0x0B2A72 };
        for (int i = 0; i < colors.Length; i++)
        {
            double y = 214 + i * 56, swing = 26 - i * 2, shift = i * 74;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(-120 - shift % 160, y), true, true);
                for (double x = -120 - shift % 160; x < 520; x += 160)
                    c.BezierTo(new Point(x + 54, y - swing * 2), new Point(x + 106, y + swing * 2), new Point(x + 160, y), false, false);
                c.LineTo(new Point(700, 520), false, false);
                c.LineTo(new Point(-300, 520), false, false);
            }
            dc.DrawGeometry(Ink.Of(colors[i]), null, g);
        }
    });

    public static BitmapSource Coast() => Draw(480, dc =>
    {
        dc.DrawRectangle(Fade(90, 0xFFD9A8, 0xFFB08A, 0xE58FA0), null, new Rect(0, 0, 480, 250));
        dc.DrawEllipse(Ink.Of(0xFFF3DC), null, new Point(330, 170), 36, 36);
        dc.DrawRectangle(Fade(90, 0x3FA7B5, 0x1F6F8C), null, new Rect(0, 236, 480, 244));
        dc.DrawGeometry(Fade(90, 0x5B4C6E, 0x33304F), null, Geometry.Parse("M0,150 L60,168 L110,206 L150,212 L196,250 L230,262 L170,300 L90,322 L0,330 Z"));
        dc.DrawGeometry(Fade(90, 0xF6DFB4, 0xE2BE88), null, Geometry.Parse("M0,480 V372 C90,342 190,352 250,392 C320,436 400,440 480,470 V480 Z"));
        dc.DrawGeometry(null, new Pen(Ink.Of(0xFFFFFF, 0.8), 5), Geometry.Parse("M0,366 C90,336 194,346 254,386 C324,430 404,434 484,464"));
    });
}

internal static class Icons
{
    public static ImageSource App(string glyph, int top, int bottom) => Covers.Draw(96, dc =>
    {
        dc.DrawRectangle(new LinearGradientBrush(Ink.Color(top), Ink.Color(bottom), 90), null, new Rect(0, 0, 96, 96));
        var t = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Icons, 50, Brushes.White, 1);
        dc.DrawText(t, new Point((96 - t.Width) / 2, (96 - t.Height) / 2));
    });

    public static ImageSource Photo(BitmapSource picture) => Covers.Draw(128, dc =>
    {
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(4, 18, 120, 92), 7, 7);
        dc.DrawRoundedRectangle(new ImageBrush(picture) { Stretch = Stretch.UniformToFill }, null, new Rect(9, 23, 110, 82), 4, 4);
    });

    public static ImageSource Document(string kind, int color) => Covers.Draw(128, dc =>
    {
        dc.DrawGeometry(new LinearGradientBrush(Ink.Color(0xFFFFFF), Ink.Color(0xE4E7EE), 90), null,
            Geometry.Parse("M24,14 A8,8 0 0 1 32,6 H76 L106,36 V114 A8,8 0 0 1 98,122 H32 A8,8 0 0 1 24,114 Z"));
        dc.DrawGeometry(Ink.Of(0xC3C9D6), null, Geometry.Parse("M76,6 L106,36 H84 A8,8 0 0 1 76,28 Z"));
        var line = new Pen(Ink.Of(0xC3C9D6), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (int i = 0; i < 3; i++) dc.DrawLine(line, new Point(38, 48 + i * 13), new Point(i == 2 ? 72 : 92, 48 + i * 13));
        dc.DrawRoundedRectangle(Ink.Of(color), null, new Rect(14, 84, 74, 28), 6, 6);
        var t = new FormattedText(kind, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.SemiBold, 19, Brushes.White, 1);
        dc.DrawText(t, new Point(51 - t.Width / 2, 98 - t.Height / 2));
    });
}
