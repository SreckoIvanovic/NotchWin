using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>A bar with a value from 0 to 1 that follows the mouse: a click jumps there and dragging keeps going.</summary>
internal abstract class DragBar : RangeBase
{
    protected DragBar()
    {
        Maximum = 1;
        Focusable = false;
    }

    /// <summary>While this is on, the owner should leave the value alone.</summary>
    public bool Dragging { get; private set; }

    /// <summary>The value was changed with the mouse; also raised over and over while dragging.</summary>
    public event Action<double>? Moved;

    /// <summary>The mouse let go.</summary>
    public event Action<double>? Released;

    protected virtual void MoveTo(double value)
    {
        Value = Math.Clamp(value, 0, 1);
        Moved?.Invoke(Value);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;
        if (!CaptureMouse()) return;
        Dragging = true;
        MoveTo(e.GetPosition(this).X / Math.Max(1, ActualWidth));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Dragging) MoveTo(e.GetPosition(this).X / Math.Max(1, ActualWidth));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (Dragging) ReleaseMouseCapture();
    }

    // Also raised when Windows takes the mouse away, e.g. for the lock screen: that ends the drag as well
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!Dragging) return;
        Dragging = false;
        InvalidateVisual();
        Released?.Invoke(Value);
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        InvalidateVisual();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RangeBaseAutomationPeer(this);

    /// <summary>The whole area takes the mouse, not just what is drawn.</summary>
    protected void DrawHitArea(DrawingContext dc) => dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
}
