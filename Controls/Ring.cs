using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>How much there is of something, as a ring. It starts at the top and runs like a clock.</summary>
internal sealed class Ring : FrameworkElement
{
    public static readonly DependencyProperty PartProperty = DependencyProperty.Register(nameof(Part), typeof(double), typeof(Ring),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, null, (_, part) => Math.Clamp((double)part, 0, 1)));

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(Tone), typeof(Ring),
        new FrameworkPropertyMetadata(Tone.Ink, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Thickness { get; set; } = 3;

    public Tone Color { get => (Tone)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    /// <summary>0 to 1.</summary>
    public double Part { get => (double)GetValue(PartProperty); set => SetValue(PartProperty, value); }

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
