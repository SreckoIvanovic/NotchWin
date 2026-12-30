using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>A thin bar that shows how full something is.</summary>
internal sealed class Meter : FrameworkElement
{
    private static readonly Brush Rest = Ink.Of(0x2C2C31);
    private double _part;
    private Brush _color = Brushes.White;

    public Meter() => Height = 5;

    /// <param name="part">0 to 1.</param>
    public void Show(double part, Brush color)
    {
        if (_part == part && _color == color) return;
        (_part, _color) = (part, color);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double r = ActualHeight / 2;
        dc.DrawRoundedRectangle(Rest, null, new Rect(RenderSize), r, r);
        if (_part > 0) dc.DrawRoundedRectangle(_color, null, new Rect(0, 0, Math.Max(2 * r, Math.Min(1, _part) * ActualWidth), 2 * r), r, r);
    }
}

/// <summary>The last minute of a percentage; now is at the right edge.</summary>
internal sealed class Sparkline : FrameworkElement
{
    private static readonly Color Line = Ink.Color(0x7C96FF);
    private static readonly Pen Stroke = new(Ink.Of(Line), 1.8) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    private static readonly Brush Area = new LinearGradientBrush(Ink.Color(0x7C96FF, 0.38), Ink.Color(0x7C96FF, 0), 90);
    private static readonly Pen Floor = new(Ink.Of(0x2C2C31), 1);

    static Sparkline()
    {
        Stroke.Freeze();
        Area.Freeze();
        Floor.Freeze();
    }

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
        dc.DrawLine(Floor, new Point(0, h - 0.5), new Point(w, h - 0.5));
        if (_values.Length < 2) return;

        Point At(int i) => new(w - (_values.Length - 1 - i) * step, bottom - 1 - Math.Clamp(_values[i], 0, 1) * (bottom - 3));
        var points = Enumerable.Range(0, _values.Length).Select(At).ToArray();
        dc.DrawGeometry(Area, null, Curve.Under(points, bottom));
        dc.DrawGeometry(null, Stroke, Curve.Through(points));
    }
}
