using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

internal sealed class BatteryIcon : FrameworkElement
{
    public const int LowPercent = 20;

    private static readonly Pen Outline = new(Ink.Of(0xFFFFFF, 0.5), 1.1);
    private static readonly Pen Gap = new(Brushes.Black, 1.8) { LineJoin = PenLineJoin.Round };
    private static readonly Brush Normal = Ink.Of(0xFFFFFF), Good = Ink.Of(0x32D74B), Low = Ink.Of(0xFF453A), Saving = Ink.Of(0xFFD60A);
    private static readonly Geometry Bolt = Geometry.Parse("M13.4,-0.6 L8,7.2 H11.4 L10.2,12.6 L15.6,4.8 H12.2 Z");

    static BatteryIcon()
    {
        Outline.Freeze();
        Gap.Freeze();
        Bolt.Freeze();
    }

    private (int Percent, bool Charging, bool Saver) _state;

    public BatteryIcon()
    {
        Width = 26;
        Height = 12;
    }

    /// <param name="saver">Whether Windows is saving the battery.</param>
    public void Show(int percent, bool charging, bool saver)
    {
        // This is called every second, and drawing the same again would keep the graphics card awake
        if (_state == (percent, charging, saver)) return;
        _state = (percent, charging, saver);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (percent, charging, saver) = _state;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // the inside takes the mouse, too
        dc.DrawRoundedRectangle(null, Outline, new Rect(0.55, 0.55, 22.4, 10.9), 3.6, 3.6);
        dc.DrawRoundedRectangle(Outline.Brush, null, new Rect(24.2, 4, 1.6, 4), 0.8, 0.8);
        double w = Math.Max(1.6, 18.9 * Math.Clamp(percent, 0, 100) / 100);
        double r = Math.Min(1.9, w / 2);
        dc.DrawRoundedRectangle(saver ? Saving : charging ? Good : percent <= LowPercent ? Low : Normal, null, new Rect(2.3, 2.3, w, 7.4), r, r);
        if (!charging) return;
        dc.DrawGeometry(null, Gap, Bolt);
        dc.DrawGeometry(Normal, null, Bolt);
    }
}
