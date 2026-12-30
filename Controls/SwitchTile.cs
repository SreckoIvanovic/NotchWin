using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>A switch the size of a card: its icon lights up while it is on, and next to it are its name and how it is doing.</summary>
internal sealed class SwitchTile : ToggleButton
{
    private const double Corner = 22, Circle = 43, Gap = 12, TextLeft = 68, IconSize = 19;
    private static readonly ScaleTransform Pushed = new(0.97, 0.97);
    static SwitchTile() => Pushed.Freeze();

    private string _state = "";
    private double _lit, _end = 16;

    public SwitchTile()
    {
        Template = null; // it draws itself
        Focusable = false;
        RenderTransformOrigin = new Point(0.5, 0.5);
    }

    public string Label { get; set; } = "";

    /// <summary>A letter of the icon font. Without one it is a battery that is half empty.</summary>
    public string Icon { get; set; } = "";

    /// <summary>How much room its words leave at the right end, where a button can lie on the tile.</summary>
    public double End
    {
        get => _end;
        set
        {
            if (_end == value) return;
            _end = value;
            InvalidateVisual();
        }
    }

    /// <summary>Of the circle while the switch is on.</summary>
    public Tone Color { get; set; }

    /// <summary>Of the icon while the switch is on.</summary>
    public Brush IconColor { get; set; } = Brushes.White;

    /// <summary>Someone wants to have it on or off. It is up to the owner to do that and to show it.</summary>
    public event Action<bool>? Switched;

    /// <summary>How far the light has come on, 0 to 1.</summary>
    public double Lit
    {
        get => _lit;
        set
        {
            value = Math.Clamp(value, 0, 1);
            if (_lit == value) return;
            _lit = value;
            InvalidateVisual();
        }
    }

    /// <param name="on">Null when there is nothing to switch.</param>
    /// <param name="state">What it says under the name.</param>
    public void Show(bool? on, string state)
    {
        IsEnabled = on != null;
        IsChecked = on == true;
        if (state == _state) return;
        _state = state;
        AutomationProperties.SetHelpText(this, state);
        InvalidateVisual();
    }

    // Also what a screen reader does. The look follows once it is really on
    protected override void OnToggle() => Switched?.Invoke(IsChecked != true);

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsMouseOverProperty || e.Property == IsEnabledProperty) InvalidateVisual();
    }

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        RenderTransform = IsPressed ? Pushed : Transform.Identity;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var colors = Palette.Of(this);
        dc.DrawRoundedRectangle(colors[IsMouseOver && IsEnabled ? Tone.CardHover : Tone.Card], null, new Rect(RenderSize), Corner, Corner);
        if (!IsEnabled) dc.PushOpacity(0.45);

        var middle = new Point(Gap + Circle / 2, ActualHeight / 2);
        Fade(colors[Tone.Knob], colors[Tone.KnobIcon], 1 - Lit, circleOpacity: 1);
        Fade(colors[Color], IconColor, Lit, circleOpacity: Lit);
        // The dark circle stays under the bright one, or both would let the card shine through halfway
        void Fade(Brush circle, Brush icon, double opacity, double circleOpacity)
        {
            if (opacity <= 0) return;
            dc.PushOpacity(circleOpacity);
            dc.DrawEllipse(circle, null, middle, Circle / 2, Circle / 2);
            dc.Pop();
            dc.PushOpacity(opacity);
            DrawIcon(dc, icon, middle);
            dc.Pop();
        }

        Write(Label, Ink.SemiBold, 14, colors[Tone.Ink], 14);
        Write(_state, Ink.Regular, 12.5, colors[Tone.Ash], 34);
        void Write(string text, Typeface face, double size, Brush brush, double top)
        {
            var t = Ink.Write(text, face, size, brush, this);
            (t.MaxTextWidth, t.MaxLineCount, t.Trimming) = (Math.Max(1, ActualWidth - TextLeft - End), 1, TextTrimming.CharacterEllipsis);
            dc.DrawText(t, new Point(TextLeft, top));
        }
        if (!IsEnabled) dc.Pop();
    }

    private void DrawIcon(DrawingContext dc, Brush brush, Point middle)
    {
        if (Icon.Length > 0)
        {
            var icon = Ink.Write(Icon, Ink.Icons, IconSize, brush, this);
            dc.DrawText(icon, new Point(middle.X - icon.Width / 2, middle.Y - icon.Height / 2));
            return;
        }
        const double width = 23, height = 11, scale = IconSize / 18;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, middle.X - width * scale / 2, middle.Y - height * scale / 2));
        dc.DrawRoundedRectangle(null, new Pen(brush, 1.4), new Rect(0.7, 0.7, 19.6, 9.6), 3.2, 3.2);
        dc.DrawRoundedRectangle(brush, null, new Rect(21.4, 3.6, 1.6, 3.8), 0.8, 0.8);
        dc.DrawRoundedRectangle(brush, null, new Rect(2.8, 2.8, 7, 5.4), 1.4, 1.4);
        dc.Pop();
    }
}
