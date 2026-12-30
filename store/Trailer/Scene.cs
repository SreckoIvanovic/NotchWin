using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using NotchWin.Controls;
using NotchWin.Views;

namespace NotchWin.Trailer;

/// <summary>A value on its way. It starts and stops softly, like a hand or a camera.</summary>
internal sealed class Tween(double value)
{
    private double _from = value, _to = value, _start, _length;

    public void Go(double now, double to, double seconds) => (_from, _to, _start, _length) = (At(now), to, now, seconds);

    public double At(double now)
    {
        if (now >= _start + _length) return _to;
        double t = Math.Clamp((now - _start) / _length, 0, 1);
        return _from + (_to - _from) * t * t * t * (t * (t * 6 - 15) + 10);
    }
}

/// <summary>
/// A desktop with the real notch on it, filmed by a camera that can come closer. Time only passes in <see cref="Step"/>,
/// so every run gives the same pictures.
/// </summary>
internal sealed class Scene
{
    public const int Width = 1920, Height = 1080, Fps = 60;
    /// <summary>Of the desktop, in the units of the notch. At this zoom all of it is in the picture.</summary>
    public const double DeskWidth = 1280, DeskHeight = 720, WholeDesk = 1.5;

    private static readonly FontFamily Display = new("Segoe UI Variable Display, Segoe UI");
    private static readonly Lazy<BitmapSource> Wallpaper = new(() => Landscape.Wallpaper.Draw(3200, 1800));

    private readonly Canvas _desk = new() { Width = DeskWidth, Height = DeskHeight };
    private readonly Canvas _windows = new();
    private readonly ScaleTransform _zoom = new();
    private readonly TranslateTransform _pan = new();
    private readonly Rectangle _dark = new() { Fill = Brushes.Black, Width = DeskWidth, Height = DeskHeight };
    private readonly Path _hole = new() { Fill = Brushes.Black };
    private readonly Motion _holeMotion = new() { Manual = true };
    private readonly Spring _holeWidth, _holeHeight;
    private readonly Tween _holeVisible;
    private readonly Grid _captions = new();
    private readonly List<Action> _everyFrame = new();

    /// <param name="startsBlack">The screen is still the inside of the notch, see <see cref="ShrinkBlack"/>.</param>
    public Scene(bool startsBlack = true)
    {
        _holeVisible = new Tween(startsBlack ? 1 : 0);
        Root = new Grid { Width = Width, Height = Height, Background = Brushes.Black, ClipToBounds = true };
        // Finer than any display: things in motion must not jump from pixel to pixel
        VisualTreeHelper.SetRootDpi(Root, new DpiScale(8, 8));
        TextOptions.SetTextHintingMode(Root, TextHintingMode.Animated);
        TextOptions.SetTextRenderingMode(Root, TextRenderingMode.Grayscale);

        var wallpaper = new Image { Source = Wallpaper.Value, Width = DeskWidth, Height = DeskHeight };
        RenderOptions.SetBitmapScalingMode(wallpaper, BitmapScalingMode.Linear);
        Notch = Demo.Notch();
        Canvas.SetLeft(Notch, (DeskWidth - Notch.Width) / 2);
        Pointer = new Pointer(this);

        _desk.RenderTransform = new TransformGroup { Children = { _zoom, _pan } };
        _desk.HorizontalAlignment = HorizontalAlignment.Left;
        _desk.VerticalAlignment = VerticalAlignment.Top;
        foreach (var e in new UIElement[] { wallpaper, new Taskbar(), _windows, Notch, Pointer, _dark, _hole }) _desk.Children.Add(e);
        Root.Children.Add(_desk);
        Root.Children.Add(_captions);

        _holeWidth = _holeMotion.Add(1700);
        _holeHeight = _holeMotion.Add(960);
    }

    public Grid Root { get; }
    public NotchView Notch { get; }
    public Pointer Pointer { get; }
    public double Now { get; private set; }

    public Tween Zoom { get; } = new(WholeDesk);
    /// <summary>Of the display, 0 to 1.</summary>
    public Tween Brightness { get; } = new(0.75);
    /// <summary>Of the sound, 0 to 1. The soundtrack follows it.</summary>
    public Tween Volume { get; } = new(0.62);
    public Tween NotchVisible { get; } = new(1);
    /// <summary>How loud the sound is right now. The equalizer dances to it.</summary>
    public Func<double, double> Loudness { get; set; } = _ => 0;
    public bool Playing { get; set; }

    /// <summary>What can be heard, and when.</summary>
    public List<(double Time, string Name)> Cues { get; } = new();
    public void Cue(string name) => Cues.Add((Now, name));

    public void EveryFrame(Action action) => _everyFrame.Add(action);

    public void Step()
    {
        Now += 1.0 / Fps;
        foreach (var action in _everyFrame) action();
        Notch.Motion.Step(1.0 / Fps);
        Notch.Equalizer.Step(1.0 / Fps, Playing ? Loudness(Now) : 0, Playing);
        Notch.SystemPage.ShowVolume(Volume.At(Now), muted: false);
        Notch.SystemPage.ShowBrightness((int)Math.Round(Brightness.At(Now) * 100));
        Notch.Opacity = NotchVisible.At(Now);
        double zoom = Zoom.At(Now);
        (_zoom.ScaleX, _zoom.ScaleY, _pan.X) = (zoom, zoom, Width / 2.0 - DeskWidth / 2 * zoom);
        _dark.Opacity = 0.8 * Math.Clamp((0.75 - Brightness.At(Now)) / 0.75, 0, 1);

        _holeMotion.Step(1.0 / Fps);
        _hole.Opacity = _holeVisible.At(Now);
        if (_hole.Opacity > 0)
        {
            double w = _holeWidth.Value, h = _holeHeight.Value, grown = Math.Clamp((h - 34) / 180, 0, 1);
            _hole.Data = NotchShape.Create((DeskWidth - w) / 2, w, h, 15 + 19 * grown, 7 + 5 * grown);
        }
        Root.Measure(new Size(Width, Height));
        Root.Arrange(new Rect(0, 0, Width, Height));
        Root.UpdateLayout();
        Pointer.Step();
    }

    /// <summary>The black screen at the start turns out to be the notch, which gets as small as it is.</summary>
    public void ShrinkBlack()
    {
        (_holeWidth.Target, _holeWidth.Stiffness, _holeWidth.Damping) = (NotchView.ClosedSize.Width, 52, 12.6);
        (_holeHeight.Target, _holeHeight.Stiffness, _holeHeight.Damping) = (NotchView.ClosedSize.Height, 70, 16);
        _holeMotion.Start();
    }

    /// <summary>What the notch shows comes up out of the black.</summary>
    public void RevealNotch() => _holeVisible.Go(Now, 0, 0.45);

    /// <summary>Everything in the notch goes out, so that <see cref="GrowBlack"/> has something black to grow.</summary>
    public void EmptyNotch()
    {
        (_holeWidth.Target, _holeHeight.Target) = (NotchView.ClosedSize.Width, NotchView.ClosedSize.Height);
        _holeMotion.Finish();
        _holeVisible.Go(Now, 1, 0.14);
    }

    /// <summary>In the end it grows until there is nothing else.</summary>
    public void GrowBlack()
    {
        (_holeWidth.Target, _holeWidth.Stiffness, _holeWidth.Damping) = (1700, 26, 10.2);
        (_holeHeight.Target, _holeHeight.Stiffness, _holeHeight.Damping) = (960, 28, 10.6);
        _holeMotion.Start();
    }

    // ---- Words ----

    private Tween? _said;

    /// <param name="center">Where the middle of the words is, in pixels of the film.</param>
    public void Say(string text, double y = 770, double center = Width / 2.0, double size = 66)
    {
        Hush();
        var (start, visible) = (Now, _said = new Tween(1));
        var line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        line.Margin = new Thickness(0, y - size * 0.67, 0, 0);
        line.RenderTransform = new TranslateTransform(center - Width / 2.0, 0);
        var words = text.Split(' ').Select((word, i) => new TextBlock
        {
            Text = word, FontFamily = Display, FontWeight = FontWeights.SemiBold, FontSize = size, Foreground = Brushes.White,
            Margin = new Thickness(i == 0 ? 0 : size * 0.24, 0, 0, 0), RenderTransform = new TranslateTransform(),
        }).ToList();
        words.ForEach(w => line.Children.Add(w));
        _captions.Children.Add(line);
        EveryFrame(() =>
        {
            for (int i = 0; i < words.Count; i++)
            {
                double t = Math.Clamp((Now - start - i * 0.075) / 0.5, 0, 1), eased = 1 - Math.Pow(1 - t, 3);
                words[i].Opacity = eased;
                ((TranslateTransform)words[i].RenderTransform).Y = (1 - eased) * size * 0.32;
            }
            line.Opacity = visible.At(Now);
            line.Visibility = line.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
        });
    }

    public void Hush() => _said?.Go(Now, 0, 0.22);

    /// <summary>Who made this, and where to get it.</summary>
    public void ShowEndCard()
    {
        double start = Now;
        void Appear(FrameworkElement e, double y, double after, double way = 26)
        {
            e.HorizontalAlignment = HorizontalAlignment.Center;
            e.VerticalAlignment = VerticalAlignment.Top;
            e.Margin = new Thickness(0, y, 0, 0);
            var move = new TranslateTransform();
            e.RenderTransform = move;
            _captions.Children.Add(e);
            EveryFrame(() =>
            {
                double eased = 1 - Math.Pow(1 - Math.Clamp((Now - start - after) / 0.7, 0, 1), 3);
                (e.Opacity, move.Y) = (eased, (1 - eased) * way);
            });
        }
        TextBlock Text(string text, double size, Brush brush, FontWeight weight) => new() { Text = text, FontFamily = Display, FontSize = size, Foreground = brush, FontWeight = weight };
        var icon = new Image { Source = new BitmapImage(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "NotchWin.png"))), Width = 190, Height = 190 };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        Appear(icon, 262, 0);
        Appear(Text("NotchWin", 104, Brushes.White, FontWeights.SemiBold), 480, 0.12);
        Appear(Text("Free in the Microsoft Store", 42, Brushes.White, FontWeights.Normal), 650, 0.3);
        Appear(Text("Open source on GitHub", 42, Ink.Of(0xA6A6AE), FontWeights.Normal), 712, 0.42);
    }

    // ---- Windows ----

    /// <summary>Shows a window the way Windows does: it fades in and grows a little.</summary>
    /// <returns>Call this to close it.</returns>
    public Action Open(FrameworkElement window, double x, double y)
    {
        var (visible, scale) = (new Tween(0), new ScaleTransform());
        window.RenderTransform = scale;
        window.RenderTransformOrigin = new Point(0.5, 0.5);
        Canvas.SetLeft(window, x);
        Canvas.SetTop(window, y);
        _windows.Children.Add(window);
        visible.Go(Now, 1, 0.34);
        EveryFrame(() =>
        {
            window.Opacity = visible.At(Now);
            window.Visibility = window.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
            scale.ScaleX = scale.ScaleY = 0.94 + 0.06 * window.Opacity;
        });
        return () => visible.Go(Now, 0, 0.26);
    }

    /// <summary>A point of an element on the desktop.</summary>
    public Point On(FrameworkElement e, double x = 0.5, double y = 0.5) => e.TransformToAncestor(_desk).Transform(new Point(e.ActualWidth * x, e.ActualHeight * y));

    public Button Button(string name) => Find<Button>(Notch, b => System.Windows.Automation.AutomationProperties.GetName(b) == name);

    public static T Find<T>(DependencyObject root, Func<T, bool> wanted) where T : DependencyObject
    {
        IEnumerable<DependencyObject> All(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var child = VisualTreeHelper.GetChild(d, i);
                yield return child;
                foreach (var below in All(child)) yield return below;
            }
        }
        return All(root).OfType<T>().First(wanted);
    }
}

/// <summary>A mouse pointer that touches the notch like the real one: what is beneath it lights up and can be clicked.</summary>
internal sealed class Pointer : Canvas
{
    private static readonly DependencyPropertyKey IsOver = Key(typeof(UIElement), "IsMouseOverPropertyKey"), IsPressed = Key(typeof(ButtonBase), "IsPressedPropertyKey");
    private static DependencyPropertyKey Key(Type type, string name) => (DependencyPropertyKey)type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

    private readonly Scene _scene;
    private readonly TranslateTransform _move = new();
    private readonly ScaleTransform _size = new(1.2, 1.2);
    private readonly Tween _way = new(1), _visible = new(0), _press = new(0);
    private readonly Image _carried = new() { Width = 96, Opacity = 0 };
    private readonly Tween _carrying = new(0);
    private Point _from = new(900, 560), _to = new(900, 560);
    private List<UIElement> _over = new();
    private ButtonBase? _pressed;

    public Pointer(Scene scene)
    {
        _scene = scene;
        IsHitTestVisible = false;
        var arrow = Geometry.Parse("M0,0 L0,16.2 L3.8,12.7 L6.3,18.4 L8.9,17.3 L6.4,11.7 L11.6,11.7 Z");
        var tip = new Canvas { RenderTransform = _size };
        tip.Children.Add(new Path { Data = arrow, Fill = Ink.Of(0x000000, 0.22), RenderTransform = new TranslateTransform(0.8, 1.4) });
        tip.Children.Add(new Path { Data = arrow, Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.1, StrokeLineJoin = PenLineJoin.Round });
        SetLeft(_carried, -48);
        SetTop(_carried, -34);
        Children.Add(_carried);
        Children.Add(tip);
        RenderTransform = _move;
    }

    public Point At
    {
        get
        {
            double t = _way.At(_scene.Now);
            var way = _to - _from;
            // A hand turns around the wrist, so its way is a little round
            return _from + way * t + new Vector(-way.Y, way.X) * (0.05 * Math.Sin(Math.PI * t));
        }
    }

    public void Appear(Point at) { (_from, _to) = (at, at); _visible.Go(_scene.Now, 1, 0.25); }
    public void Vanish() => _visible.Go(_scene.Now, 0, 0.3);

    public void Go(Point to, double seconds)
    {
        _from = At;
        _to = to;
        _way.Go(_scene.Now, 0, 0);
        _way.Go(_scene.Now, 1, seconds);
    }

    public void Press()
    {
        _press.Go(_scene.Now, 1, 0.07);
        _pressed = _over.OfType<ButtonBase>().FirstOrDefault();
        _pressed?.SetValue(IsPressed, true);
    }

    public void Release()
    {
        _press.Go(_scene.Now, 0, 0.14);
        if (_pressed is not { } button) return;
        _pressed = null;
        button.SetValue(IsPressed, false);
        if (button is SwitchTile) ((IToggleProvider)new ToggleButtonAutomationPeer((ToggleButton)button)).Toggle();
        else button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    /// <summary>Picks something up. It hangs on the pointer until <see cref="LetGo"/>.</summary>
    public void Carry(ImageSource picture)
    {
        _carried.Source = picture;
        _carrying.Go(_scene.Now, 1, 0.16);
        Press();
    }

    public void LetGo()
    {
        _carrying.Go(_scene.Now, 0, 0.12);
        Release();
    }

    public void Step()
    {
        double now = _scene.Now;
        var at = At;
        (_move.X, _move.Y) = (at.X, at.Y);
        Opacity = _visible.At(now);
        _size.ScaleX = _size.ScaleY = 1.2 * (1 - 0.12 * _press.At(now));
        _carried.Opacity = 0.9 * _carrying.At(now);

        var over = new List<UIElement>();
        if (Opacity > 0)
            for (var d = Beneath(at - new Vector(GetLeft(_scene.Notch), 0)); d != null && d != VisualTreeHelper.GetParent(_scene.Notch); d = VisualTreeHelper.GetParent(d))
                if (d is UIElement e) over.Add(e);
        foreach (var e in _over.Except(over)) e.SetValue(IsOver, false);
        foreach (var e in over.Except(_over)) e.SetValue(IsOver, true);
        _over = over;
    }

    /// <summary>Like InputHitTest, which finds nothing here because this notch is in no window.</summary>
    private DependencyObject? Beneath(Point at)
    {
        DependencyObject? found = null;
        VisualTreeHelper.HitTest(_scene.Notch,
            d => d is UIElement { IsHitTestVisible: false } or UIElement { Visibility: not Visibility.Visible } ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
            hit => { found = hit.VisualHit; return HitTestResultBehavior.Stop; },
            new PointHitTestParameters(at));
        return found;
    }
}
