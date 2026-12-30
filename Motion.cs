using System.Windows;
using System.Windows.Media;

namespace NotchWin;

/// <summary>
/// Moves everything in the notch. While something is moving the screen steps it frame by frame; at rest it costs nothing.
/// The tests and the trailer step it by hand.
/// </summary>
internal sealed class Motion
{
    private readonly List<Spring> _springs = new();
    private bool _running;
    private TimeSpan _lastFrame;

    /// <summary>Raised after every step, when the new values are in place.</summary>
    public event Action? Stepped;

    /// <summary>True when the frames come from <see cref="Step"/> calls instead of the screen.</summary>
    public bool Manual { get; set; }

    public bool AtRest { get; private set; } = true;

    /// <param name="precision">See <see cref="Spring.Precision"/>.</param>
    public Spring Add(double value, double precision = 0.05, double stiffness = 300, double damping = 30)
    {
        var spring = new Spring(value) { Precision = precision, Stiffness = stiffness, Damping = damping };
        _springs.Add(spring);
        return spring;
    }

    /// <summary>Call this after changing targets.</summary>
    public void Start()
    {
        AtRest = false;
        // "Animation effects" is off in Windows: go straight to the end
        if (!Manual && !SystemParameters.ClientAreaAnimation) { Finish(); return; }
        if (Manual || _running) return;
        _running = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    public void Step(double seconds)
    {
        if (AtRest) return;
        bool settled = true;
        foreach (var s in _springs)
        {
            s.Step(seconds);
            settled &= s.Settled;
        }
        if (settled) Finish();
        else Stepped?.Invoke();
    }

    /// <summary>Skips the rest of the way.</summary>
    public void Finish()
    {
        foreach (var s in _springs) s.Snap();
        AtRest = true;
        if (_running)
        {
            _running = false;
            CompositionTarget.Rendering -= OnFrame;
        }
        Stepped?.Invoke();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return;
        double dt = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Clamp((now - _lastFrame).TotalSeconds, 0, 1.0 / 30);
        _lastFrame = now;
        Step(dt);
    }

    /// <summary>
    /// How visible something is on its way in or out. What leaves is gone before what takes its place shows up, so the two
    /// never blur into each other.
    /// </summary>
    public static double Fade(double value) => Math.Clamp((value - 0.35) / 0.65, 0, 1);
}

/// <summary>
/// An element that glides between places in the notch. Its place is measured from the left edge of the notch (0), its
/// centre (0.5) or its right edge (1), so it keeps up with the edges while the notch grows.
/// </summary>
internal sealed class Glide
{
    private readonly FrameworkElement _element;
    private readonly Spring _anchor, _x, _y, _scale, _opacity;
    private readonly TranslateTransform _move = new();
    private readonly ScaleTransform _zoom = new();
    private bool _withPages;

    public Glide(Motion motion, FrameworkElement element, bool visible = true)
    {
        _element = element;
        _anchor = motion.Add(0, 0.0005);
        _x = motion.Add(0);
        _y = motion.Add(0);
        _scale = motion.Add(1, 0.002);
        _opacity = motion.Add(visible ? 1 : 0, 0.004, stiffness: 420, damping: 42);
        element.RenderTransform = new TransformGroup { Children = { _zoom, _move } };
    }

    public IEnumerable<Spring> Springs => new[] { _anchor, _x, _y, _scale };
    public bool Visible => Motion.Fade(_opacity.Value) >= 0.01;

    /// <summary>Its left edge right now.</summary>
    public double Left => _move.X;

    /// <param name="withPages">
    /// True for places in the open notch. What wasn't in the pill then comes in together with the pages, when there is
    /// room for it, and not under something that is still on its way.
    /// </param>
    public void To(double anchor, double x, double y, double scale = 1, double opacity = 1, bool withPages = false)
    {
        if (!Visible || !withPages) _withPages = withPages;
        // Something that isn't visible yet appears in its place instead of flying in from where it was last seen
        if (!Visible)
        {
            (_anchor.Value, _x.Value, _y.Value, _scale.Value) = (anchor, x, y, scale);
            _anchor.Velocity = _x.Velocity = _y.Velocity = _scale.Velocity = 0;
        }
        (_anchor.Target, _x.Target, _y.Target, _scale.Target, _opacity.Target) = (anchor, x, y, scale, opacity);
    }

    /// <summary>Leaves the element where it is and fades it out.</summary>
    public void Away() => _opacity.Target = 0;

    /// <param name="left">Left edge of the notch.</param>
    /// <param name="pages">How visible the pages are.</param>
    /// <param name="snap">Rounds to whole pixels, to keep text sharp at rest.</param>
    public void Apply(double left, double width, double pages, Func<double, double>? snap)
    {
        double x = left + _anchor.Value * width + _x.Value, y = _y.Value;
        (_move.X, _move.Y) = snap == null ? (x, y) : (snap(x), snap(y));
        _zoom.ScaleX = _zoom.ScaleY = Math.Max(0, _scale.Value);
        double opacity = Motion.Fade(_opacity.Value) * (_withPages ? pages : 1);
        _element.Opacity = opacity;
        _element.Visibility = opacity < 0.01 ? Visibility.Hidden : Visibility.Visible;
    }
}
