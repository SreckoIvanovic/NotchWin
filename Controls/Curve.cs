using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>Smooth lines through points that go from left to right.</summary>
internal static class Curve
{
    public static Geometry Through(Point[] points) => Draw(points, null);

    /// <summary>The area between the line and a level beneath it.</summary>
    public static Geometry Under(Point[] points, double bottom) => Draw(points, bottom);

    private static Geometry Draw(Point[] p, double? bottom)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            if (bottom is { } start)
            {
                c.BeginFigure(new Point(p[0].X, start), true, true);
                c.LineTo(p[0], false, true);
            }
            else c.BeginFigure(p[0], false, false);

            var slope = Slopes(p);
            for (int i = 0; i < p.Length - 1; i++)
            {
                double third = (p[i + 1].X - p[i].X) / 3;
                c.BezierTo(new Point(p[i].X + third, p[i].Y + slope[i] * third),
                    new Point(p[i + 1].X - third, p[i + 1].Y - slope[i + 1] * third), p[i + 1], true, true);
            }
            if (bottom is { } end) c.LineTo(new Point(p[^1].X, end), false, true);
        }
        g.Freeze();
        return g;
    }

    /// <summary>
    /// How steep the line is at each point. It never swings past a value, which would show a temperature that nobody
    /// predicted (monotone cubic interpolation).
    /// </summary>
    internal static double[] Slopes(Point[] p)
    {
        var slope = new double[p.Length];
        if (p.Length < 2) return slope;
        double Step(int i) => (p[i + 1].Y - p[i].Y) / (p[i + 1].X - p[i].X);
        slope[0] = Step(0);
        slope[^1] = Step(p.Length - 2);
        for (int i = 1; i < p.Length - 1; i++)
        {
            double a = Step(i - 1), b = Step(i);
            slope[i] = a * b <= 0 ? 0 : 2 * a * b / (a + b);
        }
        return slope;
    }
}
