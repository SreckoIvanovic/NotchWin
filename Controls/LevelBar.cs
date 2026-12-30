using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>A wide slider that carries its own icon, name and value. The text turns dark where the bar is filled.</summary>
internal sealed class LevelBar : DragBar
{
    private const double Corner = 14, IconEnd = 40;
    private static readonly Brush Track = Ink.Of(0x1F1F23), Fill = Ink.Of(0xFFFFFF), DimFill = Ink.Of(0x6E6E77);
    private static readonly Brush OnTrack = Ink.Of(0xFFFFFF), OnFill = Ink.Of(0x000000);

    public string Label { get; set; } = "";

    public string Icon
    {
        get => _icon;
        set { if (_icon != value) { _icon = value; InvalidateVisual(); } }
    }
    private string _icon = "";

    /// <summary>Switched off without losing its level, like muted sound.</summary>
    public bool Off
    {
        get => _off;
        set { if (_off != value) { _off = value; InvalidateVisual(); } }
    }
    private bool _off;

    /// <summary>Raised when the icon is clicked. Without a listener the icon is just a part of the slider.</summary>
    public event Action? IconClicked;

    private double _wheel;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (IconClicked != null && e.GetPosition(this).X < IconEnd)
        {
            e.Handled = true;
            IconClicked();
            return;
        }
        base.OnMouseLeftButtonDown(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        e.Handled = true;
        // Touchpads send many small steps
        _wheel += e.Delta / 120.0;
        int steps = (int)_wheel;
        if (steps == 0) return;
        _wheel -= steps;
        MoveTo(Math.Round(Value + steps * SmallChange, 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, x = Math.Clamp(Value, 0, 1) * w;
        var box = new Rect(0, 0, w, h);
        dc.DrawRoundedRectangle(Track, null, box, Corner, Corner);
        Write(dc, OnTrack);
        if (x < 0.5) return;
        dc.PushClip(new RectangleGeometry(box, Corner, Corner));
        dc.DrawRectangle(Off ? DimFill : Fill, null, new Rect(0, 0, x, h));
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, x, h)));
        Write(dc, OnFill);
        dc.Pop();
        dc.Pop();
    }

    private void Write(DrawingContext dc, Brush brush)
    {
        void Put(FormattedText t, double x) => dc.DrawText(t, new Point(x, (ActualHeight - t.Height) / 2));
        var icon = Ink.Write(Icon, Ink.Icons, 16, brush, this);
        Put(icon, 24 - icon.Width / 2);
        Put(Ink.Write(Label, Ink.SemiBold, 13, brush, this), IconEnd);
        var value = Ink.Write(Off ? "Off" : $"{Math.Round(Value * 100)}%", Ink.SemiBold, 13, brush, this);
        Put(value, ActualWidth - 15 - value.Width);
    }
}
