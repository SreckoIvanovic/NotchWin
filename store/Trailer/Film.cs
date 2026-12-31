using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;

namespace NotchWin.Trailer;

/// <summary>Turns the story into files.</summary>
internal static class Film
{
    private static readonly int Frames = (int)Math.Round(Story.Length * Scene.Fps);

    /// <summary>The trailer for the Store, one that fits into the 10 MB that GitHub takes, and their sound.</summary>
    public static void Shoot(string folder)
    {
        var time = Stopwatch.StartNew();
        string sound = Path.Combine(folder, "soundtrack.wav");
        Record(sound);
        Console.WriteLine($"The sound is ready after {time.Elapsed.TotalSeconds:0} s");

        // Several copies of this program draw the film together, each of them every so many pictures
        int copies = Math.Clamp(Environment.ProcessorCount / 2, 1, 6);
        var others = Enumerable.Range(0, copies).Select(i =>
        {
            var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "frames", sound, i.ToString(), copies.ToString() }, RedirectStandardOutput = true })!;
            p.PriorityClass = ProcessPriorityClass.BelowNormal; // other programs come first
            return p;
        }).ToList();
        string large = Path.Combine(folder, "NotchWin-trailer.mp4"), small = Path.Combine(folder, "NotchWin-trailer-small.mp4");
        var length = TimeSpan.FromSeconds(Story.Length);
        try
        {
            using var store = new Movie(large, Scene.Width, Scene.Height, Scene.Fps, 50, sound, length);
            using var share = new Movie(small, Scene.Width * 2 / 3, Scene.Height * 2 / 3, Scene.Fps / 2, 1.3, sound, length);
            var picture = new byte[Scene.Width * Scene.Height * 3 / 2];
            for (int i = 0; i < Frames; i++)
            {
                others[i % copies].StandardOutput.BaseStream.ReadExactly(picture);
                store.Add(picture);
                if (i % 2 == 0) share.Add(Movie.TwoThirds(picture, Scene.Width, Scene.Height));
                if (i % 480 == 479) Console.WriteLine($"{i + 1} of {Frames} pictures after {time.Elapsed.TotalSeconds:0} s");
            }
        }
        finally
        {
            foreach (var p in others) if (!p.HasExited) p.Kill();
        }
        foreach (string path in new[] { large, small }) Console.WriteLine($"{path}: {new FileInfo(path).Length / 1e6:0.0} MB");
        Console.WriteLine($"Done after {time.Elapsed.TotalSeconds:0} s");
    }

    /// <summary>Plays the story without drawing it, and writes down what it sounds like.</summary>
    public static void Record(string path)
    {
        var (volume, brightness) = (new List<double>(), new List<double>());
        var story = new Story();
        for (int i = 0; i < Frames; i++)
        {
            story.Step();
            volume.Add(story.Scene.Volume.At(story.Scene.Now));
            brightness.Add(story.Scene.Brightness.At(story.Scene.Now));
        }
        foreach (string note in new Soundtrack(story.Scene.Cues, volume, brightness).Write(path)) Console.WriteLine(note);
    }

    /// <summary>Single pictures of the film, to look at while changing it.</summary>
    public static void Look(string folder, IReadOnlyCollection<double> seconds)
    {
        var wanted = seconds.Select(s => (int)Math.Round(s * Scene.Fps)).ToHashSet();
        Draw(t => 0.55 + 0.4 * Math.Sin(t * 9), wanted.Contains, wanted.Max() + 1, (i, picture) => Stills.Save(picture.Clone(), Path.Combine(folder, $"{i / (double)Scene.Fps:00.00}.png")));
    }

    /// <summary>The short tour, 30 pictures a second and only the part around the notch: low for the README, or in the shape of a film. See make_loop.py.</summary>
    public static void Loop(string folder, bool wide)
    {
        var view = wide ? new Int32Rect(448, 0, 1024, 576) : new Int32Rect(420, 0, 1080, 400);
        Draw(t => 0.55 + 0.4 * Math.Sin(t * 9), i => i % 2 == 0, (int)(Story.LoopLength * Scene.Fps), (i, picture) => Stills.Save(new CroppedBitmap(picture, view), Path.Combine(folder, $"{i / 2:000}.png")), loop: true);
    }

    /// <summary>One of the copies that <see cref="Shoot"/> starts: writes its pictures to the standard output.</summary>
    public static void SendFrames(string sound, int first, int every)
    {
        using var output = Console.OpenStandardOutput();
        var (bgra, nv12) = (new byte[Scene.Width * Scene.Height * 4], new byte[Scene.Width * Scene.Height * 3 / 2]);
        Draw(LoudnessOf(sound), i => i % every == first, Frames, (_, picture) =>
        {
            picture.CopyPixels(bgra, Scene.Width * 4, 0);
            Movie.Nv12(bgra, Scene.Width, Scene.Height, nv12);
            output.Write(nv12);
        });
    }

    private static void Draw(Func<double, double> loudness, Func<int, bool> wanted, int frames, Action<int, BitmapSource> show, bool loop = false)
    {
        var story = new Story(loop) { Scene = { Loudness = loudness } };
        var picture = new RenderTargetBitmap(Scene.Width, Scene.Height, 96, 96, PixelFormats.Pbgra32);
        for (int i = 0; i < frames; i++)
        {
            story.Step();
            if (!wanted(i)) continue;
            picture.Clear();
            picture.Render(story.Scene.Root);
            show(i, picture);
        }
    }

    /// <summary>The highest peak around each moment of the soundtrack, like the one that Windows reports.</summary>
    private static Func<double, double> LoudnessOf(string sound)
    {
        using var file = new WaveFileReader(sound);
        var peaks = new double[Frames + 1];
        int perFrame = file.WaveFormat.SampleRate / Scene.Fps;
        for (int i = 0; file.ReadNextSampleFrame() is { } sample && i / perFrame < Frames; i++) peaks[i / perFrame] = Math.Max(peaks[i / perFrame], sample.Max(Math.Abs));
        return t =>
        {
            int i = Math.Clamp((int)(t * Scene.Fps), 1, Frames);
            return Math.Max(peaks[i], peaks[i - 1]);
        };
    }
}
