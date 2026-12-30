using System.Windows;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Services;

namespace NotchWin;

/// <summary>What people can choose in the settings. The settings file has it by name.</summary>
internal enum Theme
{
    Black, Graphite, Light,

    /// <summary>Light or black, the way Windows is.</summary>
    Auto,

    /// <summary>The accent color of Windows.</summary>
    Accent,

    /// <summary>The color of the cover while something is playing, and black without music.</summary>
    Cover,
}

/// <summary>What the notch is filled with: a fade from the top down or, starting at the cover, across.</summary>
internal readonly record struct Fill(Color From, Color Middle, Color To, bool Across = false)
{
    public static Fill Down(Color top, Color bottom) => new(top, Blend(top, bottom, 0.5), bottom);

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        byte M(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromArgb(M(a.A, b.A), M(a.R, b.R), M(a.G, b.G), M(a.B, b.B));
    }

    /// <summary>One color, so it fades in no direction.</summary>
    private bool Plain => From == Middle && Middle == To;

    /// <summary>On the way to another one.</summary>
    public Fill Toward(Fill to, double t) =>
        t >= 1 ? to : new(Blend(From, to.From, t), Blend(Middle, to.Middle, t), Blend(To, to.To, t), to.Plain ? Across : to.Across);

    public Brush Brush()
    {
        if (Plain) return Ink.Of(From);
        var fade = new LinearGradientBrush(new GradientStopCollection { new(From, 0), new(Middle, 0.5), new(To, 1) },
            new Point(0, 0), Across ? new Point(1, 0.35) : new Point(0, 1));
        fade.Freeze();
        return fade;
    }
}

/// <summary>How a theme looks at the moment.</summary>
/// <param name="Palette">The colors of what is in the notch.</param>
/// <param name="Rim">The light on its lower edge.</param>
internal sealed record Look(Palette Palette, Fill Body, Color Rim)
{
    private static readonly Color ClearRim = Ink.FromArgb(0x4DFFFFFF);

    public static readonly Look Black = new(Palette.Black, new Fill(Colors.Black, Colors.Black, Colors.Black), Ink.FromArgb(0x2EFFFFFF));
    private static readonly Look Graphite = new(Palette.Graphite, Fill.Down(Ink.Color(0x242427), Ink.Color(0x2D2D31)), Ink.FromArgb(0x5CFFFFFF));
    private static readonly Look Light = new(Palette.Light, Fill.Down(Ink.Color(0xF8F8FB), Ink.Color(0xEFEFF4)), Ink.FromArgb(0x24000000));

    /// <summary>What a cover without a color of its own, such as a black and white one, gives the notch.</summary>
    private static readonly Color Colorless = Ink.Color(0x8A8A92);

    /// <param name="playing">Whether there is music whose cover counts.</param>
    /// <param name="cover">Its color, if it has one.</param>
    public static Look Of(Theme theme, WindowsColors windows, bool playing, Color? cover) => theme switch
    {
        Theme.Graphite => Graphite,
        Theme.Light => Light,
        Theme.Auto => windows.Light ? Light : Black,
        Theme.Accent => new Look(Palette.Clear, Fill.Down(Deep(windows.Accent, 0.026), Deep(windows.Accent, 0.0145)), ClearRim),
        Theme.Cover when playing => new Look(Palette.Clear, FromCover(cover ?? Colorless), ClearRim),
        Theme.Cover => Black with { Palette = Palette.Clear, Rim = ClearRim },
        _ => Black,
    };

    /// <summary>How much light a color gives, where white gives 1.</summary>
    private static double Luminance(Color c) => 0.2126 * c.ScR + 0.7152 * c.ScG + 0.0722 * c.ScB;

    /// <summary>The same hue, but so dark that white is easy to read on it.</summary>
    private static Color Deep(Color c, double light)
    {
        // Counted as light and not in the steps of a display, or blue would turn green on its way into the dark
        double all = Luminance(c);
        if (all < 0.001) (c, all) = (Colors.White, 1); // black has no hue
        // Blue gives so little light that it would stay as strong as it is
        double scale = Math.Min(light / all, 5 * light / Math.Max(c.ScR, Math.Max(c.ScG, c.ScB)));
        const double gray = 0.12; // calms it down: dark and pure, a color looks cheap
        float Part(float x) => (float)((x + (all - x) * gray) * scale);
        var deep = Color.FromScRgb(1, Part(c.ScR), Part(c.ScG), Part(c.ScB));
        return Color.FromRgb(deep.R, deep.G, deep.B);
    }

    private static Fill FromCover(Color c)
    {
        // A cover can be as bright as a lemon, and there are words on it
        double strength = Math.Min(0.46, Math.Pow(0.041 / Math.Max(0.001, Luminance(c)), 1 / 2.2));
        Color Part(double part) => Color.FromRgb((byte)(c.R * part), (byte)(c.G * part), (byte)(c.B * part));
        return new Fill(Part(strength), Part(strength * 0.61), Part(strength * 0.35), Across: true);
    }
}
