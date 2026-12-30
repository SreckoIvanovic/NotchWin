using System.Windows;
using System.Windows.Media;
using NotchWin.Controls;

namespace NotchWin;

/// <summary>What a color is for. XAML has the brushes under the same names.</summary>
internal enum Tone
{
    /// <summary>Text, icons and everything that is filled: the opposite of the notch itself.</summary>
    Ink,
    /// <summary>What is written on something that is filled.</summary>
    OnInk,
    /// <summary>The thin line around a shape that lies on another one, as if the notch showed through.</summary>
    Gap,

    // Text that matters less and less
    Pale, Ash, Weekend, Faint,

    /// <summary>Buttons, and rows under the mouse.</summary>
    Smoke,
    SmokeHover,
    Card, CardHover,
    /// <summary>What lies on a card, like the circle of a switch that is off.</summary>
    Knob,
    KnobIcon,
    /// <summary>Behind the icon of the open tab, and the empty part of a meter.</summary>
    Groove,
    /// <summary>The empty part of a slider.</summary>
    Track,
    /// <summary>The filled part of a slider that is switched off.</summary>
    Muted,
    /// <summary>Around the place to drop files at.</summary>
    Dash,
    Thumb, ThumbHover,

    Iris, Green, Alert, Blue, Orange, Yellow,
    GreenText, OrangeText,

    CloudTop, CloudBottom, StormTop, StormBottom, MoonTop, MoonBottom, Rain, Snow, Mist,
}

/// <summary>
/// The colors of what is in the notch. XAML asks for them with DynamicResource and the name of the <see cref="Tone"/>, and
/// what draws itself asks <see cref="Of"/>. Both follow at once when the notch gets another palette with <see cref="UseIn"/>.
/// </summary>
internal sealed class Palette
{
    // Black is a hole in the screen: the only light comes from what is in it. Clear is for a notch with a color of its own,
    // so its grays are white that lets the color through
    private static readonly (Tone Tone, uint Black, uint Graphite, uint Light, uint Clear)[] Table =
    {
        (Tone.Ink, 0xFFFFFFFF, 0xFFFFFFFF, 0xFF131316, 0xFFFFFFFF),
        (Tone.OnInk, 0xFF000000, 0xFF1C1C1F, 0xFFF7F7FA, 0xFF121216),
        (Tone.Gap, 0xFF000000, 0xFF2A2A2E, 0xFFF1F1F5, 0x00000000),
        (Tone.Pale, 0xFFD2D2D8, 0xFFD2D2D8, 0xFF36363C, 0xD9FFFFFF),
        (Tone.Ash, 0xFFA6A6AE, 0xFFB9B9C1, 0xFF5F5F68, 0xB2FFFFFF),
        (Tone.Weekend, 0xFF9A9AA3, 0xFFADADB6, 0xFF62626B, 0x99FFFFFF),
        (Tone.Faint, 0xFF7E7E87, 0xFF96969F, 0xFF70707A, 0x8CFFFFFF),
        (Tone.Smoke, 0xFF1F1F23, 0xFF3C3C42, 0xFFDFDFE6, 0x24FFFFFF),
        (Tone.SmokeHover, 0xFF303036, 0xFF4B4B52, 0xFFD4D4DC, 0x38FFFFFF),
        (Tone.Card, 0xFF1B1B1E, 0xFF39393F, 0xFFFFFFFF, 0x1DFFFFFF),
        (Tone.CardHover, 0xFF26262A, 0xFF44444A, 0xFFFAFAFC, 0x2EFFFFFF),
        (Tone.Knob, 0xFF34343A, 0xFF55555C, 0xFFE3E3E9, 0x2EFFFFFF),
        (Tone.KnobIcon, 0xFFC4C4CB, 0xFFC4C4CB, 0xFF55555E, 0xEBFFFFFF),
        (Tone.Groove, 0xFF2C2C31, 0xFF4A4A51, 0xFFDADAE1, 0x33FFFFFF),
        (Tone.Track, 0xFF3A3A40, 0xFF5A5A62, 0xFFCFCFD7, 0x3DFFFFFF),
        (Tone.Muted, 0xFF6E6E77, 0xFF8A8A93, 0xFF7D7D86, 0x73FFFFFF),
        (Tone.Dash, 0xFF55555E, 0xFF74747D, 0xFFA5A5AE, 0x66FFFFFF),
        (Tone.Thumb, 0x55FFFFFF, 0x55FFFFFF, 0x55000000, 0x55FFFFFF),
        (Tone.ThumbHover, 0xAAFFFFFF, 0xAAFFFFFF, 0x99000000, 0xAAFFFFFF),

        (Tone.Iris, 0xFF7C96FF, 0xFF7C96FF, 0xFF4F66E8, 0xFF7C96FF),
        (Tone.Green, 0xFF32D74B, 0xFF32D74B, 0xFF1FA83A, 0xFF32D74B),
        (Tone.Alert, 0xFFFF453A, 0xFFFF453A, 0xFFE5342B, 0xFFFF453A),
        (Tone.Blue, 0xFF0A84FF, 0xFF0A84FF, 0xFF0A7AFF, 0xFF0A84FF),
        (Tone.Orange, 0xFFFF9F0A, 0xFFFF9F0A, 0xFFF58F00, 0xFFFF9F0A),
        (Tone.Yellow, 0xFFFFD60A, 0xFFFFD60A, 0xFFF2BE00, 0xFFFFD60A),
        // As thin as letters are, they need more contrast on a light notch
        (Tone.GreenText, 0xFF32D74B, 0xFF32D74B, 0xFF12802B, 0xFF32D74B),
        (Tone.OrangeText, 0xFFFF9F0A, 0xFFFF9F0A, 0xFFB85F00, 0xFFFF9F0A),

        (Tone.CloudTop, 0xFFFFFFFF, 0xFFFFFFFF, 0xFFB4C4DE, 0xFFFFFFFF),
        (Tone.CloudBottom, 0xFFBFC9DC, 0xFFBFC9DC, 0xFF8798B6, 0xFFBFC9DC),
        (Tone.StormTop, 0xFFD5DBE8, 0xFFD5DBE8, 0xFFA9B5CA, 0xFFD5DBE8),
        (Tone.StormBottom, 0xFF8893AB, 0xFF8893AB, 0xFF74809A, 0xFF8893AB),
        (Tone.MoonTop, 0xFFF3F1FF, 0xFFF3F1FF, 0xFFAEB3EA, 0xFFF3F1FF),
        (Tone.MoonBottom, 0xFFAEB3EA, 0xFFAEB3EA, 0xFF7A81D2, 0xFFAEB3EA),
        (Tone.Rain, 0xFF5CB8FF, 0xFF5CB8FF, 0xFF2E93E6, 0xFF5CB8FF),
        (Tone.Snow, 0xFFDCF0FF, 0xFFDCF0FF, 0xFF7DB2DC, 0xFFDCF0FF),
        (Tone.Mist, 0xFFA9B2C1, 0xFFA9B2C1, 0xFF8A94A6, 0xFFA9B2C1),
    };

    public static readonly Palette
        Black = new(row => row.Black),
        Graphite = new(row => row.Graphite),
        Light = new(row => row.Light),
        Clear = new(row => row.Clear);

    private static readonly DependencyProperty InUse = DependencyProperty.RegisterAttached(nameof(InUse), typeof(Palette), typeof(Palette),
        new FrameworkPropertyMetadata(Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly SolidColorBrush[] _brushes = new SolidColorBrush[Enum.GetValues<Tone>().Length];
    private readonly ResourceDictionary _named = new();

    private Palette(Func<(Tone Tone, uint Black, uint Graphite, uint Light, uint Clear), uint> theme)
    {
        foreach (var row in Table) _named[row.Tone.ToString()] = _brushes[(int)row.Tone] = Ink.Of(Ink.FromArgb(theme(row)));
    }

    public SolidColorBrush this[Tone tone] => _brushes[(int)tone];

    /// <summary>The same color with some of what is behind it.</summary>
    public SolidColorBrush Thin(Tone tone, double opacity)
    {
        var c = this[tone].Color;
        c.A = (byte)Math.Round(c.A * opacity);
        return Ink.Of(c);
    }

    /// <summary>
    /// A color that was made to shine on black, such as that of a cover. On a light notch it gets darker until it stands out
    /// there as well.
    /// </summary>
    /// <param name="most">How bright it may be, 0 to 1.</param>
    public Color Adapt(Color c, double most = 0.55)
    {
        double luma = CoverColor.Luma(c.R, c.G, c.B) / 255;
        if (this != Light || luma <= most) return c;
        byte Less(byte x) => (byte)Math.Round(x * most / luma);
        return Color.FromRgb(Less(c.R), Less(c.G), Less(c.B));
    }

    /// <summary>The colors that an element is drawn with.</summary>
    public static Palette Of(DependencyObject element) => (Palette)element.GetValue(InUse);

    /// <summary>What XAML does with DynamicResource: the element gets the color and follows it from theme to theme.</summary>
    public static void Paint(FrameworkElement element, DependencyProperty property, Tone tone) => element.SetResourceReference(property, tone.ToString());

    /// <summary>Gives an element and everything in it these colors.</summary>
    public void UseIn(FrameworkElement element)
    {
        var before = Of(element);
        if (before == this) return;
        element.SetValue(InUse, this);
        element.Resources.MergedDictionaries.Remove(before._named);
        element.Resources.MergedDictionaries.Add(_named);
    }

    /// <summary>For whatever isn't in a notch, such as the settings.</summary>
    internal static ResourceDictionary Everywhere => Black._named;
}

/// <summary>Theme.xaml starts with these.</summary>
internal sealed class DefaultPalette : ResourceDictionary
{
    public DefaultPalette() => MergedDictionaries.Add(Palette.Everywhere);
}
