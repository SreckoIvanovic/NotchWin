using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Services;

namespace NotchWin.Views;

/// <summary>Closed is the small pill, Banner shows a notification that has just arrived and Open has the tabs.</summary>
internal enum NotchMode { Closed, Banner, Open }

internal enum NotchTab { Music, Controls, Files, System, Calendar, Weather, Notifications }

/// <summary>What the closed notch can show.</summary>
internal enum PillMark { Battery, Clock, Date, Weather, Processor }

internal sealed partial class NotchView : UserControl
{
    /// <summary>The closed notch gets wider than this when it has more to show.</summary>
    public static readonly Size ClosedSize = new(244, 34);
    public static readonly Size OpenSize = new(580, 214);
    private static readonly Size MessageSize = new(310, 38);
    private const double BannerWidth = 420, Inset = 20, PillInset = 13, HeaderCenter = 23, ContentTop = 48, TabWidth = 42;

    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private readonly Spring _width, _height, _open, _banner, _said, _level, _tabX, _coverSide, _coverBlend, _glow, _tint, _dye;
    private readonly Glide _cover, _battery, _percent, _date, _sky, _degrees, _clock, _processor, _timer, _cup, _equalizer, _dot;
    private readonly Page[] _pages;
    private readonly Page _switchPage, _listPage;
    private readonly RadioButton[] _tabButtons;
    private readonly (SwitchTile Tile, Spring Lit)[] _switches;

    private Theme _theme;
    private WindowsColors _windows = WindowsColors.Default;
    private Look _look = Look.Black;
    private Fill _bodyFrom = Look.Black.Body, _body;

    private List<NotchTab> _tabs = Enum.GetValues<NotchTab>().ToList();
    private NowPlaying _track = NowPlaying.Nothing;
    private bool _playOpens, _musicInPill, _hasBattery, _batteryLow, _hasWeather, _touched, _timing, _awake;
    private int _unread;
    private IReadOnlyCollection<PillMark>? _pillMarks;
    private double _pillWidth = ClosedSize.Width, _bannerHeight = 76;
    private Color _glowFrom, _glowTo, _skyColor;
    private (WeatherKind Kind, bool Day) _outside;
    private double _wheel;

    public NotchView()
    {
        InitializeComponent();

        _width = Motion.Add(ClosedSize.Width);
        _height = Motion.Add(ClosedSize.Height);
        _open = Motion.Add(0, 0.004, stiffness: 240, damping: 28);
        _banner = Motion.Add(0, 0.004, stiffness: 300, damping: 34);
        _said = Motion.Add(0, 0.004, stiffness: 300, damping: 34);
        _level = Motion.Add(0, 0.002, stiffness: 420, damping: 42);
        _tabX = Motion.Add(0, stiffness: 400, damping: 32);
        _coverSide = Motion.Add(CoverArt.Small, stiffness: 270, damping: 27);
        _coverBlend = Motion.Add(1, 0.004, stiffness: 120, damping: 22);
        _glow = Motion.Add(0, 0.004, stiffness: 90, damping: 19);
        _tint = Motion.Add(1, 0.004, stiffness: 60, damping: 16);
        _dye = Motion.Add(1, 0.004, stiffness: 60, damping: 16);

        _cover = new Glide(Motion, Cover, visible: false);
        _battery = new Glide(Motion, BatteryMark, visible: false);
        _percent = new Glide(Motion, PercentMark, visible: false);
        _date = new Glide(Motion, DateMark, visible: false);
        _clock = new Glide(Motion, ClockMark);
        _sky = new Glide(Motion, SkyMark, visible: false);
        _degrees = new Glide(Motion, DegreesMark, visible: false);
        _processor = new Glide(Motion, ProcessorMark, visible: false);
        _timer = new Glide(Motion, TimerMark, visible: false);
        _cup = new Glide(Motion, CupMark, visible: false);
        _equalizer = new Glide(Motion, Equalizer, visible: false);
        _dot = new Glide(Motion, UnreadDot, visible: false);
        // The cover grows exactly as fast as it moves, or it would seem to drift
        foreach (var s in _cover.Springs) (s.Stiffness, s.Damping) = (_coverSide.Stiffness, _coverSide.Damping);

        _pages = new FrameworkElement[] { MusicPage, ControlsPage, FilesPage, SystemPage, CalendarPage, WeatherPage, NotificationsPage }.Select(v => new Page(v, Motion)).ToArray();
        _pages[0].Opacity.Value = _pages[0].Opacity.Target = 1;
        _tabButtons = TabButtons.Children.Cast<RadioButton>().ToArray();
        (_switchPage, _listPage) = (new Page(ControlsPage.Switches, Motion), new Page(ControlsPage.Connections, Motion));
        _switchPage.Opacity.Value = _switchPage.Opacity.Target = 1;
        ControlsPage.ListClicked += list => ShowList(list);
        ControlsPage.Connections.Back += () => ShowList(null);
        _switches = ControlsPage.Tiles.Select(t => (t, Motion.Add(0, 0.004, stiffness: 420, damping: 42))).ToArray();
        ShowSelected();

        Cover.Click += () => { if (Mode == NotchMode.Open) SelectTab(NotchTab.Music); };
        Banner.Pushed += up =>
        {
            _height.Value = _height.Target = Math.Max(ClosedSize.Height, _bannerHeight - up);
            _height.Velocity = 0;
            Motion.Start();
        };
        Motion.Stepped += Apply;
        ShowRim();
        ShowTrack(NowPlaying.Nothing, inPill: false);
        Place();
        Motion.Finish();
    }

    public Motion Motion { get; } = new();
    public NotchMode Mode { get; private set; }
    public NotchTab Tab { get; private set; }

    /// <summary>What is open in place of the switches. Null for the switches themselves.</summary>
    public ConnectionList? List { get; private set; }

    /// <summary>Where the notch is right now, inside of this element.</summary>
    public Rect Outline { get; private set; }

    /// <summary>The mode, the tab or the list is another one.</summary>
    public event Action? Changed;

    /// <summary>The mouse is on the pill, which swells a little at once: it is about to open.</summary>
    public bool Touched
    {
        get => _touched;
        set
        {
            if (value == _touched) return;
            _touched = value;
            if (Mode == NotchMode.Closed) GoTo(NotchMode.Closed);
        }
    }

    /// <summary>What the closed notch says at the moment.</summary>
    public Message? Saying { get; private set; }

    /// <summary>
    /// The closed notch gets a little larger and says something in place of what it shows otherwise. Null when it has said it
    /// long enough. Only the closed notch does it: a banner is more important, and who has it open is busy with something.
    /// </summary>
    public void Say(Message? message)
    {
        if (Mode != NotchMode.Closed || message == Saying) return;
        bool another = message?.Title != Saying?.Title;
        Saying = message;
        if (message != null)
        {
            MessageMark.Show(message);
            MessageMark.Width = RestingSize.Width;
            _level.Target = message.Bar ?? message.Ring ?? 0;
            if (another) _level.Snap(); // the next step of the same thing moves there
        }
        GoTo(NotchMode.Closed);
    }

    /// <summary>Where the mouse finds the closed notch, however it moves at the moment.</summary>
    public Rect Pill => new((Width - RestingSize.Width) / 2, 0, RestingSize.Width, RestingSize.Height);

    private Size RestingSize => Saying == null ? new(_pillWidth, ClosedSize.Height) : new(Math.Max(_pillWidth, MessageSize.Width), MessageSize.Height);

    private Size PillSize => _touched ? new(RestingSize.Width + 12, RestingSize.Height + 3) : RestingSize;

    private bool InPill(PillMark mark) => Choices.IsInPill(_pillMarks, mark, _hasBattery);

    /// <summary>Music gives way to an almost empty battery, which is the more urgent news.</summary>
    public bool PillShowsMusic => Saying == null && _musicInPill && _track.HasTrack && !(_batteryLow && InPill(PillMark.Battery));

    public void GoTo(NotchMode mode)
    {
        bool changed = mode != Mode;
        if (changed && mode == NotchMode.Open) LeaveList();
        Mode = mode;
        if (changed) _touched = false;
        if (mode != NotchMode.Closed) Saying = null;
        // It opens sideways first and with a little swing. Closing has none: the pill would get thinner than it is
        bool opening = mode != NotchMode.Closed || _touched || Saying != null;
        (_width.Stiffness, _width.Damping) = opening ? (300, 27.5) : (330, 36);
        (_height.Stiffness, _height.Damping) = opening ? (230, 24) : (330, 36);
        _open.Target = mode == NotchMode.Open ? 1 : 0;
        _banner.Target = mode == NotchMode.Banner ? 1 : 0;
        _said.Target = Saying != null ? 1 : 0;

        Pages.IsHitTestVisible = Tabs.IsHitTestVisible = mode == NotchMode.Open;
        Banner.IsHitTestVisible = mode == NotchMode.Banner;
        foreach (var mark in new UIElement[] { BatteryMark, PercentMark, DateMark, SkyMark, DegreesMark, ClockMark, Cover })
            mark.IsHitTestVisible = mode == NotchMode.Open;
        if (mode == NotchMode.Closed) CalendarPage.Leave();

        LightUp();
        Place();
        Motion.Start();
        if (changed) Changed?.Invoke();
    }

    /// <summary>Whether people want to have this tab.</summary>
    public bool Has(NotchTab tab) => _tabs.Contains(tab);

    /// <summary>What to click to get to a tab.</summary>
    public FrameworkElement ButtonOf(NotchTab tab) => _tabButtons[(int)tab];

    /// <param name="tabs">From left to right, at least one.</param>
    public void ShowTabs(IReadOnlyList<NotchTab> tabs)
    {
        if (tabs.SequenceEqual(_tabs)) return;
        _tabs = tabs.ToList();
        TabButtons.Children.Clear();
        foreach (var tab in _tabs) TabButtons.Children.Add(ButtonOf(tab));
        Tabs.Width = _tabs.Count * TabWidth;
        if (!Has(Tab)) SelectTab(_tabs[0]);
        ShowSelected();
        Refresh(animate: true);
    }

    /// <summary>Nothing happens if there is no such tab.</summary>
    public void SelectTab(NotchTab tab)
    {
        if (tab == Tab || !Has(tab)) return;
        var (from, to) = (_pages[(int)Tab], _pages[(int)tab]);
        int direction = _tabs.IndexOf(tab) > _tabs.IndexOf(Tab) ? 1 : -1;
        if (tab == NotchTab.Controls) LeaveList();
        Tab = tab;
        ShowSelected();
        from.Leave(-direction);
        to.Enter(direction);
        if (Mode != NotchMode.Open)
        {
            _tabX.Snap();
            foreach (var p in _pages) p.Snap();
        }
        LightUp();
        Place();
        Motion.Start();
        Changed?.Invoke();
    }

    /// <summary>A list takes the place of the switches, as if it had been to their right.</summary>
    public void ShowList(ConnectionList? list)
    {
        if (list == List) return;
        List = list;
        if (list is { } some)
        {
            ControlsPage.Connections.Start(some);
            _switchPage.Leave(-1);
            _listPage.Enter(1);
        }
        else
        {
            _listPage.Leave(1);
            _switchPage.Enter(-1);
        }
        Motion.Start();
        Changed?.Invoke();
    }

    /// <summary>The tab always starts with the switches. Nobody sees this happen: it is done before the tab comes in.</summary>
    private void LeaveList()
    {
        if (List == null) return;
        List = null;
        _listPage.Leave(1);
        _switchPage.Enter(-1);
        _listPage.Snap();
        _switchPage.Snap();
    }

    private void ShowSelected()
    {
        // One that was hidden while it was selected must not come back like that
        for (int i = 0; i < _tabButtons.Length; i++) _tabButtons[i].IsChecked = i == (int)Tab;
        _tabX.Target = _tabs.IndexOf(Tab) * TabWidth;
    }

    /// <summary>The colors people have chosen.</summary>
    public void ShowTheme(Theme theme, WindowsColors windows)
    {
        (_theme, _windows) = (theme, windows);
        Dress();
        Refresh(animate: true);
    }

    /// <summary>Puts on what the theme looks like right now: Windows and the cover have a say in some of them.</summary>
    private void Dress()
    {
        var (before, look) = (_look, Look.Of(_theme, _windows, playing: _track.HasTrack && (_track.Playing || _musicInPill), _track.Accent));
        if (look == before) return;
        _look = look;
        // A new color comes in softly. Another theme is there at once, or for a moment there would be black words on black
        _bodyFrom = look.Palette == before.Palette ? _bodyFrom.Toward(before.Body, _dye.Value) : look.Body;
        (_dye.Value, _dye.Velocity) = (0, 0);
        ShowRim();
        if (look.Palette == before.Palette) return;
        look.Palette.UseIn(this);
        ShowPlayer();
        ShowSky();
    }

    private void ShowRim() =>
        Rim.Stroke = new LinearGradientBrush(Color.FromArgb(0, _look.Rim.R, _look.Rim.G, _look.Rim.B), _look.Rim, new Point(0, 0.35), new Point(0, 1));

    private void ShowPlayer()
    {
        Brush accent = _track.Accent is { } c ? Ink.Of(_look.Palette.Adapt(c)) : _look.Palette[Tone.Ink];
        MusicPage.Show(_track, accent, _playOpens);
        Equalizer.Color = accent;
    }

    private void ShowSky() => SkyMark.Source = _hasWeather ? WeatherIcons.For(_outside.Kind, _outside.Day, _look.Palette) : null;

    /// <param name="marks">What the closed notch shows. Null for what suits this PC.</param>
    public void ShowInPill(IReadOnlyCollection<PillMark>? marks)
    {
        _pillMarks = marks;
        Refresh(animate: true);
    }

    public void ShowProcessor(int percent)
    {
        string text = percent + "%";
        if (!InPill(PillMark.Processor) || text == ProcessorText.Text) return;
        ProcessorText.Text = text;
        ProcessorMark.InvalidateMeasure(); // on its own it wouldn't notice before the next layout, and get too little room
        Refresh(animate: false);
    }

    /// <param name="timer">The closed notch has it too, until people have seen that it is over.</param>
    public void ShowTimer(Countdown timer)
    {
        CalendarPage.ShowTimer(timer);
        bool before = _timing;
        _timing = timer.On;
        if (_timing)
        {
            TimerRing.Part = timer.Part;
            TimerText.Text = timer.Text;
            TimerRing.Opacity = TimerText.Opacity = timer.Paused ? 0.55 : 1;
            TimerMark.InvalidateMeasure(); // as with the processor
        }
        else if (!before) return;
        Refresh(animate: _timing != before);
    }

    public void ShowTime(DateTime now)
    {
        string time = Formatting.Clock(now, CultureInfo.CurrentCulture), date = now.ToString("ddd d", En);
        if (ClockMark.Text == time && DateMark.Text == date) return;
        (ClockMark.Text, DateMark.Text) = (time, date);
        Refresh(animate: false);
    }

    /// <param name="saver">Whether Windows is saving the battery.</param>
    public void ShowBattery(int percent, bool pluggedIn, bool saver = false)
    {
        var before = (_hasBattery, _batteryLow, PercentMark.Text);
        _hasBattery = percent >= 0;
        _batteryLow = _hasBattery && !pluggedIn && percent <= BatteryIcon.LowPercent;
        if (_hasBattery) BatteryMark.Show(percent, pluggedIn, saver);
        string text = _hasBattery ? percent + "%" : "";
        if (before == (_hasBattery, _batteryLow, text)) return;
        PercentMark.Text = text;
        Refresh(animate: before._batteryLow != _batteryLow);
    }

    public void ShowControls(SwitchState wifi, SwitchState bluetooth, SwitchState keepAwake, SwitchState batterySaver)
    {
        ControlsPage.Show(wifi, bluetooth, keepAwake, batterySaver);
        bool changed = _awake != (keepAwake.On == true);
        _awake = keepAwake.On == true;
        foreach (var (tile, lit) in _switches)
        {
            double target = tile.IsChecked == true ? 1 : 0;
            changed |= lit.Target != target;
            lit.Target = target;
        }
        if (changed) Refresh(animate: Mode == NotchMode.Open && Tab == NotchTab.Controls);
    }

    public void ShowWeather(WeatherService w, bool fahrenheit)
    {
        WeatherPage.Show(w, fahrenheit);
        bool appeared = w.HasData != _hasWeather;
        _hasWeather = w.HasData;
        _outside = (w.Kind, w.IsDay);
        ShowSky();
        if (w.HasData) DegreesMark.Text = Formatting.Degrees(w.Temperature, fahrenheit);
        _skyColor = WeatherIcons.Sky(w.Kind, w.IsDay);
        LightUp();
        Refresh(animate: appeared || Mode == NotchMode.Open);
    }

    /// <param name="inPill">Whether the closed notch shows it as well.</param>
    /// <param name="playOpens">Whether Play opens the player that was used last.</param>
    public void ShowTrack(NowPlaying track, bool inPill, bool playOpens = false)
    {
        bool sameCover = track.Cover == Cover.Picture;
        (_track, _musicInPill, _playOpens) = (track, inPill, playOpens);
        Dress();
        ShowPlayer();
        if (!sameCover)
        {
            Cover.Show(track.Cover);
            (_coverBlend.Value, _coverBlend.Velocity) = (0, 0);
        }
        LightUp();
        Refresh(animate: true);
    }

    public void ShowUnread(int count)
    {
        if (_unread == count) return;
        _unread = count;
        UnreadText.Text = count > 9 ? "9+" : count.ToString(CultureInfo.InvariantCulture);
        UnreadBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Refresh(animate: true);
    }

    /// <param name="canRemove">False for a message of the notch itself, which isn't in the list.</param>
    public void ShowBanner(NotifItem item, bool canRemove = true)
    {
        _bannerHeight = Banner.Show(item, canRemove);
        GoTo(NotchMode.Banner);
    }

    private void Refresh(bool animate)
    {
        Place();
        if (animate || _width.Target != _width.Value) Motion.Start();
        else if (Motion.AtRest) Motion.Finish();
    }

    /// <summary>The light that the cover or the sky throws into the notch.</summary>
    private void LightUp()
    {
        Color? light = Mode != NotchMode.Open ? null : Tab switch
        {
            NotchTab.Music => _track.HasTrack ? _track.Accent : null,
            NotchTab.Weather => _hasWeather ? _skyColor : null,
            _ => null,
        };
        _glow.Target = light == null ? 0 : 1;
        if (light is not { } color || color == _glowTo) return;
        // From darkness the light comes on in its color; otherwise one turns into the other
        _glowFrom = _glow.Value < 0.02 ? color : Fill.Blend(_glowFrom, _glowTo, _tint.Value);
        _glowTo = color;
        (_tint.Value, _tint.Velocity) = (0, 0);
    }

    /// <summary>
    /// Decides where every mark belongs, and how wide the closed notch has to be for them. What a tab shows in large isn't
    /// repeated in the header.
    /// </summary>
    private void Place()
    {
        bool open = Mode == NotchMode.Open, closed = Mode == NotchMode.Closed && Saying == null, music = PillShowsMusic;
        double height = open ? 2 * HeaderCenter : PillSize.Height, middle = height / 2, edge = open ? Inset : PillInset;
        Size Measured(UIElement e)
        {
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return e.DesiredSize;
        }
        double TextTop(Size text) => middle - text.Height / 2 - 0.5;

        // From the left edge: cover, battery, timer, the cup that reminds of Keep awake, and date
        double left = edge;
        if (open && Tab == NotchTab.Music)
        {
            // Paused, the cover steps back
            double side = _track.HasTrack && !_track.Playing ? CoverArt.Big - 16 : CoverArt.Big, margin = (CoverArt.Big - side) / 2;
            GrowCover(side);
            _cover.To(0, Inset + margin, ContentTop + margin, withPages: true);
        }
        else if (open && _track.HasTrack || closed && music)
        {
            GrowCover(CoverArt.Small);
            double x = open ? Inset : 8;
            _cover.To(0, x, middle - CoverArt.Small / 2, withPages: open);
            left = x + CoverArt.Small + (open ? 13 : 9);
        }
        else _cover.Away();

        // A timer takes the place of the battery, unless that one is almost empty
        if (_hasBattery && (open ? Tab != NotchTab.System : closed && !music && InPill(PillMark.Battery) && (!_timing || _batteryLow)))
        {
            _battery.To(0, left, middle - BatteryMark.Height / 2, withPages: open);
            _percent.To(0, left + BatteryMark.Width + 7, TextTop(Measured(PercentMark)), opacity: open ? 1 : 0, withPages: open);
            left += BatteryMark.Width + 9;
        }
        else { _battery.Away(); _percent.Away(); }

        if (closed && _timing)
        {
            var timer = Measured(TimerMark);
            _timer.To(0, left, middle - timer.Height / 2);
            left += timer.Width + 9;
        }
        else _timer.Away();

        if (closed && _awake)
        {
            var cup = Measured(CupMark);
            _cup.To(0, left == edge ? left : left - 2, middle - cup.Height / 2);
            left += cup.Width + 7;
        }
        else _cup.Away();

        if (open ? !_hasBattery && Tab != NotchTab.Calendar : closed && !music && InPill(PillMark.Date))
        {
            var date = Measured(DateMark);
            _date.To(0, left, TextTop(date), withPages: open);
            left += date.Width + 9;
        }
        else _date.Away();

        // From the right edge: weather or equalizer, processor and, once the tabs take its place in the middle, the time
        double right = edge;
        if (_hasWeather && (open ? Tab != NotchTab.Weather : closed && !music && InPill(PillMark.Weather)))
        {
            var degrees = Measured(DegreesMark);
            _degrees.To(1, -right - degrees.Width, TextTop(degrees), withPages: open);
            _sky.To(1, -right - degrees.Width - 4 - SkyMark.Width, middle - SkyMark.Height / 2, withPages: open);
            right += degrees.Width + 4 + SkyMark.Width + (open ? 15 : 11);
        }
        else { _sky.Away(); _degrees.Away(); }

        if (closed && !music && InPill(PillMark.Processor) && ProcessorText.Text.Length > 0)
        {
            var processor = Measured(ProcessorMark);
            _processor.To(1, -right - processor.Width, middle - processor.Height / 2);
            right += processor.Width + 11;
        }
        else _processor.Away();

        if (closed && music)
        {
            _equalizer.To(1, -right - Equalizer.Width, middle - Equalizer.Height / 2);
            right += Equalizer.Width + 11;
        }
        else if (open && Tab == NotchTab.Music && _track.HasTrack) _equalizer.To(1, -Inset - Equalizer.Width, ContentTop + 2, withPages: true);
        else _equalizer.Away();

        var clock = Measured(ClockMark);
        double half = InPill(PillMark.Clock) ? clock.Width / 2 : 0; // of what is in the middle of the closed notch
        if (closed && half > 0) _clock.To(0.5, -half, TextTop(clock));
        else if (open && Tab != NotchTab.Calendar) _clock.To(1, -right - clock.Width, TextTop(clock), withPages: true);
        else _clock.Away();

        if (closed && _unread > 0) _dot.To(0.5, half > 0 ? half + 6 : -UnreadDot.Width / 2, middle - UnreadDot.Height / 2);
        else _dot.Away();

        if (closed)
        {
            // The time stays in the middle, so both sides get as much room as the fuller one needs
            double side = Math.Max(left, right + (_unread > 0 ? UnreadDot.Width + 6 : 0)) + 4 + half;
            _pillWidth = Math.Max(ClosedSize.Width, 2 * Math.Ceiling(side));
        }
        var size = Mode switch
        {
            NotchMode.Open => OpenSize,
            NotchMode.Banner => new Size(BannerWidth, _bannerHeight),
            _ => PillSize,
        };
        (_width.Target, _height.Target) = (size.Width, size.Height);
        _coverBlend.Target = _tint.Target = _dye.Target = 1;
    }

    private void GrowCover(double side)
    {
        _coverSide.Target = side;
        if (!_cover.Visible) _coverSide.Snap(); // it appears at its size, too
    }

    private void Apply()
    {
        Func<double, double>? snap = null;
        if (Motion.AtRest)
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            snap = v => Math.Round(v * scale) / scale;
        }
        double Snap(double v) => snap?.Invoke(v) ?? v;

        double w = Snap(Math.Max(80, _width.Value)), h = Snap(Math.Max(24, _height.Value)), left = Snap((Width - w) / 2);
        double grown = Math.Clamp((h - ClosedSize.Height) / (OpenSize.Height - ClosedSize.Height), 0, 1), said = Math.Clamp(_said.Value, 0, 1);
        Outline = new Rect(left, 0, w, h);
        var outline = NotchShape.Create(left, w, h, corner: 15 + 19 * grown + 1.6 * said, ear: 7 + 5 * grown);
        Body.Data = Rim.Data = outline;
        var body = _bodyFrom.Toward(_look.Body, _dye.Value);
        if (body != _body) Body.Fill = (_body = body).Brush();
        // The pill is part of the edge of the screen. What comes out of it floats above the windows
        Show(Shadow, Math.Min(1, grown * 2));
        Shadow.Follow(Outline);
        Stage.Clip = Motion.AtRest ? null : outline;

        double open = Math.Clamp((_open.Value - 0.3) / 0.6, 0, 1);
        PagesScale.ScaleX = PagesScale.ScaleY = 0.9 + 0.1 * Math.Clamp(_open.Value, 0, 1);
        foreach (var p in _pages) p.Apply(open);
        _switchPage.Apply(1);
        _listPage.Apply(1);
        foreach (var (tile, lit) in _switches) tile.Lit = lit.Value;

        Show(Banner, Math.Clamp((_banner.Value - 0.5) / 0.4, 0, 1));
        // While it is pushed up it leaves through the top
        double pushed = Mode == NotchMode.Banner && Banner.Pressed ? Math.Min(0, h - _bannerHeight) : 0;
        Banner.RenderTransform = new TranslateTransform(Snap(left + (w - BannerWidth) / 2), pushed);

        Show(MessageMark, Math.Clamp((said - 0.6) / 0.35, 0, 1)); // once what it takes the place of is gone
        MessageMark.RenderTransform = new TranslateTransform(Snap(left + (w - MessageMark.Width) / 2), Snap((h - MessageMark.Height) / 2));
        MessageMark.Level = _level.Value;

        foreach (var g in new[] { _cover, _battery, _percent, _date, _sky, _degrees, _clock, _processor, _timer, _cup, _equalizer, _dot }) g.Apply(left, w, open, snap);
        double tabs = Snap(left + (w - Tabs.Width) / 2);
        Show(Tabs, open);
        Tabs.RenderTransform = new TranslateTransform(tabs, HeaderCenter - Tabs.Height / 2 - 6 * (1 - open));
        TabIndicator.X = _tabX.Value;
        // Between the middle of the pill and the right edge the time passes over the tabs. They show up behind it
        for (int i = 0; i < TabButtons.Children.Count; i++)
            TabButtons.Children[i].Opacity = _clock.Visible ? Math.Clamp((_clock.Left - tabs - (i + 0.5) * TabWidth) / TabWidth, 0, 1) : 1;

        Cover.Side = Snap(_coverSide.Value);
        Cover.Blend = _coverBlend.Value;

        double glow = Math.Clamp(_glow.Value, 0, 1) * open;
        Glow.Opacity = glow;
        Glow.Visibility = glow < 0.01 ? Visibility.Hidden : Visibility.Visible;
        if (glow < 0.01) return;
        Glow.Data = outline;
        var light = Fill.Blend(_glowFrom, _glowTo, _tint.Value);
        GlowBrush.Center = GlowBrush.GradientOrigin = new Point(left + Inset + CoverArt.Big / 2, ContentTop + CoverArt.Big / 2);
        GlowInner.Color = Color.FromArgb(0x5C, light.R, light.G, light.B);
        GlowMiddle.Color = Color.FromArgb(0x24, light.R, light.G, light.B);
        GlowOuter.Color = Color.FromArgb(0x00, light.R, light.G, light.B);
    }

    private static void Show(UIElement e, double opacity)
    {
        e.Opacity = opacity;
        e.Visibility = opacity < 0.01 ? Visibility.Hidden : Visibility.Visible;
    }

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        var tab = (NotchTab)Array.IndexOf(_tabButtons, sender);
        if (tab == Tab) ShowList(null); // back to where the tab starts
        SelectTab(tab);
    }

    private void Mark_Click(object sender, MouseButtonEventArgs e) => SelectTab(
        sender == BatteryMark || sender == PercentMark ? NotchTab.System
        : sender == SkyMark || sender == DegreesMark ? NotchTab.Weather
        : NotchTab.Calendar);

    /// <summary>The wheel over the header goes through the tabs.</summary>
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (Mode != NotchMode.Open || e.GetPosition(this).Y > ContentTop - 6) return;
        e.Handled = true;
        _wheel += e.Delta / 120.0; // touchpads send many small steps
        int steps = (int)_wheel;
        if (steps == 0) return;
        _wheel -= steps;
        SelectTab(_tabs[Math.Clamp(_tabs.IndexOf(Tab) - steps, 0, _tabs.Count - 1)]);
    }

    /// <summary>A tab's content. It comes in from the side the tab is on and leaves to the other one.</summary>
    private sealed class Page
    {
        private const double Way = 34;

        private readonly FrameworkElement _view;
        private readonly TranslateTransform _move = new();
        private readonly Spring _x;
        public readonly Spring Opacity;

        public Page(FrameworkElement view, Motion motion)
        {
            _view = view;
            _view.RenderTransform = _move;
            _x = motion.Add(0, stiffness: 320, damping: 30);
            Opacity = motion.Add(0, 0.004, stiffness: 420, damping: 42);
        }

        public void Enter(int side)
        {
            if (Motion.Fade(Opacity.Value) < 0.05) (_x.Value, _x.Velocity) = (side * Way, 0);
            (_x.Target, Opacity.Target) = (0, 1);
        }

        public void Leave(int side) => (_x.Target, Opacity.Target) = (side * Way, 0);

        public void Snap() { _x.Snap(); Opacity.Snap(); }

        public void Apply(double open)
        {
            Show(_view, Motion.Fade(Opacity.Value) * open);
            _view.IsHitTestVisible = Opacity.Target > 0;
            _move.X = _x.Value;
        }
    }
}
