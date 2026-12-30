using System.Windows;
using System.Windows.Media;

namespace NotchWin;

/// <summary>
/// The outline of the notch. At the top two small ears run into the edge of the screen, as if the notch were cut out of
/// it. The bottom corners start to bend early and gradually, like those of a phone, where a plain arc bends all at once.
/// </summary>
internal static class NotchShape
{
    // How far a corner of radius 1 reaches along the edges
    private const double Reach = 1.52866483;
    private const double Arc = 0.5522847;

    public static Geometry Create(double left, double width, double height, double corner, double ear)
    {
        double right = left + width;
        ear = Math.Clamp(ear, 0, height / 3);
        // A small notch has no room for the whole curve
        double r = Math.Min(corner, Math.Min(height - ear, width / 2) / Reach);

        var shape = new StreamGeometry();
        using (var c = shape.Open())
        {
            c.BeginFigure(new Point(left - ear, 0), isFilled: true, isClosed: true);
            c.BezierTo(new Point(left - ear + Arc * ear, 0), new Point(left, ear - Arc * ear), new Point(left, ear), true, true);
            Corner(c, r, (along, across) => new Point(left + across, height - along));
            Corner(c, r, (along, across) => new Point(right - along, height - across));
            c.LineTo(new Point(right, ear), true, true);
            c.BezierTo(new Point(right, ear - Arc * ear), new Point(right + ear - Arc * ear, 0), new Point(right + ear, 0), true, true);
        }
        shape.Freeze();
        return shape;
    }

    /// <param name="at">A point at a distance from the corner along the edge it comes from, and along the one it goes to.</param>
    private static void Corner(StreamGeometryContext c, double r, Func<double, double, Point> at)
    {
        Point P(double along, double across) => at(along * r, across * r);
        c.LineTo(P(Reach, 0), true, true);
        c.BezierTo(P(1.08849323, 0), P(0.86840689, 0), P(0.66993427, 0.06549600), true, true);
        c.LineTo(P(0.63149399, 0.07491100), true, true);
        c.BezierTo(P(0.37282392, 0.16905899), P(0.16906013, 0.37282401), P(0.07491176, 0.63149399), true, true);
        c.BezierTo(P(0, 0.86840701), P(0, 1.08849299), P(0, Reach), true, true);
    }
}
