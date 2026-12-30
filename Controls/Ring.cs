using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>How much there is of something, as a ring. It starts at the top and runs like a clock.</summary>
internal sealed class Ring : FrameworkElement
{
    private double _part;
    private Tone _color = Tone.Ink;

    public double Thickness { get; set; } = 3;

    public Tone Color
    {
        get => _color;
        set { if (_color != value) { _color = value; InvalidateVisual(); } }
    }

    /// <summary>0 to 1.</summary>
    public double Part
    {
        get => _part;
        set
        {
            value = Math.Clamp(value, 0, 1);
            if (_part == value) return;
            _part = value;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var colors = Palette.Of(this);
        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2, angle = Part * 2 * Math.PI;
        if (r <= 0) return;
        dc.DrawEllipse(null, new Pen(colors.Thin(Color, 0.28), Thickness), middle, r, r);
        var pen = new Pen(colors[Color], Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (Part >= 0.999) dc.DrawEllipse(null, pen, middle, r, r); // an arc can't end where it starts
        else if (Part > 0)
        {
            var arc = new StreamGeometry();
            using (var c = arc.Open())
            {
                c.BeginFigure(new Point(middle.X, middle.Y - r), isFilled: false, isClosed: false);
                c.ArcTo(new Point(middle.X + r * Math.Sin(angle), middle.Y - r * Math.Cos(angle)), new Size(r, r), 0, Part > 0.5, SweepDirection.Clockwise, true, false);
            }
            arc.Freeze();
            dc.DrawGeometry(null, pen, arc);
        }
    }
}
