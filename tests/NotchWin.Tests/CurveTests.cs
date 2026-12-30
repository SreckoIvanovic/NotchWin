using System.Windows;
using NotchWin.Controls;

namespace NotchWin.Tests;

public class CurveTests
{
    [Fact]
    public void The_line_never_swings_past_a_value()
    {
        // A sudden jump is where an ordinary smooth curve would show temperatures that nobody predicted
        var points = new[] { 0.0, 0, 0, 40, 40, 38, 10 }.Select((y, i) => new Point(i * 47, y)).ToArray();

        var bounds = Curve.Through(points).Bounds;

        Assert.True(bounds.Top >= -0.01 && bounds.Bottom <= 40.01, bounds.ToString());
        Assert.Equal((0.0, 6 * 47.0), (bounds.Left, bounds.Right));
    }

    [Fact]
    public void Peaks_and_plateaus_are_flat()
    {
        var slopes = Curve.Slopes(new[] { new Point(0, 0), new Point(10, 20), new Point(20, 5), new Point(30, 5) });

        Assert.Equal(new[] { 2.0, 0, 0, 0 }, slopes);
    }
}
