using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Tests;

/// <summary>What the themes look like, with every color that Windows or a cover can have.</summary>
[Collection(WpfThread.Name)]
public class LookTests(WpfThread wpf)
{
    private static readonly Theme[] Themes = Enum.GetValues<Theme>();

    private static IEnumerable<Color> AnyColor()
    {
        yield return Colors.Black;
        yield return Colors.White;
        yield return Colors.Gray;
        for (int hue = 0; hue < 360; hue += 15)
            foreach (double saturation in new[] { 0.3, 1 })
                foreach (double value in new[] { 0.15, 0.6, 1 })
                {
                    double Part(double shift)
                    {
                        double k = (shift + hue / 60.0) % 6;
                        return value * (1 - saturation * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)));
                    }
                    yield return Color.FromRgb((byte)(255 * Part(5)), (byte)(255 * Part(3)), (byte)(255 * Part(1)));
                }
    }

    private static IEnumerable<Look> LooksOf(Theme theme) =>
        from color in AnyColor()
        from light in new[] { false, true }
        from playing in new[] { false, true }
        select Look.Of(theme, new WindowsColors(color, light), playing, color);

    private static Color Over(Color top, Color below)
    {
        double a = top.A / 255.0;
        byte Mix(byte t, byte b) => (byte)Math.Round(t * a + b * (1 - a));
        return Color.FromRgb(Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B));
    }

    /// <summary>As in the guidelines for web pages, where text needs 4.5.</summary>
    private static double Contrast(Color a, Color b)
    {
        static double Light(Color c) => 0.2126 * c.ScR + 0.7152 * c.ScG + 0.0722 * c.ScB;
        var (x, y) = (Light(a), Light(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    public static TheoryData<string> AllThemes() => new(Themes.Select(t => t.ToString()));

    [Theory]
    [MemberData(nameof(AllThemes))]
    public void Everything_can_be_read_in_every_theme(string name)
    {
        var bad = new Dictionary<string, double>();
        foreach (var look in LooksOf(Enum.Parse<Theme>(name)))
            foreach (var body in new[] { look.Body.From, look.Body.Middle, look.Body.To })
            {
                void Check(Tone text, double least, Tone? on = null)
                {
                    var below = on is { } tone ? Over(look.Palette[tone].Color, body) : body;
                    double contrast = Contrast(Over(look.Palette[text].Color, below), below);
                    string what = $"{text} on {on?.ToString() ?? "the notch"}";
                    if (contrast < least && contrast < bad.GetValueOrDefault(what, 99)) bad[what] = Math.Round(contrast, 2);
                }
                Check(Tone.Ink, 7);
                Check(Tone.Pale, 7);
                Check(Tone.Ash, 4.5);
                Check(Tone.Weekend, 4.5);
                Check(Tone.Faint, 4.5);
                Check(Tone.Ink, 7, on: Tone.Smoke);
                Check(Tone.Ink, 4.5, on: Tone.SmokeHover);
                Check(Tone.Ash, 4.5, on: Tone.Smoke);
                Check(Tone.Ink, 7, on: Tone.Card);
                Check(Tone.Ash, 4.5, on: Tone.Card);
                Check(Tone.OnInk, 7, on: Tone.Ink);
                Check(Tone.KnobIcon, 3, on: Tone.Knob);
                Check(Tone.GreenText, 4.5);
                Check(Tone.OrangeText, 4.5);
                Check(Tone.Alert, 3);
                Check(Tone.Iris, 3);
            }
        Assert.Empty(bad);
    }

    [Fact]
    public void A_theme_that_this_version_does_not_know_is_black()
    {
        Assert.Equal(Theme.Black, Choices.ThemeOf(new Settings()));
        Assert.Equal(Theme.Graphite, Choices.ThemeOf(new Settings { Theme = "graphite" }));
        foreach (string? unknown in new[] { "Glass", "", "2", null }) Assert.Equal(Theme.Black, Choices.ThemeOf(new Settings { Theme = unknown! }));
    }

    [Fact]
    public void Some_themes_follow_windows_and_the_others_do_not()
    {
        Look In(Theme theme, bool light) => Look.Of(theme, new WindowsColors(Colors.Red, light), playing: false, cover: null);

        Assert.Equal(In(Theme.Black, false), In(Theme.Auto, light: false));
        Assert.Equal(In(Theme.Light, false), In(Theme.Auto, light: true));
        foreach (var theme in new[] { Theme.Black, Theme.Graphite, Theme.Light, Theme.Accent, Theme.Cover }) Assert.Equal(In(theme, false), In(theme, true));
    }

    [Fact]
    public void A_fade_keeps_its_direction_until_it_is_gone()
    {
        var (blue, black) = (Color.FromRgb(20, 40, 90), Colors.Black);
        var cover = new Fill(blue, Colors.Navy, black, Across: true);
        Assert.True(cover.Toward(new Fill(black, black, black), 0.5).Across);
        Assert.False(cover.Toward(Fill.Down(blue, black), 0.5).Across);
        Assert.True(new Fill(black, black, black).Toward(cover, 0.5).Across);
        Assert.Equal(cover, new Fill(black, black, black).Toward(cover, 1));
    }

    [Fact]
    public void The_hue_of_windows_stays_what_it_is()
    {
        var blue = Look.Of(Theme.Accent, new WindowsColors(Color.FromRgb(0x00, 0x63, 0xB1), false), false, null).Body.From;
        Assert.True(blue.B > 1.7 * blue.G && blue.G > 1.7 * blue.R, $"{blue}");
        var green = Look.Of(Theme.Accent, new WindowsColors(Color.FromRgb(0x10, 0x7C, 0x10), false), false, null).Body.From;
        Assert.True(green.G > 1.5 * green.R && green.G > 1.5 * green.B, $"{green}");
        var gray = Look.Of(Theme.Accent, new WindowsColors(Color.FromRgb(0x4C, 0x4A, 0x48), false), false, null).Body.From;
        Assert.InRange(gray.R - gray.B, 0, 4);
    }

    private static NotchView NewNotch()
    {
        var notch = new NotchView();
        notch.Motion.Manual = true;
        notch.ShowTime(new DateTime(2026, 12, 30, 9, 41, 0));
        notch.Motion.Finish();
        return notch;
    }

    /// <summary>Of the notch itself, near its lower edge at both ends.</summary>
    private static (Color Left, Color Right) BodyOf(NotchView notch)
    {
        notch.Measure(new Size(notch.Width, notch.Height));
        notch.Arrange(new Rect(0, 0, notch.Width, notch.Height));
        notch.UpdateLayout();
        var picture = new RenderTargetBitmap((int)notch.Width, (int)notch.Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(notch);
        Color At(double x)
        {
            var p = new byte[4];
            picture.CopyPixels(new Int32Rect((int)x, (int)notch.Outline.Bottom - 3, 1, 1), p, 4, 0);
            return Color.FromArgb(p[3], p[2], p[1], p[0]);
        }
        return (At(notch.Outline.Left + 22), At(notch.Outline.Right - 22));
    }

    private static readonly NowPlaying Song = new() { Title = "Song", Artist = "Someone", Playing = true, Accent = Color.FromRgb(0xBD, 0x41, 0xEF) };

    [Fact]
    public void A_theme_changes_everything_in_the_notch_at_once() => wpf.Run(() =>
    {
        var notch = NewNotch();
        Color ColorOf(TextBlock text) => ((SolidColorBrush)text.Foreground).Color;
        var white = ColorOf(notch.ClockMark);
        Assert.Equal((Colors.White, Colors.Black), (white, BodyOf(notch).Left));

        notch.ShowTheme(Theme.Light, WindowsColors.Default);
        notch.Motion.Step(1.0 / 60); // nothing of it may come later
        Assert.Equal(Palette.Light[Tone.Ink].Color, ColorOf(notch.ClockMark));
        Assert.Equal(Palette.Light[Tone.Ash].Color, ColorOf(notch.CalendarPage.DateText));
        Assert.Same(Palette.Light, Palette.Of(notch.SystemPage.Volume));
        Assert.True(BodyOf(notch).Left.R > 0xE0);

        notch.ShowTheme(Theme.Black, WindowsColors.Default);
        notch.Motion.Finish();
        Assert.Equal((Colors.White, Colors.Black), (ColorOf(notch.ClockMark), BodyOf(notch).Left));
        Assert.Single(notch.Resources.MergedDictionaries); // they must not pile up
    });

    [Fact]
    public void The_color_of_the_cover_comes_with_the_music_and_leaves_with_it() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowTheme(Theme.Cover, WindowsColors.Default);
        notch.Motion.Finish();
        Assert.Equal(Colors.Black, BodyOf(notch).Left);

        notch.ShowTrack(Song, inPill: true);
        notch.Motion.Step(1.0 / 60);
        var start = BodyOf(notch).Left;
        notch.Motion.Finish();
        var (left, right) = BodyOf(notch);
        Assert.True(start.B < left.B, "it should come in softly");
        Assert.True(left.B > left.G && left.R > left.G, $"{left} isn't purple");
        Assert.True(right.B < left.B, "it should fade towards the other end");

        // Paused music stays in the pill for a while, and so does its color
        notch.ShowTrack(Song with { Playing = false }, inPill: true);
        notch.Motion.Finish();
        Assert.Equal(left, BodyOf(notch).Left);
        notch.ShowTrack(Song with { Playing = false }, inPill: false);
        notch.Motion.Finish();
        Assert.Equal(Colors.Black, BodyOf(notch).Left);
    });

    [Fact]
    public void A_cover_without_a_color_makes_the_notch_gray() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowTheme(Theme.Cover, WindowsColors.Default);
        notch.ShowTrack(Song with { Accent = null }, inPill: true);
        notch.Motion.Finish();

        var c = BodyOf(notch).Left;
        Assert.True(c.R > 20 && Math.Abs(c.R - c.B) < 6, $"{c}");
    });
}
