using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>What a banner of the notch itself has in place of the icon of an app.</summary>
internal static class Tile
{
    private const double Side = 40;

    /// <param name="glyph">A character of the icon font.</param>
    public static ImageSource Of(string glyph, Color color)
    {
        var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Icons, 21, Brushes.White, pixelsPerDip: 1);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRectangle(Ink.Of(color), null, new Rect(0, 0, Side, Side));
            dc.DrawText(text, new Point((Side - text.Width) / 2, (Side - text.Height) / 2));
        }
        var picture = new DrawingImage(drawing);
        picture.Freeze();
        return picture;
    }
}
