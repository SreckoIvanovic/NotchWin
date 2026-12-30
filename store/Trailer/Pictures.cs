using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Trailer;

/// <summary>The pictures that go with the trailer. They come from the same desktop, so nothing private is on them.</summary>
internal static class Pictures
{
    /// <param name="store">For Partner Center: screenshots, the thumbnail of the trailer and the big picture behind it.</param>
    /// <param name="readme">For the README: only the notch.</param>
    public static void Save(string store, string readme)
    {
        var open = new Dictionary<string, Action<Scene>>
        {
            ["music"] = s => Open(s, NotchTab.Music),
            ["controls"] = s => Open(s, NotchTab.Controls),
            ["networks"] = s => Open(s, ConnectionList.Wifi),
            ["devices"] = s => Open(s, ConnectionList.Bluetooth),
            ["timer"] = s =>
            {
                Open(s, NotchTab.Calendar);
                s.Notch.ShowTimer(Demo.Timer(1453));
            },
            ["files"] = s =>
            {
                Open(s, NotchTab.Files);
                foreach (var (path, picture) in Demo.Files()) s.Notch.FilesPage.Add(path, picture);
            },
            ["system"] = s => Open(s, NotchTab.System),
            ["weather"] = s => Open(s, NotchTab.Weather),
            ["calendar"] = s => Open(s, NotchTab.Calendar),
            ["notifications"] = s => Open(s, NotchTab.Notifications),
        };
        Action<Scene> banner = s => s.Notch.ShowBanner(Demo.Notifications()[0]);
        var closed = new Dictionary<string, Action<Scene>>
        {
            ["pill"] = _ => { },
            ["pill-music"] = Play,
            ["pill-timer"] = s => s.Notch.ShowTimer(Demo.Timer(1453)),
            ["pill-own"] = s =>
            {
                s.Notch.ShowInPill(new[] { PillMark.Date, PillMark.Clock, PillMark.Processor });
                s.Notch.ShowProcessor(21);
            },
            ["message-charging"] = s => s.Notch.Say(Message.Power(Demo.Percent, charging: true)),
            ["message-headphones"] = s => s.Notch.Say(Message.Headphones("Headphones", 80)),
            ["message-volume"] = s => s.Notch.Say(Message.Volume(0.62, muted: false)),
            ["message-awake"] = s => s.Notch.Say(Message.KeepAwake("until 11:24")),
        };

        // The Store takes ten of them
        var screenshots = new (string Name, Func<BitmapSource> Draw)[]
        {
            ("music", () => Draw(2.2, open["music"])),
            ("controls", () => Draw(2.2, open["controls"])),
            ("themes", () => Themes(Draw, 2.2)),
            ("devices", () => Draw(2.2, open["devices"])),
            ("timer", () => Draw(2.2, open["timer"])),
            ("files", () => Draw(2.2, open["files"])),
            ("system", () => Draw(2.2, open["system"])),
            ("weather", () => Draw(2.2, open["weather"])),
            ("notification", () => Draw(2.2, banner)),
            ("messages", () => Edges(closed.Where(c => c.Key.StartsWith("message")).Select(c => c.Value).ToList())),
        };
        for (int i = 0; i < screenshots.Length; i++) Stills.Save(screenshots[i].Draw(), Path.Combine(store, $"screenshot-{i + 1:00}-{screenshots[i].Name}.png"));

        foreach (var (name, prepare) in open) Stills.Save(Crop(2, prepare, 660, 240), Path.Combine(readme, name + ".png"));
        Stills.Save(Themes((zoom, prepare) => Crop((int)zoom, prepare, 660, 240), 2), Path.Combine(readme, "themes.png"));
        Stills.Save(Crop(2, banner, 660, 116), Path.Combine(readme, "notification.png"));
        Stills.Save(Crop(2, s => s.Notch.ShowBanner(Demo.TimeIsUp, canRemove: false), 660, 116), Path.Combine(readme, "timer-banner.png"));
        foreach (var (name, prepare) in closed) Stills.Save(Crop(3, prepare, 330, 56), Path.Combine(readme, name + ".png"));
        Stills.Save(Stills.Render(Stills.Settings(new Settings { Theme = nameof(Theme.Graphite) }), 2), Path.Combine(readme, "settings.png"));
        Stills.Save(Draw(2.35, s =>
        {
            Open(s, NotchTab.Music);
            s.Say("A notch for Windows", 760, size: 84);
        }), Path.Combine(store, "trailer-thumbnail.png"));
        Stills.Save(Art(), Path.Combine(store, "super-hero-art.png"));
    }

    private static void Play(Scene scene)
    {
        scene.Playing = true;
        scene.Loudness = t => 0.55 + 0.4 * Math.Sin(t * 9);
        scene.Notch.ShowTrack(Demo.Tracks[0], inPill: true);
    }

    private static void Open(Scene scene, NotchTab tab)
    {
        Play(scene);
        scene.Notch.SelectTab(tab);
        scene.Notch.GoTo(NotchMode.Open);
    }

    private static void Open(Scene scene, ConnectionList list)
    {
        Open(scene, NotchTab.Controls);
        scene.Notch.ShowList(list);
        scene.Notch.ControlsPage.Connections.Show(list == ConnectionList.Wifi ? Demo.Networks : Demo.Devices);
    }

    private static RenderTargetBitmap Draw(double zoom, Action<Scene> prepare)
    {
        var scene = new Scene(startsBlack: false);
        prepare(scene);
        scene.Zoom.Go(0, zoom, 0);
        for (int i = 0; i < 90; i++) scene.Step(); // until everything has arrived
        var picture = new RenderTargetBitmap(Scene.Width, Scene.Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(scene.Root);
        return picture;
    }

    /// <summary>Only the middle of the top edge; its size is in the units of the notch.</summary>
    private static CroppedBitmap Crop(int zoom, Action<Scene> prepare, int width, int height) =>
        new(Draw(zoom, prepare), new Int32Rect((Scene.Width - width * zoom) / 2, 0, width * zoom, height * zoom));

    /// <summary>One notch in all of its themes, each of them in a stripe of its own.</summary>
    private static RenderTargetBitmap Themes(Func<double, Action<Scene>, BitmapSource> draw, double zoom)
    {
        var pictures = new[] { Theme.Cover, Theme.Accent, Theme.Light, Theme.Graphite, Theme.Black }.Select(theme => draw(zoom, s =>
        {
            Open(s, NotchTab.Controls);
            s.Notch.ShowTheme(theme, WindowsColors.Default);
        })).ToList();
        int width = pictures[0].PixelWidth, height = pictures[0].PixelHeight;
        var (notch, lean) = (NotchView.OpenSize, 0.3);
        return Paint(width, height, dc =>
        {
            // Every picture covers the ones before it from its own edge on, which leans to the left
            for (int i = 0; i < pictures.Count; i++)
            {
                double middle = i == 0 ? -width : width / 2.0 + ((double)i / pictures.Count - 0.5) * notch.Width * zoom, top = middle + notch.Height * zoom / 2 * lean;
                dc.PushClip(Geometry.Parse(FormattableString.Invariant($"M{top},0 H{width} V{height} H{top - height * lean} Z")));
                dc.DrawImage(pictures[i], new Rect(0, 0, width, height));
                dc.Pop();
            }
        });
    }

    /// <summary>The upper edge of the display several times, each time with something else in the notch.</summary>
    private static RenderTargetBitmap Edges(IReadOnlyList<Action<Scene>> prepare)
    {
        const int width = Scene.Width, frame = 14;
        int height = Scene.Height / prepare.Count;
        return Paint(width, Scene.Height, dc =>
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, Scene.Height));
            for (int i = 0; i < prepare.Count; i++)
                dc.DrawImage(new CroppedBitmap(Draw(3.1, prepare[i]), new Int32Rect(0, 0, width, height - frame)), new Rect(0, i * height + frame, width, height - frame));
        });
    }

    private static RenderTargetBitmap Paint(int width, int height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }

    /// <summary>The Store writes on this one, so there are no words on it: just the notch, as big as it never is.</summary>
    private static RenderTargetBitmap Art()
    {
        const int width = 3840, height = 2160;
        const double size = 8;
        return Paint(width, height, dc =>
        {
            dc.DrawImage(Landscape.Wallpaper.Draw(width, height), new Rect(0, 0, width, height));
            double w = NotchView.ClosedSize.Width * size, h = NotchView.ClosedSize.Height * size;
            dc.DrawGeometry(Brushes.Black, null, NotchShape.Create((width - w) / 2, w, h, 15 * size, 7 * size));
        });
    }
}
