using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Views;

namespace NotchWin.Trailer;

/// <summary>The pictures that go with the trailer. They come from the same desktop, so nothing private is on them.</summary>
internal static class Pictures
{
    /// <param name="store">For Partner Center: screenshots, the thumbnail of the trailer and the big picture behind it.</param>
    /// <param name="readme">For the README: only the notch.</param>
    public static void Save(string store, string readme)
    {
        var notch = new (string Name, Action<Scene> Prepare)[]
        {
            ("music", s => Open(s, NotchTab.Music)),
            ("controls", s => Open(s, NotchTab.Controls)),
            ("files", s =>
            {
                Open(s, NotchTab.Files);
                foreach (var (path, picture) in Demo.Files()) s.Notch.FilesPage.Add(path, picture);
            }),
            ("system", s => Open(s, NotchTab.System)),
            ("weather", s => Open(s, NotchTab.Weather)),
            ("calendar", s => Open(s, NotchTab.Calendar)),
            ("notifications", s => Open(s, NotchTab.Notifications)),
            ("notification", s => s.Notch.ShowBanner(Demo.Notifications()[0])),
        };
        for (int i = 0; i < notch.Length; i++)
        {
            var (name, prepare) = notch[i];
            Stills.Save(Draw(2.2, prepare), Path.Combine(store, $"screenshot-{i + 1}-{name}.png"));
            Stills.Save(Crop(2, prepare, 660, name == "notification" ? 116 : 240), Path.Combine(readme, name + ".png"));
        }
        Stills.Save(Crop(3, _ => { }, 260, 56), Path.Combine(readme, "pill.png"));
        Stills.Save(Crop(3, Play, 260, 56), Path.Combine(readme, "pill-music.png"));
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

    /// <summary>The Store writes on this one, so there are no words on it: just the notch, as big as it never is.</summary>
    private static RenderTargetBitmap Art()
    {
        const int width = 3840, height = 2160;
        const double size = 8;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(Landscape.Wallpaper.Draw(width, height), new Rect(0, 0, width, height));
            double w = NotchView.ClosedSize.Width * size, h = NotchView.ClosedSize.Height * size;
            dc.DrawGeometry(Brushes.Black, null, NotchShape.Create((width - w) / 2, w, h, 15 * size, 7 * size));
        }
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }
}
