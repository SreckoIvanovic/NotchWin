using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>A thin bar that shows how full something is.</summary>
internal sealed class Meter : FrameworkElement
{
    private double _part;

    public Meter() => Height = 5;

    /// <summary>Of the full part.</summary>
    public Tone Color { get; private set; }

    /// <param name="part">0 to 1.</param>
    public void Show(double part, Tone color)
    {
        if (_part == part && Color == color) return;
        (_part, Color) = (part, color);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double r = ActualHeight / 2;
        var colors = Palette.Of(this);
        dc.DrawRoundedRectangle(colors[Tone.Groove], null, new Rect(RenderSize), r, r);
        if (_part > 0) dc.DrawRoundedRectangle(colors[Color], null, new Rect(0, 0, Math.Max(2 * r, Math.Min(1, _part) * ActualWidth), 2 * r), r, r);
    }
}

/// <summary>The last minute of a percentage; now is at the right edge.</summary>
internal sealed class Sparkline : FrameworkElement
{
    private double[] _values = Array.Empty<double>();
    private int _capacity = 2;

    /// <param name="capacity">How many values fill the whole width.</param>
    public void Show(IEnumerable<int> percents, int capacity)
    {
        (_values, _capacity) = (percents.Select(p => p / 100.0).ToArray(), capacity);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, bottom = h - 1, step = w / (_capacity - 1);
        var colors = Palette.Of(this);
        dc.DrawLine(new Pen(colors[Tone.Groove], 1), new Point(0, h - 0.5), new Point(w, h - 0.5));
        if (_values.Length < 2) return;

        Point At(int i) => new(w - (_values.Length - 1 - i) * step, bottom - 1 - Math.Clamp(_values[i], 0, 1) * (bottom - 3));
        var points = Enumerable.Range(0, _values.Length).Select(At).ToArray();
        var area = new LinearGradientBrush(colors.Thin(Tone.Iris, 0.38).Color, colors.Thin(Tone.Iris, 0).Color, 90);
        var line = new Pen(colors[Tone.Iris], 1.8) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(area, null, Curve.Under(points, bottom));
        dc.DrawGeometry(null, line, Curve.Through(points));
    }
}
