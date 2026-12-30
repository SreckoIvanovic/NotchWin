using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

internal sealed class BatteryIcon : FrameworkElement
{
    public const int LowPercent = 20;

    private static readonly Geometry Bolt = Geometry.Parse("M13.4,-0.6 L8,7.2 H11.4 L10.2,12.6 L15.6,4.8 H12.2 Z");
    static BatteryIcon() => Bolt.Freeze();

    private (int Percent, bool PluggedIn, bool Saver) _state;

    public BatteryIcon()
    {
        Width = 26;
        Height = 12;
    }

    /// <param name="pluggedIn">Not only while it charges: many laptops stop at 80 %, and people want to see that the charger is in.</param>
    /// <param name="saver">Whether Windows is saving the battery.</param>
    public void Show(int percent, bool pluggedIn, bool saver)
    {
        // This is called every second, and drawing the same again would keep the graphics card awake
        if (_state == (percent, pluggedIn, saver)) return;
        _state = (percent, pluggedIn, saver);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (percent, pluggedIn, saver) = _state;
        var colors = Palette.Of(this);
        var outline = colors.Thin(Tone.Ink, 0.5);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // the inside takes the mouse, too
        dc.DrawRoundedRectangle(null, new Pen(outline, 1.1), new Rect(0.55, 0.55, 22.4, 10.9), 3.6, 3.6);
        dc.DrawRoundedRectangle(outline, null, new Rect(24.2, 4, 1.6, 4), 0.8, 0.8);
        double w = Math.Max(1.6, 18.9 * Math.Clamp(percent, 0, 100) / 100);
        double r = Math.Min(1.9, w / 2);
        var tone = pluggedIn ? Tone.Green : saver ? Tone.Yellow : percent <= LowPercent ? Tone.Alert : Tone.Ink;
        dc.DrawRoundedRectangle(colors[tone], null, new Rect(2.3, 2.3, w, 7.4), r, r);
        if (!pluggedIn) return;
        dc.DrawGeometry(null, new Pen(colors[Tone.Gap], 1.8) { LineJoin = PenLineJoin.Round }, Bolt);
        dc.DrawGeometry(colors[Tone.Ink], null, Bolt);
    }
}
