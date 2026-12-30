using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NotchWin.Controls;

/// <summary>A row of tiles that can be dragged into another order, or moved with Ctrl and the arrow keys.</summary>
internal sealed class TilePicker : Panel
{
    private const double Gap = 8;
    private static readonly Duration Slide = TimeSpan.FromMilliseconds(180);

    private List<UIElement> _order = new();
    private List<UIElement>? _orderBefore; // only while a tile is being dragged
    private UIElement? _grabbed;
    private double _start, _grip;

    /// <remarks>The numbers for the Tab key count in here only, or it would come here first and then go back to the top of the window.</remarks>
    public TilePicker() => KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);

    /// <summary>People have moved a tile.</summary>
    public event Action? Reordered;

    /// <summary>The tiles from left to right.</summary>
    public IReadOnlyList<UIElement> Order
    {
        get => _order;
        set
        {
            if (value.SequenceEqual(_order)) return;
            _order = value.ToList();
            Number();
            InvalidateArrange();
        }
    }

    protected override Size MeasureOverride(Size available)
    {
        // Those that nobody has put into an order yet are in the one they were added in
        if (_order.Count != InternalChildren.Count) { _order = InternalChildren.Cast<UIElement>().ToList(); Number(); }
        double width = 0, height = 0;
        foreach (UIElement tile in InternalChildren)
        {
            tile.Measure(available);
            width += tile.DesiredSize.Width + Gap;
            height = Math.Max(height, tile.DesiredSize.Height);
        }
        return new Size(Math.Max(0, width - Gap), height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        foreach (var tile in _order) tile.Arrange(new Rect(new Point(PlaceOf(tile), 0), tile.DesiredSize));
        return size;
    }

    private double PlaceOf(UIElement tile) => _order.TakeWhile(t => t != tile).Sum(t => t.DesiredSize.Width + Gap);

    /// <summary>The Tab key goes from left to right, too.</summary>
    private void Number()
    {
        for (int i = 0; i < _order.Count; i++) KeyboardNavigation.SetTabIndex(_order[i], i);
    }

    /// <summary>Puts a tile somewhere else. The others make room, each from where it can be seen right now.</summary>
    private void Move(UIElement tile, int to)
    {
        int from = _order.IndexOf(tile);
        to = Math.Clamp(to, 0, _order.Count - 1);
        if (from == to) return;
        var before = _order.ToDictionary(t => t, t => PlaceOf(t) + ShiftOf(t).X);
        _order.RemoveAt(from);
        _order.Insert(to, tile);
        Number();
        InvalidateArrange();
        foreach (var t in _order.Where(t => t != _grabbed)) SlideHome(t, before[t] - PlaceOf(t));
    }

    private static TranslateTransform ShiftOf(UIElement tile)
    {
        if (tile.RenderTransform is not TranslateTransform { IsFrozen: false } shift) tile.RenderTransform = shift = new TranslateTransform();
        return shift;
    }

    private static void SlideHome(UIElement tile, double from)
    {
        if (Math.Abs(from) < 0.5 || !SystemParameters.ClientAreaAnimation) from = 0;
        ShiftOf(tile).BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(from, 0, Slide) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <param name="x">Where the mouse went down.</param>
    internal void Grab(UIElement? tile, double x)
    {
        (_grabbed, _start) = (tile, x);
        if (tile != null) _grip = x - PlaceOf(tile);
    }

    /// <returns>False as long as it could still be a click.</returns>
    internal bool DragTo(double x)
    {
        if (_grabbed is not { } tile) return false;
        if (_orderBefore == null)
        {
            if (Math.Abs(x - _start) < SystemParameters.MinimumHorizontalDragDistance) return false;
            _orderBefore = _order.ToList();
            SetZIndex(tile, 1);
        }
        double width = tile.DesiredSize.Width, left = Math.Clamp(x - _grip, 0, Math.Max(0, DesiredSize.Width - Margin.Left - Margin.Right - width));
        // It takes the place of the one that its middle is over
        double middle = left + width / 2, end = 0;
        int to = 0;
        while (to < _order.Count - 1 && middle > (end += _order[to].DesiredSize.Width + Gap)) to++;
        Move(tile, to);
        var shift = ShiftOf(tile);
        shift.BeginAnimation(TranslateTransform.XProperty, null);
        shift.X = left - PlaceOf(tile);
        return true;
    }

    internal void LetGo()
    {
        var (tile, before) = (_grabbed, _orderBefore);
        (_grabbed, _orderBefore) = (null, null);
        if (tile == null || before == null) return;
        SetZIndex(tile, 0);
        var shift = ShiftOf(tile);
        double from = shift.X;
        shift.X = 0;
        SlideHome(tile, from);
        if (!_order.SequenceEqual(before)) Reordered?.Invoke();
    }

    /// <summary>Moves a tile one place to the left or to the right.</summary>
    internal void Step(UIElement tile, int by)
    {
        int from = _order.IndexOf(tile);
        Move(tile, from + by);
        if (_order.IndexOf(tile) != from) Reordered?.Invoke();
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        Grab(_order.FirstOrDefault(t => t.IsMouseOver), e.GetPosition(this).X);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (e.LeftButton != MouseButtonState.Pressed || !DragTo(e.GetPosition(this).X)) return;
        e.Handled = true;
        if (!IsMouseCaptured) CaptureMouse(); // away from the tile, so that this doesn't end as a click
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        e.Handled = IsMouseCaptured;
        if (IsMouseCaptured) ReleaseMouseCapture();
        else Grab(null, 0);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (e.OriginalSource == this) LetGo();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        int by = e.Key switch { Key.Left => -1, Key.Right => 1, _ => 0 };
        if (by == 0 || Keyboard.Modifiers != ModifierKeys.Control || _order.FirstOrDefault(t => t.IsKeyboardFocusWithin) is not { } tile) return;
        e.Handled = true;
        Step(tile, by);
    }
}
