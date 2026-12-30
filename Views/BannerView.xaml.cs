using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class BannerView : UserControl
{
    private const double ClickSlack = 6, SwipeAway = 18;

    private Point? _pressedAt;
    private bool _released;

    /// <summary>Clicked.</summary>
    public event Action? Open;
    public event Action? Remove;

    /// <summary>How far it has been pushed up, in pixels, while the button is down.</summary>
    public event Action<double>? Pushed;

    /// <summary>The push is over; true when it went far enough to put the banner away.</summary>
    public event Action<bool>? PushEnded;

    public BannerView()
    {
        InitializeComponent();
        MouseEnter += (_, _) => RemoveButton.Visibility = CanRemove ? Visibility.Visible : Visibility.Hidden;
        MouseLeave += (_, _) => RemoveButton.Visibility = Visibility.Hidden;
    }

    public bool Pressed => _pressedAt != null;
    public bool CanRemove { get; private set; }

    /// <summary>The mouse is about to delete it, so it must not turn into something else.</summary>
    public bool OverRemove => RemoveButton.IsMouseOver;

    /// <returns>The height it needs.</returns>
    public double Show(NotifItem item, bool canRemove = true)
    {
        CanRemove = canRemove;
        RemoveButton.Visibility = Visibility.Hidden;
        Icon.ImageSource = item.Icon;
        AppText.Text = item.App;
        WhenText.Text = canRemove ? Formatting.Clock(item.Time, CultureInfo.CurrentCulture) : "";
        TitleText.Text = item.Title;
        TitleText.Visibility = item.Title.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        BodyText.Text = item.Body;
        BodyText.Visibility = item.HasBody ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout(); // Measure alone wouldn't notice that the texts are new
        Measure(new Size(Width, double.PositiveInfinity));
        return Math.Ceiling(DesiredSize.Height);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;
        _released = false;
        if (CaptureMouse()) _pressedAt = e.GetPosition(Parent as IInputElement);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressedAt is not { } from) return;
        double up = from.Y - e.GetPosition(Parent as IInputElement).Y;
        if (up > 4) Pushed?.Invoke(up);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_pressedAt == null) return;
        e.Handled = true;
        _released = true;
        ReleaseMouseCapture();
    }

    // Without a release Windows took the mouse away. That counts as letting go, not as a click
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_pressedAt is not { } from) return;
        _pressedAt = null;
        var moved = e.GetPosition(Parent as IInputElement) - from;
        if (_released && moved.Length < ClickSlack) Open?.Invoke();
        else PushEnded?.Invoke(_released && -moved.Y > SwipeAway);
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => Remove?.Invoke();
}
