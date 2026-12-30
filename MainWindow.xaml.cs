using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using NotchWin.Services;

namespace NotchWin;

public record ShelfItem(string Name, string Path);

public partial class MainWindow : Window
{
    private enum Mode { Collapsed, Peek, Expanded }

    private static readonly Size CollapsedSize = new(260, 34);
    private static readonly Size PeekSize = new(420, 74);
    private static readonly Size ExpandedSize = new(540, 214);
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private readonly MediaService _media = new();
    private readonly AudioService _audio = new();
    private readonly SystemStats _stats = new();
    private readonly NotificationService _notifs = new();
    private readonly WeatherService _weather = new();
    private readonly Settings _settings;
    private SettingsWindow? _settingsWindow;
    private readonly ObservableCollection<ShelfItem> _shelf = new();

    private readonly DispatcherTimer _collapseTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _peekTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _notifTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _weatherTimer = new() { Interval = TimeSpan.FromMinutes(15) };

    private readonly Spring _w = new(CollapsedSize.Width);
    private readonly Spring _h = new(CollapsedSize.Height);
    private bool _animating;
    private TimeSpan _lastFrame;

    private FrameworkElement[] _panels = Array.Empty<FrameworkElement>();
    private Button[] _tabBtns = Array.Empty<Button>();

    private Mode _mode = Mode.Collapsed;
    private bool _dragging;
    private int _tab;
    private int _unseen;
    private DateTime _calBuiltFor = DateTime.MinValue;

    private Point _dragStart;
    private ShelfItem? _dragItem;

    public MainWindow(Settings settings)
    {
        _settings = settings;
        InitializeComponent();

        _panels = new FrameworkElement[] { Panel0, Panel1, Panel2, Panel3, Panel4, Panel5 };
        _tabBtns = new[] { TabBtn0, TabBtn1, TabBtn2, TabBtn3, TabBtn4, TabBtn5 };
        ShelfList.ItemsSource = _shelf;
        _shelf.CollectionChanged += (_, _) =>
            ShelfHint.Visibility = _shelf.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        AutoStartItem.IsChecked = _settings.AutoStart;
        AutoHideItem.IsChecked = _settings.AutoHide;

        PlaceWindow();
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(PlaceWindow);
        SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode != PowerModes.Resume) return;
            Dispatcher.BeginInvoke(() =>
            {
                _weather.LocationMayHaveChanged();
                _ = RefreshWeatherAsync();
            });
        };
        SelectTab(0);
        ApplyShape();

        _collapseTimer.Tick += (_, _) => { _collapseTimer.Stop(); if (!_dragging && DateTime.UtcNow >= _keepOpenUntil) GoTo(Mode.Collapsed); };
        _peekTimer.Tick += (_, _) => { _peekTimer.Stop(); if (_mode == Mode.Peek && !Notch.IsMouseOver && !_peekPressed) GoTo(Mode.Collapsed); };
        _tick.Tick += (_, _) => OnTick();
        _notifTimer.Tick += async (_, _) => await PollNotificationsAsync();
        _weatherTimer.Tick += async (_, _) => await RefreshWeatherAsync();

        Notch.MouseEnter += (_, _) =>
        {
            _collapseTimer.Stop();
            if (_mode == Mode.Peek)
            {
                _peekTimer.Stop();
                _peekExpandTimer.Start();
                return;
            }
            GoTo(Mode.Expanded);
        };
        Notch.MouseLeave += (_, _) =>
        {
            _peekExpandTimer.Stop();
            if (_dragging || _peekPressed) return;
            if (_mode == Mode.Peek) { _peekTimer.Interval = TimeSpan.FromSeconds(1.5); _peekTimer.Start(); }
            else _collapseTimer.Start();
        };
        _peekExpandTimer.Tick += (_, _) =>
        {
            _peekExpandTimer.Stop();
            if (_mode != Mode.Peek) return;
            SelectTab(NotifTab);
            GoTo(Mode.Expanded);
        };
        PeekView.MouseLeftButtonDown += (_, e) =>
        {
            if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
            _peekPressed = true;
            _peekPress = e.GetPosition(this);
            _peekDragDy = 0;
            _peekExpandTimer.Stop();
            _peekTimer.Stop();
            PeekView.CaptureMouse();
            e.Handled = true;
        };
        PeekView.MouseMove += (_, e) =>
        {
            if (!_peekPressed) return;
            _peekDragDy = Math.Min(0, e.GetPosition(this).Y - _peekPress.Y);
            if (_peekDragDy > -4) return;
            _h.Value = _h.Target = Math.Max(CollapsedSize.Height, PeekSize.Height + _peekDragDy);
            _h.Velocity = 0;
            ApplyShape();
        };
        PeekView.MouseLeftButtonUp += (_, e) =>
        {
            if (!_peekPressed) return;
            _peekPressed = false;
            PeekView.ReleaseMouseCapture();
            e.Handled = true;
            var p = e.GetPosition(this);
            double moved = Math.Abs(p.X - _peekPress.X) + Math.Abs(p.Y - _peekPress.Y);

            if (_peekDragDy < -18) DismissPeek();
            else if (moved < 6) { if (_peekItem != null) _ = OpenNotificationAsync(_peekItem); }
            else
            {
                _h.Target = PeekSize.Height;
                StartAnimating();
                _peekTimer.Interval = TimeSpan.FromSeconds(1.5);
                _peekTimer.Start();
            }
        };
        PeekClose.MouseEnter += (_, _) => _peekExpandTimer.Stop();
        DragEnter += OnDragEnterFiles;
        DragOver += (_, e) => { e.Effects = DropEffect(e); e.Handled = true; _collapseTimer.Stop(); };
        DragLeave += (_, _) => { if (!_dragging) _collapseTimer.Start(); };
        Drop += OnDropFiles;

        _media.Changed += () => Dispatcher.BeginInvoke(UpdateMedia);
        VolPill.SizeChanged += (_, _) => SetVolumeUi(_audio.Muted ? 0 : _audio.Volume * 100);
        BrightPill.SizeChanged += (_, _) => { if (_brightLevel >= 0) SetPillUi(BrightPill, BrightFill, BrightIcon, BrightLabel, BrightText, _brightLevel); };

        Loaded += async (_, _) =>
        {
            OnTick();
            _tick.Start();
            _ = _brightness.RefreshAsync();
            await _media.InitAsync();
            await _notifs.InitAsync();
            await PollNotificationsAsync();
            _notifTimer.Start();
            await RefreshWeatherAsync();
            _weatherTimer.Start();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        var ex = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(ex));

        SetClickThrough(true);
        _hoverPoll.Tick += (_, _) => PollHover();
        _hoverPoll.Start();
        _fgPoll.Tick += (_, _) => PollForeground();
        _fgPoll.Start();

        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        bool ok = NativeMethods.RegisterHotKey(_hwnd, HideHotkeyId,
            NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, 0x4E );
        Log.Write(ok ? "Hotkey Win+Alt+N registered" : "Hotkey Win+Alt+N is taken by another app");
    }

    private const int HideHotkeyId = 1;

    private enum FgState { Normal, Maximized, Fullscreen }
    private bool _hidden;
    private bool _forceShow;
    private bool _shown = true;
    private FgState _fg = FgState.Normal;
    private IntPtr _lastFg;
    private readonly DispatcherTimer _fgPoll = new() { Interval = TimeSpan.FromMilliseconds(250) };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HideHotkeyId)
        {
            OnHideHotkey();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void OnHideHotkey()
    {
        if (_shown)
        {
            _hidden = true;
            _forceShow = false;
            _collapseTimer.Stop();
            _peekTimer.Stop();
            GoTo(Mode.Collapsed);
        }
        else ShowAnyway();
        ApplyVisibility();
    }

    private void ShowAnyway()
    {
        _hidden = false;
        if (AutoHidden) _forceShow = true;
    }

    private DateTime _keepOpenUntil;

    /// <summary>For people who start NotchWin again because they can't find it.</summary>
    internal void Reveal()
    {
        ShowAnyway();
        _keepOpenUntil = DateTime.UtcNow + TimeSpan.FromSeconds(2.5);
        GoTo(Mode.Expanded);
        ApplyVisibility();
    }

    private void Hide_Click(object sender, RoutedEventArgs e) => OnHideHotkey();

    private bool AutoHidden => _settings.AutoHide && _fg != FgState.Normal && !_forceShow;

    private bool ShouldShow => !_hidden && (!AutoHidden || _mode != Mode.Collapsed);

    private void ApplyVisibility()
    {
        bool show = ShouldShow;
        if (show == _shown) return;
        _shown = show;
        var root = (UIElement)Content;
        if (show)
        {
            Show();
            SetClickThrough(_mode == Mode.Collapsed);
            root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
        }
        else
        {
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200));
            fade.Completed += (_, _) => { if (!_shown) Hide(); };
            root.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void PollForeground()
    {
        var fg = NativeMethods.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == _hwnd) return;
        NativeMethods.GetWindowThreadProcessId(fg, out uint pid);
        if (pid == Environment.ProcessId) return;

        var sb = new System.Text.StringBuilder(128);
        NativeMethods.GetClassName(fg, sb, sb.Capacity);
        string cls = sb.ToString();

        if (cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow"
            or "XamlExplorerHostIslandWindow" or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow")
            return;

        if (fg != _lastFg) { _lastFg = fg; _forceShow = false; }

        FgState state = FgState.Normal;
        if (cls is not ("Progman" or "WorkerW") &&
            NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST) ==
            NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST))
        {
            if (IsFullscreen(fg)) state = FgState.Fullscreen;
            else if (NativeMethods.IsZoomed(fg)) state = FgState.Maximized;
        }
        _fg = state;
        ApplyVisibility();
    }

    private static bool IsFullscreen(IntPtr hwnd)
    {
        var mi = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST), ref mi)) return false;
        if (!NativeMethods.GetWindowRect(hwnd, out var r)) return false;
        bool covers = r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                      r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;
        return covers && !hasCaption;
    }

    private void AutoHide_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoHideItem.IsChecked;
        ChangeSettings(s => s.AutoHide = on);
    }

    private IntPtr _hwnd;
    private readonly DispatcherTimer _hoverPoll = new() { Interval = HoverPolling.Fast };
    private DateTime? _hoverSince;
    private DateTime _pointerMoved;
    private Point _pointer;
    private static readonly TimeSpan HoverDelay = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan RevealDelay = TimeSpan.FromMilliseconds(300);

    private void SetClickThrough(bool on)
    {
        if (_hwnd == IntPtr.Zero) return;
        var ex = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex = on ? ex | NativeMethods.WS_EX_TRANSPARENT : ex & ~(long)NativeMethods.WS_EX_TRANSPARENT;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(ex));
    }

    private void SetHoverInterval(TimeSpan interval)
    {
        if (_hoverPoll.Interval != interval) _hoverPoll.Interval = interval; // setting it restarts the timer
    }

    private void PollHover()
    {
        if (_hidden || !NativeMethods.GetCursorPos(out var cp)) { _hoverSince = null; SetHoverInterval(HoverPolling.Idle); return; }
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget == null) return;
        var p = src.CompositionTarget.TransformFromDevice.Transform(new Point(cp.X, cp.Y));

        if (p != _pointer) (_pointer, _pointerMoved) = (p, DateTime.UtcNow);

        double left = Left + (Width - CollapsedSize.Width) / 2;
        SetHoverInterval(_mode == Mode.Collapsed
            ? HoverPolling.IntervalFor(p, new Rect(left, Top, CollapsedSize.Width, CollapsedSize.Height), still: DateTime.UtcNow - _pointerMoved)
            : HoverPolling.Fast);

        if (_mode == Mode.Expanded)
        {
            double l = Left + (Width - Notch.ActualWidth) / 2;
            bool inside = p.X >= l - 2 && p.X <= l + Notch.ActualWidth + 2 && p.Y >= Top && p.Y <= Top + Notch.ActualHeight + 2;
            if (inside || _dragging || Notch.ContextMenu?.IsOpen == true) _collapseTimer.Stop();
            else if (!_collapseTimer.IsEnabled) _collapseTimer.Start();
            return;
        }
        if (_mode != Mode.Collapsed) { _hoverSince = null; return; }

        bool autoHidden = !_shown;
        if (autoHidden && _fg == FgState.Fullscreen) { _hoverSince = null; return; }

        double hotHeight = autoHidden ? 3 : CollapsedSize.Height;
        bool over = p.X >= left && p.X <= left + CollapsedSize.Width && p.Y >= Top && p.Y <= Top + hotHeight;

        if (!over) { _hoverSince = null; return; }
        _hoverSince ??= DateTime.Now;
        if (DateTime.Now - _hoverSince >= (autoHidden ? RevealDelay : HoverDelay))
        {
            _hoverSince = null;
            _collapseTimer.Stop();
            GoTo(Mode.Expanded);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        NativeMethods.UnregisterHotKey(_hwnd, HideHotkeyId);
        _audio.Dispose();
        base.OnClosed(e);
    }

    private void PlaceWindow()
    {
        // SystemParameters.PrimaryScreenWidth is measured in the DPI the process started with, so it
        // goes stale when the display scale changes while the app runs (the notch drifts sideways).
        // Use the primary monitor's physical pixels and this window's current DPI instead.
        var mi = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        var mon = NativeMethods.MonitorFromPoint(default, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (mon == IntPtr.Zero || !NativeMethods.GetMonitorInfo(mon, ref mi) || scale <= 0)
        {
            Top = 0;
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            return;
        }
        double monLeft = mi.rcMonitor.Left / scale;
        double monWidth = (mi.rcMonitor.Right - mi.rcMonitor.Left) / scale;
        Top = mi.rcMonitor.Top / scale;
        Left = monLeft + (monWidth - Width) / 2;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(PlaceWindow);
    }

    private void GoTo(Mode mode)
    {
        if (_mode == mode) return;
        _mode = mode;
        SetClickThrough(mode == Mode.Collapsed);

        var target = mode switch
        {
            Mode.Expanded => ExpandedSize,
            Mode.Peek => PeekSize,
            _ => CollapsedSize,
        };
        _w.Target = target.Width;
        _h.Target = target.Height;

        bool opening = mode != Mode.Collapsed;
        foreach (var s in new[] { _w, _h })
        {
            s.Stiffness = opening ? 300 : 340;
            s.Damping = opening ? 27 : 36;
        }

        SetView(CollapsedView, mode == Mode.Collapsed, opening ? 0 : 140);
        SetView(PeekView, mode == Mode.Peek, 90);
        SetView(ExpandedView, mode == Mode.Expanded, 90);

        if (mode == Mode.Expanded)
        {
            _peekTimer.Stop();
            UpdateMedia();
            if (_tab == NotifTab) ClearBadge();
            OnTick();
        }

        UpdateEqualizer();
        StartAnimating();
        ApplyVisibility();
    }

    private void StartAnimating()
    {
        if (_animating) return;
        _animating = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return;
        double dt = _lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Clamp((now - _lastFrame).TotalSeconds, 0, 1.0 / 30);
        _lastFrame = now;

        _w.Step(dt);
        _h.Step(dt);
        _tabX.Step(dt);
        TabIndicatorX.X = _tabX.Value;

        if (_w.Settled && _h.Settled && _tabX.Settled)
        {
            _w.Snap();
            _h.Snap();
            _tabX.Snap();
            TabIndicatorX.X = _tabX.Value;
            CompositionTarget.Rendering -= OnFrame;
            _animating = false;
        }
        ApplyShape();
    }

    private void ApplyShape()
    {
        double w = Math.Max(40, _w.Value), h = Math.Max(20, _h.Value);
        Notch.Width = w;
        Notch.Height = h;

        double p = Math.Clamp((h - CollapsedSize.Height) / (ExpandedSize.Height - CollapsedSize.Height), 0, 1.15);
        double r = 17 + 15 * Math.Min(p, 1);
        Notch.CornerRadius = new CornerRadius(0, 0, r, r);

        Glow.Width = w + 36;
        Glow.Height = h + 44;
        Glow.Opacity = Math.Clamp(p, 0, 1) * 0.6;
    }

    private static void SetView(FrameworkElement view, bool visible, int delayMs)
    {
        view.IsHitTestVisible = visible;
        var a = visible
            ? new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { BeginTime = TimeSpan.FromMilliseconds(delayMs) }
            : new DoubleAnimation(0, TimeSpan.FromMilliseconds(100));
        a.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        view.BeginAnimation(OpacityProperty, a);
    }

    private void Tab_Click(object sender, RoutedEventArgs e) => SelectTab(int.Parse((string)((Button)sender).Tag));

    private readonly Spring _tabX = new(0) { Stiffness = 380, Damping = 30 };
    private const double TabSlot = 46;
    private static readonly SolidColorBrush TabOn = new(Colors.White);
    private static readonly SolidColorBrush TabOff = new(Color.FromArgb(0x94, 0xFF, 0xFF, 0xFF));

    private void SelectTab(int i)
    {
        bool changed = i != _tab;
        _tab = i;
        for (int k = 0; k < _panels.Length; k++)
        {
            bool on = k == i;
            _panels[k].Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _tabBtns[k].Foreground = on ? TabOn : TabOff;
        }

        _tabX.Target = i * TabSlot;
        if (_mode == Mode.Expanded) StartAnimating(); else { _tabX.Snap(); TabIndicatorX.X = _tabX.Value; }
        if (changed && _mode == Mode.Expanded) AnimatePanelIn(_panels[i]);

        if (i == 3) BuildCalendar(force: true);
        if (i == 4) UpdateWeatherPanel();
        if (i == NotifTab) ClearBadge();
        UpdateEqualizer();
        OnTick();
    }

    private const int NotifTab = 5;

    private static void AnimatePanelIn(FrameworkElement panel)
    {
        var scale = new ScaleTransform(0.96, 0.96);
        var move = new TranslateTransform(0, 6);
        panel.RenderTransformOrigin = new Point(0.5, 0.5);
        panel.RenderTransform = new TransformGroup { Children = { scale, move } };

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(380);
        panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 } });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 } });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, dur) { EasingFunction = ease });
    }

    private void UpdateWeatherPanel()
    {
        if (!_weather.HasData)
        {
            WxCity.Text = _weather.Gap switch
            {
                WeatherGap.NoLocation => "Location is off",
                WeatherGap.Offline => "No connection",
                _ => "Loading…",
            };
            return;
        }
        WxCity.Text = _weather.City.Length > 0 ? _weather.City : "My location";
        WxTemp.Text = Formatting.Degrees(_weather.Temperature, Fahrenheit);
        WxCond.Text = _weather.Condition;
        WxHiLo.Text = $"H:{Formatting.Degrees(_weather.High, Fahrenheit)}   L:{Formatting.Degrees(_weather.Low, Fahrenheit)}";

        double uv = _weather.UvIndex;
        string uvLevel = uv < 3 ? "Low" : uv < 6 ? "Moderate" : uv < 8 ? "High" : "Very High";
        WxUv.Text = $"UV {Math.Round(uv):0} {uvLevel}";
        WxWind.Text = Formatting.Wind(_weather.WindKmh, Fahrenheit);
        WxHum.Text = $"{_weather.Humidity}%";

        WxHourly.Children.Clear();
        for (int i = 0; i < _weather.Hourly.Count; i++)
        {
            var h = _weather.Hourly[i];
            var canvas = new Canvas { Width = 24, Height = 24 };
            WeatherIcons.Draw(canvas, h.Kind, h.IsDay);
            var cell = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            cell.Children.Add(new TextBlock
            {
                Text = i == 0 ? "Now" : Formatting.Hour(h.Time, CultureInfo.CurrentCulture),
                Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF)),
                FontSize = 11, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            cell.Children.Add(new Viewbox { Width = 20, Height = 20, Margin = new Thickness(0, 4, 0, 4), Child = canvas });
            cell.Children.Add(new TextBlock
            {
                Text = Formatting.Degrees(h.Temp, Fahrenheit),
                Foreground = Brushes.White,
                FontSize = 13, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            WxHourly.Children.Add(cell);
        }
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        PillTime.Text = Formatting.Clock(now, CultureInfo.CurrentCulture);

        _stats.Update();
        UpdatePillBattery();

        if (_mode != Mode.Expanded) return;

        switch (_tab)
        {
            case 0:
                var (pos, dur) = _media.Timeline();
                if (!SeekSlider.IsMouseCaptureWithin)
                {
                    SeekSlider.Maximum = Math.Max(1, dur.TotalSeconds);
                    SeekSlider.Value = pos.TotalSeconds;
                    PosText.Text = Formatting.Duration(pos);
                }
                DurText.Text = Formatting.Duration(dur);
                break;
            case 2:
                UpdateSystemPanel();
                break;
            case 3:
                BigClock.Text = PillTime.Text;
                DateText.Text = now.ToString("dddd, MMMM d", En);
                BuildCalendar(force: false);
                break;
        }
    }

    private (int Percent, bool Charging)? _shownBattery;

    private void UpdatePillBattery()
    {
        int pct = _stats.BatteryPercent;
        // Runs every second, and new brushes make WPF redraw the window even when they have the same color
        if (_shownBattery == (pct, _stats.Charging)) return;
        _shownBattery = (pct, _stats.Charging);

        if (pct < 0) { PillBattery.Visibility = Visibility.Collapsed; return; }
        PillBattery.Visibility = Visibility.Visible;

        const double inner = 24 - 2 * 1.2 - 2 * 1.4;
        PillBatFill.Width = Math.Max(1.5, inner * pct / 100.0);
        PillBatFill.Background = _stats.Charging
            ? new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58))
            : pct <= 20 ? new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A)) : Brushes.White;
        PillBolt.Visibility = _stats.Charging ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RefreshWeatherAsync()
    {
        bool ok = await _weather.RefreshAsync(_settings.City) && _weather.HasData;
        _weatherTimer.Interval = ok ? TimeSpan.FromMinutes(15) : TimeSpan.FromSeconds(30);
        ShowWeather();
    }

    private bool Fahrenheit => _settings.Fahrenheit ?? _weather.CountryUsesFahrenheit;

    private void ShowWeather()
    {
        PillWeather.Visibility = _weather.HasData ? Visibility.Visible : Visibility.Collapsed;
        if (_weather.HasData)
        {
            WeatherIcons.Draw(WeatherCanvas, _weather.Kind, _weather.IsDay);
            PillTemp.Text = Formatting.Degrees(_weather.Temperature, Fahrenheit);
        }
        UpdateWeatherPanel();
        _settingsWindow?.ShowValues(_settings, Fahrenheit);
    }

    private void UpdateMedia()
    {
        var track = _media.Current;
        TitleText.Text = track.Title.Length > 0 ? track.Title : "Nothing playing";
        ArtistText.Text = track.Artist;
        ArtBrush.ImageSource = track.Cover;
        PlayIcon.Data = Geometry.Parse(track.Playing
            ? "M6.5,4.5 H10 V19.5 H6.5 Z M14,4.5 H17.5 V19.5 H14 Z"
            : "M7,4.5 L19.5,12 L7,19.5 Z");

        var green = new SolidColorBrush(Color.FromRgb(0x1E, 0xD7, 0x60));
        ShuffleBtn.Foreground = track.Shuffle ? green : Brushes.White;
        ShuffleDot.Visibility = track.Shuffle ? Visibility.Visible : Visibility.Collapsed;
        ShuffleBtn.Opacity = track.CanShuffle ? 1 : 0.35;
        bool rep = track.Repeat != RepeatMode.Off;
        RepeatBtn.Foreground = rep ? green : Brushes.White;
        RepeatBtn.Content = track.Repeat == RepeatMode.One ? "" : "";
        RepeatDot.Visibility = rep ? Visibility.Visible : Visibility.Collapsed;
        RepeatBtn.Opacity = track.CanRepeat ? 1 : 0.35;
        SeekSlider.IsEnabled = track.CanSeek;

        UpdateEqualizer();
        OnTick();
    }

    private bool _eqRunning;
    private static readonly double[] EqDurations = { 0.42, 0.55, 0.36, 0.61, 0.48 };

    private void UpdateEqualizer()
    {
        Equalizer.Visibility = _media.Current.Playing ? Visibility.Visible : Visibility.Hidden;
        bool run = _media.Current.Playing && _mode == Mode.Expanded && _tab == 0;
        if (run == _eqRunning) return;
        _eqRunning = run;
        int i = 0;
        foreach (System.Windows.Shapes.Rectangle bar in Equalizer.Children)
        {
            var st = (ScaleTransform)bar.RenderTransform;
            if (run)
            {
                var a = new DoubleAnimation(0.25, 1, TimeSpan.FromSeconds(EqDurations[i % EqDurations.Length]))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                    BeginTime = TimeSpan.FromMilliseconds(-90 * i),
                };
                Timeline.SetDesiredFrameRate(a, 30);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
            else
            {
                st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.3, TimeSpan.FromMilliseconds(250)));
            }
            i++;
        }
    }

    private void Shuffle_Click(object s, RoutedEventArgs e) => _media.ToggleShuffle();
    private void Repeat_Click(object s, RoutedEventArgs e) => _media.CycleRepeat();

    private void Seek_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _media.Seek(TimeSpan.FromSeconds(SeekSlider.Value));
        PosText.Text = Formatting.Duration(TimeSpan.FromSeconds(SeekSlider.Value));
    }

    private void PlayPause_Click(object s, RoutedEventArgs e) => _media.PlayPause();
    private void Next_Click(object s, RoutedEventArgs e) => _media.Next();
    private void Prev_Click(object s, RoutedEventArgs e) => _media.Previous();

    private void UpdateSystemPanel()
    {
        int cpu = _stats.CpuPercent;
        CpuText.Text = cpu + "%";
        CpuSub.Text = cpu < 10 ? "Idle" : cpu < 35 ? "Light load" : cpu < 75 ? "Busy" : "Heavy load";
        SetRing(CpuRing, cpu);

        RamText.Text = _stats.RamPercent + "%";
        RamSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", _stats.MemUsedGB, _stats.MemTotalGB);
        SetRing(RamRing, _stats.RamPercent);

        int bat = _stats.BatteryPercent;
        if (bat >= 0)
        {
            BatText.Text = bat + "%";
            SetRing(BatRing, bat);
            BatLabel.Text = _stats.Charging ? "Charging" : "Battery";
            BatSub.Text = _stats.PluggedIn
                ? (bat >= 100 ? "Fully charged" : "Plugged in")
                : _stats.TimeLeft is { } t ? $"{(int)t.TotalHours}h {t.Minutes}m left" : "On battery";
            BatRing.Stroke = new SolidColorBrush(!_stats.Charging && bat <= 20 ? Color.FromRgb(0xFF, 0x45, 0x3A) : Color.FromRgb(0x30, 0xD1, 0x58));
        }
        else
        {
            BatText.Text = "AC";
            SetRing(BatRing, 100);
            BatLabel.Text = "Power";
            BatSub.Text = "No battery";
        }

        if (!VolPill.IsMouseCaptured) SetVolumeUi(_audio.Muted ? 0 : _audio.Volume * 100);
        _ = UpdateBrightnessPillAsync();
    }

    private static void SetRing(System.Windows.Shapes.Path ring, double percent)
    {
        const double size = 52, stroke = 4.5;
        double r = (size - stroke) / 2, c = size / 2;
        double pct = Math.Clamp(percent / 100.0, 0, 0.9999);
        if (pct <= 0.001) { ring.Data = Geometry.Empty; return; }

        double angle = pct * 2 * Math.PI;
        var start = new Point(c, c - r);
        var end = new Point(c + r * Math.Sin(angle), c - r * Math.Cos(angle));
        var fig = new PathFigure { StartPoint = start, IsClosed = false };
        fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, pct > 0.5, SweepDirection.Clockwise, true));
        var g = new PathGeometry();
        g.Figures.Add(fig);
        g.Freeze();
        ring.Data = g;
    }

    private static readonly SolidColorBrush DarkInk = new(Color.FromRgb(0x11, 0x18, 0x27));

    private void SetVolumeUi(double pct) => SetPillUi(VolPill, VolFill, VolIcon, VolLabel, VolText, pct);

    private static void SetPillUi(Border pill, Border fill, System.Windows.Shapes.Path icon, TextBlock label, TextBlock value, double pct)
    {
        pct = Math.Clamp(Math.Round(pct), 0, 100);
        double width = Math.Max(0, pill.ActualWidth - 2);
        double w = width * pct / 100.0;
        fill.Width = w;
        double rl = Math.Min(15, w / 2);
        double rr = Math.Min(Math.Max(4, 15 - (width - w)), w / 2);
        fill.CornerRadius = new CornerRadius(rl, rr, rr, rl);
        value.Text = (int)pct + "%";

        icon.Stroke = w > 25 ? DarkInk : Brushes.White;
        label.Foreground = w > 44 + label.ActualWidth / 2 ? DarkInk : Brushes.White;
        value.Foreground = w > width - 16 - value.ActualWidth / 2 ? DarkInk : Brushes.White;
    }

    private readonly BrightnessService _brightness = new();
    private int _brightLevel = -1;

    private async Task UpdateBrightnessPillAsync()
    {
        ShowBrightness();
        await _brightness.RefreshAsync(); // it takes a few milliseconds, and the keyboard can change it too
        ShowBrightness();
    }

    private void ShowBrightness()
    {
        bool on = _brightness.Level != null;
        BrightPill.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        BrightGap.Width = new GridLength(on ? 8 : 0);
        BrightCol.Width = on ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (_brightness.Level is not { } level || BrightPill.IsMouseCaptured) return;
        _brightLevel = level;
        SetPillUi(BrightPill, BrightFill, BrightIcon, BrightLabel, BrightText, _brightLevel);
    }

    private void SetBrightnessFromMouse(MouseEventArgs e)
    {
        double pct = Math.Clamp(100 * e.GetPosition(BrightPill).X / Math.Max(1, BrightPill.ActualWidth), 0, 100);
        _brightLevel = (int)Math.Round(pct);
        _brightness.Set(_brightLevel);
        SetPillUi(BrightPill, BrightFill, BrightIcon, BrightLabel, BrightText, pct);
    }

    private void BrightPill_Down(object sender, MouseButtonEventArgs e) { BrightPill.CaptureMouse(); SetBrightnessFromMouse(e); e.Handled = true; }
    private void BrightPill_Move(object sender, MouseEventArgs e) { if (BrightPill.IsMouseCaptured) SetBrightnessFromMouse(e); }
    private void BrightPill_Up(object sender, MouseButtonEventArgs e) { BrightPill.ReleaseMouseCapture(); }

    private void BrightPill_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (_brightness.Level is not { } level) return;
        _brightLevel = Math.Clamp(level + (e.Delta > 0 ? 5 : -5), 0, 100);
        _brightness.Set(_brightLevel);
        SetPillUi(BrightPill, BrightFill, BrightIcon, BrightLabel, BrightText, _brightLevel);
        e.Handled = true;
    }

    private void SetVolumeFromMouse(MouseEventArgs e)
    {
        double pct = 100 * e.GetPosition(VolPill).X / Math.Max(1, VolPill.ActualWidth);
        pct = Math.Clamp(pct, 0, 100);
        _audio.Muted = false;
        _audio.Volume = pct / 100;
        SetVolumeUi(pct);
    }

    private void VolPill_Down(object sender, MouseButtonEventArgs e) { VolPill.CaptureMouse(); SetVolumeFromMouse(e); e.Handled = true; }
    private void VolPill_Move(object sender, MouseEventArgs e) { if (VolPill.IsMouseCaptured) SetVolumeFromMouse(e); }
    private void VolPill_Up(object sender, MouseButtonEventArgs e) { VolPill.ReleaseMouseCapture(); }

    private void VolPill_Wheel(object sender, MouseWheelEventArgs e)
    {
        double pct = Math.Clamp(_audio.Volume * 100 + (e.Delta > 0 ? 2 : -2), 0, 100);
        _audio.Muted = false;
        _audio.Volume = pct / 100;
        SetVolumeUi(pct);
        e.Handled = true;
    }

    private void BuildCalendar(bool force)
    {
        var today = DateTime.Today;
        if (!force && _calBuiltFor == today) return;
        _calBuiltFor = today;

        MonthText.Text = today.ToString("MMMM yyyy", En).ToUpper(En);
        CalGrid.Children.Clear();

        var firstDay = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        for (int i = 0; i < 7; i++)
            CalGrid.Children.Add(Cell(En.DateTimeFormat.GetDayName((DayOfWeek)(((int)firstDay + i) % 7))[..1], dim: true, highlight: false));

        var first = new DateTime(today.Year, today.Month, 1);
        int offset = Formatting.WeekOffset(first, firstDay);
        for (int i = 0; i < offset; i++) CalGrid.Children.Add(new TextBlock());
        int days = DateTime.DaysInMonth(today.Year, today.Month);
        for (int d = 1; d <= days; d++)
            CalGrid.Children.Add(Cell(d.ToString(), dim: false, highlight: d == today.Day));
    }

    private UIElement Cell(string text, bool dim, bool highlight)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 10.5,
            FontWeight = highlight ? FontWeights.Bold : FontWeights.Normal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = highlight ? Brushes.White : (Brush)FindResource(dim ? "Dim" : "Fg"),
        };
        return new Border
        {
            Width = 18,
            Height = 15,
            CornerRadius = new CornerRadius(7.5),
            Background = highlight ? new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A)) : Brushes.Transparent,
            Child = tb,
        };
    }

    private async Task PollNotificationsAsync()
    {
        var res = await _notifs.PollAsync();
        NotifEmpty.Text = _notifs.Allowed ? "No notifications" : "Turn on notification access in Windows Settings to see them here";
        if (res is not { } r)
        {
            if (!_notifs.Allowed) ShowNotifList(new List<NotifItem>());
            return;
        }

        // Rebuilding an unchanged list every two seconds costs CPU and resets the scroll position
        if (NotifList.ItemsSource is not List<NotifItem> shown || !shown.SequenceEqual(r.all)) ShowNotifList(r.all);
        if (r.fresh.Count == 0) return;
        var latest = r.fresh.OrderByDescending(n => n.Time).First();

        if (!(_mode == Mode.Expanded && _tab == NotifTab))
        {
            _unseen += r.fresh.Count;
            NotifBadgeText.Text = _unseen > 9 ? "9+" : _unseen.ToString();
            NotifBadge.Visibility = Visibility.Visible;
        }

        if (!_settings.Banners || _mode == Mode.Expanded || _hidden || (_fg == FgState.Fullscreen && _settings.AutoHide && !_forceShow)) return;

        PeekHeader.Text = latest.Header;
        PeekTitle.Text = latest.Title;
        PeekBody.Text = latest.Body;
        PeekBody.Visibility = latest.HasBody ? Visibility.Visible : Visibility.Collapsed;
        PeekIcon.ImageSource = latest.Icon;
        _peekItem = latest;
        GoTo(Mode.Peek);
        _peekTimer.Stop();
        _peekTimer.Interval = TimeSpan.FromSeconds(5);
        _peekTimer.Start();
    }

    private NotifItem? _peekItem;
    private readonly DispatcherTimer _peekExpandTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private bool _peekPressed;
    private Point _peekPress;
    private double _peekDragDy;

    private void DismissPeek()
    {
        _peekTimer.Stop();
        _peekExpandTimer.Stop();
        GoTo(Mode.Collapsed);
    }

    private void PeekClose_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_peekItem is { } item)
        {
            _notifs.Remove(item.Id);
            if (NotifList.ItemsSource is List<NotifItem> list)
                ShowNotifList(list.Where(n => n.Id != item.Id).ToList());
            if (_unseen > 0 && --_unseen == 0) ClearBadge();
            else if (_unseen > 0) NotifBadgeText.Text = _unseen > 9 ? "9+" : _unseen.ToString();
            _peekItem = null;
        }
        DismissPeek();
    }

    private async Task OpenNotificationAsync(NotifItem item)
    {
        _peekTimer.Stop();
        GoTo(Mode.Collapsed);
        if (!await NotificationActivator.ActivateAsync(item)) return;
        _notifs.Remove(item.Id);
        if (NotifList.ItemsSource is List<NotifItem> list)
            ShowNotifList(list.Where(n => n.Id != item.Id).ToList());
    }

    private void NotifList_Click(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        var container = ItemsControl.ContainerFromElement(NotifList, (DependencyObject)e.OriginalSource) as ListBoxItem;
        if (container?.DataContext is NotifItem item)
        {
            e.Handled = true;
            _ = OpenNotificationAsync(item);
        }
    }

    private void ShowNotifList(List<NotifItem> all)
    {
        NotifList.ItemsSource = all;
        bool empty = all.Count == 0;
        NotifEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        NotifHeader.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        NotifCount.Text = all.Count == 1 ? "1 notification" : $"{all.Count} notifications";
    }

    private void NotifRemove_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (((Button)sender).Tag is not NotifItem item) return;
        _notifs.Remove(item.Id);
        if (NotifList.ItemsSource is List<NotifItem> list)
            ShowNotifList(list.Where(n => n.Id != item.Id).ToList());
    }

    private void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        _notifs.ClearAll();
        ShowNotifList(new List<NotifItem>());
        ClearBadge();
    }

    private void ClearBadge()
    {
        _unseen = 0;
        NotifBadge.Visibility = Visibility.Collapsed;
    }

    private static DragDropEffects DropEffect(DragEventArgs e) =>
        // The shelf only remembers where a file is, so it never asks for a move: that would delete the file at its place
        !e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.None
        : e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy
        : e.AllowedEffects & DragDropEffects.Link;

    private void OnDragEnterFiles(object sender, DragEventArgs e)
    {
        e.Effects = DropEffect(e);
        e.Handled = true;
        if (e.Effects == DragDropEffects.None) return;
        _collapseTimer.Stop();
        GoTo(Mode.Expanded);
        SelectTab(1);
    }

    private void OnDropFiles(object sender, DragEventArgs e)
    {
        // Left alone, it would answer with everything the source allows, and so with a move as well
        e.Effects = DropEffect(e);
        e.Handled = true;
        if (e.Effects == DragDropEffects.None || _dragging) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files)
                if (!_shelf.Any(s => s.Path == f))
                    _shelf.Add(new ShelfItem(System.IO.Path.GetFileName(f), f));
        }
        _collapseTimer.Start();
    }

    private void ShelfRemove_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is ShelfItem item) _shelf.Remove(item);
        e.Handled = true;
    }

    private void Shelf_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ShelfList.SelectedItem is ShelfItem item)
        {
            try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true }); } catch { }
        }
    }

    private static bool IsInsideButton(DependencyObject? d)
    {
        while (d != null) { if (d is Button) return true; d = VisualTreeHelper.GetParent(d); }
        return false;
    }

    private void Shelf_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragItem = null;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        var container = ItemsControl.ContainerFromElement(ShelfList, (DependencyObject)e.OriginalSource) as ListBoxItem;
        _dragItem = container?.DataContext as ShelfItem;
    }

    private void Shelf_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem == null) return;
        var diff = e.GetPosition(null) - _dragStart;
        if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var item = _dragItem;
        _dragItem = null;
        _dragging = true;
        try
        {
            DragDrop.DoDragDrop(ShelfList, new DataObject(DataFormats.FileDrop, new[] { item.Path }), DragDropEffects.Copy);
        }
        finally
        {
            _dragging = false;
            _collapseTimer.Start();
        }
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoStartItem.IsChecked;
        ChangeSettings(s => s.AutoStart = on);
    }

    private void ChangeSettings(Action<Settings> change)
    {
        var (autoStart, city) = (_settings.AutoStart, _settings.City);
        _settings.Change(change);

        AutoStartItem.IsChecked = _settings.AutoStart;
        AutoHideItem.IsChecked = _settings.AutoHide;
        ShowWeather();
        if (_settings.AutoStart != autoStart) AutoStart.Apply(_settings.AutoStart);
        if (_settings.City != city) _ = RefreshWeatherAsync();
        ApplyVisibility();
    }

    private async Task<string> SetCityAsync(string city)
    {
        if (city.Length > 0)
        {
            try
            {
                if (await _weather.FindCityAsync(city) == null) return $"No city called “{city}” was found.";
            }
            catch (Exception ex)
            {
                Log.Write("City lookup failed: " + ex.Message);
                return "The city could not be looked up. Check your internet connection.";
            }
        }

        ChangeSettings(s => s.City = city);
        await RefreshWeatherAsync();
        return _weather.HasData ? $"Showing the weather for {_weather.City}."
            : city.Length > 0 ? "Saved. The weather will appear once it can be loaded."
            : "Saved, but your Windows location isn't available. Turn it on in Windows Settings, or enter a city.";
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_settings, ChangeSettings, SetCityAsync);
            _settingsWindow.ShowValues(_settings, Fahrenheit);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
