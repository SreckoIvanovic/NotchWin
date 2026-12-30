using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>The position in a track. It gets thicker under the mouse, when it can be moved.</summary>
internal sealed class Scrubber : DragBar
{
    public Scrubber()
    {
        Height = 20;
        IsEnabledChanged += (_, _) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        DrawHitArea(dc);
        bool active = IsEnabled && (IsMouseOver || Dragging);
        double thick = active ? 6 : 4, y = (ActualHeight - thick) / 2, r = thick / 2;
        double x = Math.Clamp(Value, 0, 1) * ActualWidth;
        var played = Palette.Of(this)[Tone.Ink];
        dc.DrawRoundedRectangle(Palette.Of(this)[Tone.Track], null, new Rect(0, y, ActualWidth, thick), r, r);
        if (x > 0)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, y, x, thick)));
            dc.DrawRoundedRectangle(played, null, new Rect(0, y, Math.Max(x, thick), thick), r, r);
            dc.Pop();
        }
        if (active) dc.DrawEllipse(played, null, new Point(Math.Clamp(x, 7, Math.Max(7, ActualWidth - 7)), ActualHeight / 2), 7, 7);
    }
}
