using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;
using Windows.Devices.Radios;

namespace NotchWin;

/// <summary>
/// Puts the notch on the desktop: where it is, when it opens, when it makes room, and what it shows. How it looks and
/// moves is up to <see cref="NotchView"/>.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan HoverDelay = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan RevealDelay = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan BannerTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan BannerTimeAfterHover = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan BannerOpensAfter = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan HeadphonesSettle = TimeSpan.FromMilliseconds(800);
    private static readonly TimeSpan PausedMusicStays = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan WeatherTime = TimeSpan.FromMinutes(15), WeatherRetryTime = TimeSpan.FromSeconds(30);

    private readonly Settings _settings;
    private readonly MediaService _media = new();
    private readonly AudioService _audio = new();
    private readonly BrightnessService _brightness = new();
    private readonly RadioService _radios = new();
    private readonly KeepAwake _keepAwake = new();
    private readonly BatterySaver _saver;
    private readonly SystemStats _stats = new();
    private readonly NotificationService _notifs = new();
    private readonly WeatherService _weather = new();
    private SettingsWindow? _settingsWindow;

    private readonly Rounds _rounds = new() { Interval = HoverPolling.Fast };
    private Rounds.Job? _weatherCheck;
    private readonly DispatcherTimer _beat = new(DispatcherPriority.Render);

    public MainWindow(Settings settings)
    {
        _settings = settings;
        _saver = new BatterySaver(settings.SaverLevel, own => settings.Change(s => s.SaverLevel = own));
        InitializeComponent();
        ShowSettings();
        Notch.SelectTab(Choices.ShownTabs(settings)[0]);
        Notch.CalendarPage.TimerMinutes = settings.TimerMinutes;
        ShowTimer(); // from now on the calendar has this one

        _beat.Tick += (_, _) => OnBeat();

        Notch.Changed += OnNotchChanged;
        DragEnter += OnDragEnter;
        DragOver += (_, e) => { e.Effects = DropEffect(e); e.Handled = true; };
        DragLeave += (_, _) => Notch.FilesPage.Expecting = false;
        Drop += OnDrop;

        Notch.MusicPage.PlayPause += OnPlayPause;
        Notch.MusicPage.Next += _media.Next;
        Notch.MusicPage.Previous += _media.Previous;
        Notch.MusicPage.Shuffle += _media.ToggleShuffle;
        Notch.MusicPage.Repeat += _media.CycleRepeat;
        Notch.MusicPage.Seek += _media.Seek;
        _media.Changed += () => Dispatcher.BeginInvoke(ShowTrack);

        Notch.ControlsPage.WifiSwitched += on => _ = SwitchRadioAsync(RadioKind.WiFi, on);
        Notch.ControlsPage.BluetoothSwitched += on => _ = SwitchRadioAsync(RadioKind.Bluetooth, on);
        Notch.ControlsPage.KeepAwakeSwitched += SwitchKeepAwake;
        Notch.ControlsPage.AwakeLengthClicked += () =>
        {
            _settings.Change(s => s.AwakeMinutes = KeepAwake.LengthAfter(s.AwakeMinutes));
            SwitchKeepAwake(true);
        };
        Notch.ControlsPage.BatterySaverSwitched += on => _ = SwitchSaverAsync(on);
        Notch.ControlsPage.Connections.Chosen += c => _ = ConnectAsync(c);
        Notch.ControlsPage.Connections.More += () => OpenInWindows(Notch.List == ConnectionList.Wifi ? "ms-settings:network-wifi" : BluetoothSettings);
        Notch.ControlsPage.Connections.AllowAccess += () => OpenInWindows("ms-settings:privacy-location");

        Notch.SystemPage.VolumeChanged += v => { _audio.Muted = false; _audio.Volume = v; };
        Notch.SystemPage.MuteToggled += () => { _audio.Muted = !_audio.Muted; Notch.SystemPage.ShowVolume(_audio.Volume, _audio.Muted); };
        _audio.VolumeChanged += (level, muted) => Dispatcher.BeginInvoke(() => Say(_news.Volume(level, muted, DateTime.UtcNow)));
        _audio.OutputChanged += () => Dispatcher.BeginInvoke(() => _ = OnOutputChangedAsync());
        Notch.SystemPage.BrightnessChanged += v => _brightness.Set((int)Math.Round(v * 100));

        Notch.CalendarPage.TimerUsed += OnTimerUsed;

        Notch.WeatherPage.ChooseCity += () => OpenSettings().FocusCity();
        Notch.WeatherPage.TurnOnLocation += () => OpenInWindows("ms-settings:privacy-location");

        Notch.NotificationsPage.Open += item => _ = OpenNotificationAsync(item);
        Notch.NotificationsPage.Remove += RemoveNotification;
        Notch.NotificationsPage.ClearAll += ClearNotifications;
        Notch.NotificationsPage.AllowAccess += () => OpenInWindows("ms-settings:privacy-notifications");
        Notch.Banner.Open += OnBannerClicked;
        Notch.Banner.Remove += OnBannerRemoved;
        Notch.Banner.PushEnded += OnBannerPushed;

        Loaded += async (_, _) => await StartAsync();
    }

    private async Task StartAsync()
    {
        OnTick();
        ShowTrack(); // nothing is playing yet, but there may be a player to open
        _rounds.Every(TimeSpan.FromSeconds(1), OnTick);
        if (_settings.FirstRun) Welcome();
        await OnOutputChangedAsync(); // from here on Windows tells when the volume changes
        _ = _brightness.RefreshAsync();
        _ = ShowRadiosAsync();
        _rounds.Every(TimeSpan.FromSeconds(3), () => { if (Notch.Mode == NotchMode.Open && Notch.Tab == NotchTab.Controls) _ = ShowRadiosAsync(); });
        await _media.InitAsync();
        await _notifs.InitAsync();
        await PollNotificationsAsync();
        _rounds.Every(TimeSpan.FromSeconds(2), async () => await PollNotificationsAsync());
        await RefreshWeatherAsync();
    }

    // ---- The window ----

    private const int HideHotkeyId = 1;
    private IntPtr _hwnd;
    private bool _clickThrough;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        // It never takes the keyboard away from the window people work in, and Alt+Tab doesn't list it
        var style = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        style |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(style));
        SetClickThrough(true);
        PlaceWindow();
        ChooseRenderer();

        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        bool ok = NativeMethods.RegisterHotKey(_hwnd, HideHotkeyId,
            NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, 'N');
        Log.Write(ok ? "Hotkey Win+Alt+N registered" : "Hotkey Win+Alt+N is taken by another app");

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _rounds.Every(TimeSpan.Zero, PollPointer);
        _rounds.Every(TimeSpan.Zero, FollowTimer);
        _rounds.Every(TimeSpan.FromMilliseconds(250), PollForeground);
        _rounds.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        NativeMethods.UnregisterHotKey(_hwnd, HideHotkeyId);
        _rounds.Stop();
        _beat.Stop();
        StopRinging();
        _audio.Dispose();
        _saver.Dispose();
        base.OnClosed(e);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HideHotkeyId)
        {
            ToggleHidden();
            handled = true;
        }
        // The taskbar has moved
        if (msg == NativeMethods.WM_SETTINGCHANGE && wParam.ToInt32() == NativeMethods.SPI_SETWORKAREA) Dispatcher.BeginInvoke(PlaceWindow);
        // Another accent color, or from light to dark
        if (msg == NativeMethods.WM_SETTINGCHANGE && lParam != 0 && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet") Dispatcher.BeginInvoke(ShowTheme);
        // The clock has been set, or the PC has travelled to another time zone
        if (msg == NativeMethods.WM_TIMECHANGE) Dispatcher.BeginInvoke(() => { TimeZoneInfo.ClearCachedData(); OnTick(); });
        return IntPtr.Zero;
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(PlaceWindow);

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(PlaceWindow);
    }

    /// <summary>Centers the window at the top of the main display, below a taskbar that is up there.</summary>
    private void PlaceWindow()
    {
        // In physical pixels: WPF's own units depend on the scale of the display that the window is on at the moment
        var mi = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        var monitor = NativeMethods.MonitorFromPoint(default, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref mi) || !NativeMethods.GetWindowRect(_hwnd, out var me)) return;
        int x = mi.rcMonitor.Left + (mi.rcMonitor.Right - mi.rcMonitor.Left - (me.Right - me.Left)) / 2;
        if (me.Left != x || me.Top != mi.rcWork.Top) NativeMethods.MoveWindow(_hwnd, x, mi.rcWork.Top);
    }

    private void SetClickThrough(bool on)
    {
        if (_hwnd == IntPtr.Zero || on == _clickThrough) return;
        _clickThrough = on;
        var style = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        style = on ? style | NativeMethods.WS_EX_TRANSPARENT : style & ~(long)NativeMethods.WS_EX_TRANSPARENT;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(style));
    }

    private DateTime _largeUntil;

    /// <summary>
    /// Large and moving, the notch is smoother on the graphics card. The pill is less work for the processor alone: the
    /// card can sleep and 60 MB of memory stay free. The card takes over as soon as the mouse arrives, before it opens.
    /// </summary>
    private void ChooseRenderer()
    {
        if (_hwnd == IntPtr.Zero || HwndSource.FromHwnd(_hwnd)?.CompositionTarget is not { } target) return;
        var now = DateTime.UtcNow;
        if (Notch.Mode != NotchMode.Closed || Notch.Touched) _largeUntil = now + TimeSpan.FromSeconds(3);
        var mode = now < _largeUntil ? RenderMode.Default : RenderMode.SoftwareOnly;
        if (target.RenderMode != mode) target.RenderMode = mode;
    }

    // ---- Making room ----

    private enum Front { Normal, Maximized, Fullscreen }

    private Front _front;
    private IntPtr _frontWindow;
    private bool _hidden, _forceShow, _aside;
    private bool _shown = true;

    private bool AutoHidden => _settings.AutoHide && _front != Front.Normal && !_forceShow;
    private bool ShouldShow => !_hidden && !_aside && (!AutoHidden || Notch.Mode != NotchMode.Closed || Notch.Saying != null);

    /// <summary>A film or a game: nothing may come up over it by itself. Only the timer does, because people have set it to be told.</summary>
    private bool Undisturbed => _front == Front.Fullscreen && _settings.AutoHide && !_forceShow;

    private void ToggleHidden()
    {
        if (_shown)
        {
            _hidden = true;
            _forceShow = false;
            Notch.GoTo(NotchMode.Closed);
            Notch.Say(null);
        }
        else ShowAnyway();
        ApplyVisibility();
    }

    private void ShowAnyway()
    {
        _hidden = false;
        if (AutoHidden) _forceShow = true;
    }

    /// <summary>For people who start NotchWin again because they can't find it.</summary>
    internal void Reveal()
    {
        ShowAnyway();
        _keepOpenUntil = DateTime.UtcNow + TimeSpan.FromSeconds(2.5);
        Notch.GoTo(NotchMode.Open);
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        bool show = ShouldShow;
        if (show == _shown) return;
        _shown = show;
        var root = (UIElement)Content;
        if (show)
        {
            Show();
            root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
        }
        else
        {
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
            fade.Completed += (_, _) => { if (!_shown) Hide(); };
            root.BeginAnimation(OpacityProperty, fade);
        }
        UpdateBeat();
    }

    private void PollForeground()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero || window == _hwnd) return;
        NativeMethods.GetWindowThreadProcessId(window, out uint pid);
        if (pid == Environment.ProcessId) return;

        var name = new System.Text.StringBuilder(128);
        NativeMethods.GetClassName(window, name, name.Capacity);
        // The Start menu and the taskbar come to the front as well, but people are still in the app behind them
        if (name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow"
            or "XamlExplorerHostIslandWindow" or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow")
            return;

        if (window != _frontWindow) (_frontWindow, _forceShow) = (window, false);

        var state = Front.Normal;
        bool desktop = name.ToString() is "Progman" or "WorkerW";
        if (!desktop && NativeMethods.MonitorFromWindow(window, NativeMethods.MONITOR_DEFAULTTONEAREST) ==
            NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST))
        {
            if (IsFullscreen(window)) state = Front.Fullscreen;
            else if (NativeMethods.IsZoomed(window)) state = Front.Maximized;
        }
        _front = state;
        ApplyVisibility();
    }

    private static bool IsFullscreen(IntPtr hwnd)
    {
        var mi = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST), ref mi)) return false;
        if (!NativeMethods.GetWindowRect(hwnd, out var r)) return false;
        bool covers = r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                      r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;
        return covers && !hasCaption;
    }

    // ---- The mouse ----

    private readonly HoverGate _gate = new();
    private DateTime? _outsideSince, _insideSince, _bannerUntil;
    private DateTime _keepOpenUntil, _pointerMoved;
    private Point _pointer;
    private Point? _leftAt; // where the mouse was when something came down onto it, as long as it stays there

    private void PollPointer()
    {
        EndMessage();
        if (_hidden || !NativeMethods.GetCursorPos(out var cursor) || PresentationSource.FromVisual(Notch) == null)
        {
            Notch.Touched = false;
            _gate.Reset();
            _rounds.Interval = HoverPolling.Idle;
            return;
        }

        // The menu belongs to a window that is never active, so it wouldn't notice clicks elsewhere
        if (Menu.IsOpen && NativeMethods.IsAnyMouseButtonDown())
        {
            NativeMethods.GetWindowThreadProcessId(NativeMethods.WindowFromPoint(cursor), out uint owner);
            if (owner != Environment.ProcessId) Menu.IsOpen = false;
        }

        FollowPointer(Notch.PointFromScreen(new Point(cursor.X, cursor.Y)), NativeMethods.IsMouseDown(), DateTime.UtcNow);
    }

    /// <param name="p">Where the mouse is, measured from the corner of the notch's window.</param>
    internal void FollowPointer(Point p, bool pressed, DateTime now)
    {
        if (p != _pointer) (_pointer, _pointerMoved) = (p, now);
        if (_leftAt is { } place && (p - place).Length > 4) _leftAt = null;

        // Windows puts its snap layouts at the top of the display while a window is dragged there
        bool nearby = p.Y < 160 && Math.Abs(p.X - Notch.Width / 2) < 420;
        bool moving = pressed && nearby && NativeMethods.IsMovingAWindow();
        if (moving != _aside)
        {
            _aside = moving;
            ApplyVisibility();
        }

        var pill = Notch.Pill;
        if (Notch.Mode == NotchMode.Closed)
        {
            _rounds.Interval = HoverPolling.IntervalFor(p, pill, still: now - _pointerMoved);
            SetClickThrough(true);
            FollowPointerOverPill(p, pill, pressed, now);
            return;
        }

        _rounds.Interval = HoverPolling.Fast;
        _gate.Reset();
        var notch = Notch.Outline;
        notch.Inflate(2, 2);
        // Dragging a slider past the edge, or using the menu, is still using the notch
        bool busy = Menu.IsOpen || Notch.FilesPage.DraggingOut || Mouse.Captured is DependencyObject d && Notch.IsAncestorOf(d);
        bool inside = notch.Contains(p) || busy;
        // The shadow around the notch must not swallow clicks
        SetClickThrough(!inside);

        if (Notch.Mode == NotchMode.Open)
        {
            _outsideSince = inside ? null : _outsideSince ?? now;
            if (now - _outsideSince >= CloseDelay && now >= _keepOpenUntil) CloseNotch();
            return;
        }

        if (_aside)
        {
            // It has its time once the window is where it should be
            _insideSince = null;
            _bannerUntil = now + BannerTime;
        }
        else if (inside && _leftAt == null)
        {
            // Resting on a banner opens the tab that has more about it
            StopRinging();
            _bannerUntil = null;
            if (Notch.Banner.Pressed || Notch.Banner.OverRemove) _insideSince = null;
            else _insideSince ??= now;
            if (now - _insideSince < BannerOpensAfter || _insideSince == null) return;
            if (_bannerTab is not { } tab) OpenNotch();
            else if (Notch.Has(tab)) // otherwise it only waits
            {
                Notch.SelectTab(tab);
                OpenNotch();
            }
        }
        else
        {
            if (_insideSince != null) _bannerUntil = now + BannerTimeAfterHover;
            _insideSince = null;
            _bannerUntil ??= now + BannerTimeAfterHover;
            if (now >= _bannerUntil) CloseNotch();
        }
    }

    /// <summary>
    /// What comes by itself can come down onto a mouse that somebody has left up there, on the tabs of a browser for example.
    /// That isn't pointing at it. It is once they move the mouse, or if it was on the notch before.
    /// </summary>
    private void LeavePointer()
    {
        if (_leftAt == null && !(_shown && Notch.Pill.Contains(_pointer))) _leftAt = _pointer;
    }

    private void FollowPointerOverPill(Point p, Rect pill, bool pressed, DateTime now)
    {
        // Hidden, only the very edge of the display brings it back, and nothing does over a fullscreen window
        if (!_shown) pill.Height = _front == Front.Fullscreen ? 0 : 3;
        bool over = _leftAt == null && pill.Height > 0 && pill.Contains(p);
        Notch.Touched = over && !_aside && _shown;
        if (over) ChooseRenderer();
        if (!_gate.Update(over, pressed, movingWindow: _aside, _shown ? HoverDelay : RevealDelay, now)) return;
        // Nobody holds a button down here unless there is something to drop
        if (pressed && !Notch.Has(NotchTab.Files)) return;
        if (pressed) Notch.SelectTab(NotchTab.Files);
        OpenNotch();
    }

    private void OpenNotch() => Notch.GoTo(NotchMode.Open);
    private void CloseNotch() => Notch.GoTo(NotchMode.Closed);

    private void OnNotchChanged()
    {
        _outsideSince = _insideSince = null;
        StopRinging(); // somebody is there
        ChooseRenderer();
        if (Notch.Mode == NotchMode.Open)
        {
            if (Notch.Tab == NotchTab.Notifications) ShowUnread(0);
            if (Notch.Tab == NotchTab.Controls) _ = ShowRadiosAsync();
            if (_list != Notch.List) StartList(_list = Notch.List);
            if (Notch.Tab == NotchTab.Files) _ = Notch.FilesPage.RemoveMissingAsync();
            ShowTab();
        }
        if (Notch.Mode == NotchMode.Closed && _awakeIsNews)
        {
            _awakeIsNews = false;
            Say(Message.KeepAwake(_keepAwake.Until is { } end ? "until " + Formatting.Clock(end, CultureInfo.CurrentCulture) : "on"));
        }
        SeeTimer();
        ApplyVisibility();
        UpdateBeat();
    }

    private DragDropEffects DropEffect(DragEventArgs e) =>
        // The shelf only remembers where a file is, so it never asks for a move: that would delete the file at its place
        !e.Data.GetDataPresent(DataFormats.FileDrop) || !Notch.Has(NotchTab.Files) ? DragDropEffects.None
        : e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy
        : e.AllowedEffects & DragDropEffects.Link;

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        e.Effects = DropEffect(e);
        e.Handled = true;
        if (e.Effects == DragDropEffects.None || Notch.FilesPage.DraggingOut) return;
        Notch.SelectTab(NotchTab.Files);
        Notch.FilesPage.Expecting = true;
        OpenNotch();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        // Left alone, it would answer with everything the source allows, and so with a move as well
        e.Effects = DropEffect(e);
        e.Handled = true;
        Notch.FilesPage.Expecting = false;
        if (e.Effects == DragDropEffects.None || Notch.FilesPage.DraggingOut) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Notch.FilesPage.Add(files);
    }

    // ---- What it shows ----

    private DateTime? _pausedSince;
    private bool _locked;

    private void OnTick()
    {
        _stats.Update();
        _saver.Follow(_stats);
        Notch.ShowTime(DateTime.Now);
        Notch.ShowProcessor(_stats.CpuPercent);
        ShowPower();
        if (_keepAwake.GoesOff())
        {
            _awakeIsNews = false;
            ShowControls();
            Say(Message.KeepAwake("off"));
        }
        if (_pausedSince is { } since && DateTime.UtcNow - since > PausedMusicStays) ShowTrack(); // it leaves the pill
        if (Notch.Mode == NotchMode.Open) ShowTab();
        ChooseRenderer();
    }

    /// <summary>Brings the open tab up to date.</summary>
    private void ShowTab()
    {
        switch (Notch.Tab)
        {
            case NotchTab.Music:
                var (position, length) = _media.Timeline();
                Notch.MusicPage.ShowTime(position, length);
                break;
            case NotchTab.Controls:
                ShowControls();
                _ = ShowListAsync();
                break;
            case NotchTab.System:
                Notch.SystemPage.Show(_stats, _saver.On == true);
                Notch.SystemPage.ShowVolume(_audio.Volume, _audio.Muted);
                Notch.SystemPage.ShowBrightness(_brightness.Level);
                _ = ShowBrightnessAsync(); // it takes a few milliseconds, and the keyboard can change it too
                break;
            case NotchTab.Calendar:
                Notch.CalendarPage.Show(DateTime.Now);
                break;
        }
    }

    private bool HasBattery => _stats.BatteryPercent >= 0;

    private void ShowBattery() => Notch.ShowBattery(_stats.BatteryPercent, _stats.PluggedIn, _saver.On == true);

    private void ShowPower()
    {
        ShowBattery();
        Say(_news.Power(_stats, DateTime.UtcNow));
    }

    private void ShowControls()
    {
        Notch.ShowControls(
            SwitchState.Of(_radios.Wifi, _radios.Networks.Take(1).ToList()),
            SwitchState.Of(_radios.Bluetooth, _radios.Devices),
            SwitchState.KeepAwake(_keepAwake.On, _keepAwake.Until, _settings.AwakeMinutes),
            SwitchState.Of(_saver.On, missing: HasBattery ? "Only on battery" : "No battery"));
        // Somebody has switched it off in Windows, so there is nothing to connect to
        if (Notch.List is { } list && (list == ConnectionList.Wifi ? _radios.Wifi : _radios.Bluetooth) != true) Notch.ShowList(null);
    }

    private void SwitchKeepAwake(bool on)
    {
        if (on) _keepAwake.SwitchOn(_settings.AwakeMinutes);
        else _keepAwake.SwitchOff();
        _awakeIsNews = _keepAwake.On;
        ShowControls();
    }

    /// <summary>They can be switched in Windows as well, and what they are connected to comes and goes.</summary>
    private async Task ShowRadiosAsync()
    {
        await _radios.RefreshAsync();
        ShowControls();
    }

    private async Task SwitchRadioAsync(RadioKind kind, bool on)
    {
        var switching = _radios.SwitchAsync(kind, on);
        ShowControls(); // at once, although Windows takes a moment
        if (!await switching) OpenInWindows("ms-settings:privacy-radios");
        ShowControls();
    }

    private const string BluetoothSettings = "ms-settings:bluetooth";

    private readonly Attempt _attempt = new();
    private IReadOnlyList<WifiNetwork>? _networks;
    private IReadOnlyList<PairedDevice> _paired = Array.Empty<PairedDevice>();
    private ConnectionList? _list;
    private DateTime _looksUntil;
    private bool _listing;

    /// <summary>People have opened a list, or left it.</summary>
    private void StartList(ConnectionList? list)
    {
        _attempt.ForgetFailure();
        if (list != ConnectionList.Wifi) return;
        _looksUntil = DateTime.UtcNow + WifiNetworks.LookTakes;
        _ = WifiNetworks.LookAsync();
    }

    /// <summary>Brings the networks or the devices up to date, if people have opened that list.</summary>
    private async Task ShowListAsync()
    {
        if (_listing || Notch.List is not { } list) return;
        _listing = true;
        if (list == ConnectionList.Wifi) _networks = await WifiNetworks.ReadAsync();
        else _paired = await BluetoothDevices.ReadAsync();
        _listing = false;
        if (Notch.List == list) ShowConnections(list);
        else await ShowListAsync(); // people were quicker and have opened the other one
    }

    private void ShowConnections(ConnectionList list) => Notch.ControlsPage.Connections.Show(
        (list == ConnectionList.Wifi ? _networks?.Select(Connection.Of) : _paired.Select(Connection.Of))?.Select(_attempt.Show).ToList(),
        looking: DateTime.UtcNow < _looksUntil);

    private async Task ConnectAsync(Connection c)
    {
        if (Notch.List is not { } list) return;
        var network = list == ConnectionList.Wifi ? _networks?.FirstOrDefault(n => n.Name == c.Id) : null;
        var device = list == ConnectionList.Bluetooth ? _paired.FirstOrDefault(d => d.Id == c.Id) : null;
        bool asked = false;
        if (device != null || network is { Profile.Length: > 0 })
        {
            _attempt.Start(c.Id);
            ShowConnections(list); // at once, although it takes Windows a moment
            asked = network != null ? await WifiNetworks.ConnectAsync(network) : await BluetoothDevices.ConnectAsync(device!);
        }
        if (asked) return;
        _attempt.Forget();
        if (Notch.List == list) ShowConnections(list);
        OpenInWindows(network != null ? "ms-availablenetworks:" : BluetoothSettings);
    }

    private async Task SwitchSaverAsync(bool on)
    {
        var switching = _saver.SwitchAsync(on);
        ShowControls();
        ShowBattery();
        if (!await switching) OpenInWindows("ms-settings:batterysaver");
    }

    private async Task ShowBrightnessAsync()
    {
        await _brightness.RefreshAsync();
        Notch.SystemPage.ShowBrightness(_brightness.Level);
    }

    private void ShowTrack()
    {
        var track = _media.Current;
        if (track.Playing || !track.HasTrack) _pausedSince = null;
        else _pausedSince ??= DateTime.UtcNow;
        if (track is { Playing: true, HasTrack: true } && track.App != _heard) _ = RememberPlayerAsync(_heard = track.App);
        bool recent = _pausedSince is not { } since || DateTime.UtcNow - since <= PausedMusicStays;
        Notch.ShowTrack(track, inPill: _settings.MusicInPill && recent, playOpens: track.PlayOpens(_settings.LastPlayer));
        if (Notch.Mode == NotchMode.Open && Notch.Tab == NotchTab.Music) ShowTab();
        UpdateBeat();
    }

    private string _heard = "";

    private async Task RememberPlayerAsync(string app)
    {
        var player = await Apps.FindAsync(app);
        if (app != _heard) return; // meanwhile it is another one
        if (player == null) _heard = ""; // it can't be opened, so the one before stays. Its next song is another chance
        else if (player != _settings.LastPlayer)
        {
            _settings.Change(s => s.LastPlayer = player);
            ShowTrack();
        }
    }

    private void OnPlayPause()
    {
        if (_media.Current.PlayOpens(_settings.LastPlayer)) _ = OpenPlayerAsync();
        else _media.PlayPause();
    }

    private bool _opening;

    private async Task OpenPlayerAsync()
    {
        if (_opening) return; // a double click
        _opening = true;
        bool opened = await Apps.OpenAsync(_settings.LastPlayer);
        _opening = false;
        if (opened) CloseNotch(); // it comes up behind the notch
        else
        {
            _settings.Change(s => s.LastPlayer = _heard = "");
            ShowTrack();
        }
    }

    private long _lastBeat;

    /// <summary>The equalizer runs only where it can be seen.</summary>
    private void UpdateBeat()
    {
        bool visible = _shown && !_locked && SystemParameters.ClientAreaAnimation && (Notch.Mode == NotchMode.Closed ? Notch.PillShowsMusic
            : Notch.Mode == NotchMode.Open && Notch.Tab == NotchTab.Music);
        bool run = visible && (_media.Current.Playing || !Notch.Equalizer.AtRest);
        var interval = TimeSpan.FromMilliseconds(Notch.Mode == NotchMode.Closed ? 50 : 33);
        if (_beat.Interval != interval) _beat.Interval = interval;
        if (run == _beat.IsEnabled) return;
        _lastBeat = Stopwatch.GetTimestamp();
        _beat.IsEnabled = run;
    }

    private void OnBeat()
    {
        var elapsed = Stopwatch.GetElapsedTime(_lastBeat);
        _lastBeat = Stopwatch.GetTimestamp();
        bool playing = _media.Current.Playing;
        Notch.Equalizer.Step(Math.Min(0.1, elapsed.TotalSeconds), playing ? _audio.Peak : 0, playing);
        if (!playing && Notch.Equalizer.AtRest) UpdateBeat();
    }

    private bool Fahrenheit => _settings.Fahrenheit ?? _weather.CountryUsesFahrenheit;

    private async Task RefreshWeatherAsync()
    {
        _weatherCheck ??= _rounds.Every(WeatherTime, async () => await RefreshWeatherAsync());
        _weatherCheck.Time = WeatherTime; // on a slow connection the next one must not cut this one short
        bool ok = await _weather.RefreshAsync(_settings.City) && _weather.HasData;
        _weatherCheck.Time = ok ? WeatherTime : WeatherRetryTime;
        ShowWeather();
    }

    private void ShowWeather()
    {
        Notch.ShowWeather(_weather, Fahrenheit);
        _settingsWindow?.ShowValues(_settings, Fahrenheit, HasBattery);
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        // The charger, for example. A second would be long to wait for it
        if (e.Mode == PowerModes.StatusChange) Dispatcher.BeginInvoke(() => { _stats.UpdatePower(); ShowPower(); });
        if (e.Mode != PowerModes.Resume) return;
        Dispatcher.BeginInvoke(() =>
        {
            _weather.LocationMayHaveChanged();
            _ = RefreshWeatherAsync();
        });
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is not (SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)) return;
        Dispatcher.BeginInvoke(() =>
        {
            _locked = e.Reason == SessionSwitchReason.SessionLock;
            UpdateBeat();
            if (_timer.Over && !_timerSeen && Notch.Mode != NotchMode.Open) TellTimer();
        });
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.Locale) return;
        Dispatcher.BeginInvoke(() =>
        {
            CultureInfo.CurrentCulture.ClearCachedData(); // e.g. from 24 to 12 hours
            OnTick();
            ShowWeather();
        });
    }

    // ---- The timer ----

    private static readonly TimeSpan RingTime = TimeSpan.FromSeconds(15);

    private readonly Countdown _timer = new();
    private int _timerSeconds;
    private DateTime? _ringsUntil;
    private bool _wasOpen, _timerSeen;

    private void OnTimerUsed()
    {
        StopRinging();
        _keepAwake.ForTimer = _timer.Running;
        if (_timer.On && _settings.TimerMinutes != Notch.CalendarPage.TimerMinutes) _settings.Change(s => s.TimerMinutes = Notch.CalendarPage.TimerMinutes);
        ShowTimer();
    }

    private void ShowTimer()
    {
        _timerSeconds = _timer.Seconds;
        Notch.ShowTimer(_timer);
        if (!_timer.On) ShowTabs();
    }

    /// <summary>In every round, or a second would be missing now and then.</summary>
    private void FollowTimer()
    {
        if (DateTime.UtcNow >= _ringsUntil) StopRinging();
        if (!_timer.On || _timer.Seconds == _timerSeconds) return;
        ShowTimer();
        if (_timer.Over) EndTimer();
    }

    private void EndTimer()
    {
        _keepAwake.ForTimer = false;
        _timerSeen = false;
        if (Notch.Mode != NotchMode.Open) TellTimer();
        else SeeTimer();
        if (DateTime.Now - _timer.End > TimeSpan.FromMinutes(1)) return; // the PC was asleep, and it is of no use any more
        Alarm.Start();
        _ringsUntil = DateTime.UtcNow + RingTime;
    }

    private void StopRinging()
    {
        if (_ringsUntil == null) return;
        _ringsUntil = null;
        Alarm.Stop();
    }

    private void TellTimer()
    {
        if (_locked) return; // it comes when they are back
        _timerSeen = true;
        if (_hidden) return; // people who bring the notch back see it there
        ShowBanner(new NotifItem(0, "Timer", "Time is up", $"The timer ran for {Formatting.Minutes((int)_timer.Length.TotalMinutes)}.", _timer.End, Tile.Of("\uE916", Palette.Black[Tone.Orange].Color)),
            NotchTab.Calendar, RingTime);
    }

    /// <summary>When it is over it stays in the notch, until people have opened that and closed it again.</summary>
    private void SeeTimer()
    {
        bool open = Notch.Mode == NotchMode.Open, closed = _wasOpen && Notch.Mode == NotchMode.Closed;
        _wasOpen = open;
        if (!_timer.Over) return;
        if (open && Notch.Tab == NotchTab.Calendar) _timerSeen = true;
        if (!closed) return;
        if (!_timerSeen) TellTimer(); // they were busy with something else in there
        else
        {
            _timer.Stop();
            ShowTimer();
        }
    }

    // ---- Short messages ----

    private readonly News _news = new();
    private DateTime _messageUntil;
    private bool _awakeIsNews;

    /// <param name="message">Null when there is nothing to say.</param>
    internal void Say(Message? message)
    {
        if (message == null || !_settings.Messages || _hidden || _locked || Undisturbed || Notch.Mode != NotchMode.Closed) return;
        LeavePointer();
        Notch.Say(message);
        _messageUntil = DateTime.UtcNow + MessageTime;
        ApplyVisibility();
        UpdateBeat();
    }

    private void EndMessage()
    {
        if (Notch.Saying == null || DateTime.UtcNow < _messageUntil) return;
        Notch.Say(null);
        ApplyVisibility();
        UpdateBeat();
    }

    private async Task OnOutputChangedAsync()
    {
        var output = _audio.CurrentOutput;
        bool headphones = _news.Output(output, DateTime.UtcNow);
        _news.Volume(_audio.Volume, _audio.Muted, DateTime.UtcNow);
        if (!headphones) return;

        string name = (await Headphones.FindAsync(output!.Container))?.Name ?? "";
        var message = Message.Headphones(name, percent: null);
        Say(message);
        if (name.Length == 0) return; // they have a cable, and no battery to ask for
        await Task.Delay(HeadphonesSettle);
        // By now they have told Windows how full they are. Before, it still has the number from last time
        if (await Headphones.FindAsync(output.Container) is { Percent: { } percent } && Notch.Saying == message) Say(Message.Headphones(name, percent));
    }

    // ---- Notifications ----

    private List<NotifItem> _shownNotifs = new();
    private NotifItem? _bannerItem;
    private NotchTab? _bannerTab;
    private int _unread;

    private async Task PollNotificationsAsync()
    {
        if (await _notifs.PollAsync() is not { } found)
        {
            if (!_notifs.Allowed) ShowNotifications(new List<NotifItem>());
            return;
        }
        ShowNotifications(found.all);
        if (found.fresh.Count == 0) return;

        if (Notch.Has(NotchTab.Notifications) && !(Notch.Mode == NotchMode.Open && Notch.Tab == NotchTab.Notifications)) ShowUnread(_unread + found.fresh.Count);
        if (!_settings.Banners || _hidden || Undisturbed || Notch.Mode == NotchMode.Open || Notch.Banner.Pressed || _ringsUntil != null) return;
        ShowBanner(found.fresh.MaxBy(n => n.Time)!, NotchTab.Notifications, BannerTime);
    }

    /// <param name="tab">The one that has more about it. Only notifications come from outside and can be deleted.</param>
    internal void ShowBanner(NotifItem item, NotchTab? tab, TimeSpan time)
    {
        LeavePointer();
        bool fromOutside = tab == NotchTab.Notifications;
        (_bannerItem, _bannerTab) = (fromOutside ? item : null, tab);
        Notch.ShowBanner(item, canRemove: fromOutside);
        _bannerUntil = DateTime.UtcNow + time;
        _insideSince = null;
        ApplyVisibility();
    }

    private void Welcome()
    {
        var icon = new BitmapImage(new Uri("pack://application:,,,/NotchWin;component/Assets/NotchWin.ico"));
        ShowBanner(new NotifItem(0, "NotchWin", "This is your notch", "Rest the mouse here to open it. A right-click has the settings.", DateTime.Now, icon),
            tab: null, TimeSpan.FromSeconds(12));
    }

    private void ShowNotifications(List<NotifItem> all)
    {
        _shownNotifs = all;
        Notch.NotificationsPage.Show(all, _notifs.Allowed, DateTime.Now);
        if (all.Count < _unread) ShowUnread(all.Count); // they were read or deleted somewhere else
    }

    private void ShowUnread(int count) => Notch.ShowUnread(_unread = count);

    private void RemoveNotification(NotifItem item)
    {
        _notifs.Remove(item.Id);
        ShowNotifications(_shownNotifs.Where(n => n.Id != item.Id).ToList());
    }

    private void ClearNotifications()
    {
        _notifs.ClearAll();
        ShowNotifications(new List<NotifItem>());
    }

    private async Task OpenNotificationAsync(NotifItem item)
    {
        CloseNotch();
        if (await NotificationActivator.ActivateAsync(item)) RemoveNotification(item);
    }

    private void OnBannerClicked()
    {
        if (_bannerItem is { } item)
        {
            _ = OpenNotificationAsync(item);
            return;
        }
        if (_bannerTab is { } tab) Notch.SelectTab(tab);
        OpenNotch();
    }

    private void OnBannerRemoved()
    {
        if (_bannerItem is { } item)
        {
            if (_unread > 0) ShowUnread(_unread - 1);
            RemoveNotification(item);
        }
        CloseNotch();
    }

    private void OnBannerPushed(bool away)
    {
        if (away) { CloseNotch(); return; }
        Notch.GoTo(NotchMode.Banner); // back to its full height
        _bannerUntil = DateTime.UtcNow + BannerTimeAfterHover;
    }

    // ---- Settings ----

    internal void ShowSettings()
    {
        AutoStartItem.IsChecked = _settings.AutoStart;
        AutoHideItem.IsChecked = _settings.AutoHide;
        _settingsWindow?.ShowValues(_settings, Fahrenheit, HasBattery);
        ShowTheme();
        ShowTabs();
        Notch.ShowInPill(Choices.PillMarks(_settings));
        Notch.ShowProcessor(_stats.CpuPercent);
        if (!Notch.Has(NotchTab.Notifications)) ShowUnread(0); // nothing would ever take the dot away
    }

    /// <summary>A timer keeps the calendar there until it is done, even if people have just hidden that tab: its buttons are in there.</summary>
    private void ShowTabs()
    {
        var hidden = Enum.GetValues<NotchTab>().Except(Choices.ShownTabs(_settings)).Where(t => t != NotchTab.Calendar || !_timer.On);
        Notch.ShowTabs(Choices.TabOrder(_settings).Except(hidden).ToList());
    }

    private WindowsColors _windowsColors = WindowsColors.Default;

    private void ShowTheme()
    {
        var theme = Choices.ThemeOf(_settings);
        // Nobody else needs to know them
        if (theme is Theme.Auto or Theme.Accent || _settingsWindow != null) _windowsColors = WindowsColors.Read();
        _settingsWindow?.ShowAccent(_windowsColors.Accent);
        Notch.ShowTheme(theme, _windowsColors);
    }

    private void ChangeSettings(Action<Settings> change)
    {
        var (autoStart, city) = (_settings.AutoStart, _settings.City);
        _settings.Change(change);

        ShowSettings();
        if (_settings.AutoStart != autoStart) AutoStart.Apply(_settings.AutoStart);
        if (_settings.City != city) _ = RefreshWeatherAsync();
        ShowTrack();
        ShowWeather();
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

    private SettingsWindow OpenSettings()
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_settings, ChangeSettings, SetCityAsync);
            ShowSettings();
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
        return _settingsWindow;
    }

    private static void OpenInWindows(string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error("Windows Settings could not be opened", ex); }
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoStartItem.IsChecked;
        ChangeSettings(s => s.AutoStart = on);
    }

    private void AutoHide_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoHideItem.IsChecked;
        ChangeSettings(s => s.AutoHide = on);
    }

    private void Hide_Click(object sender, RoutedEventArgs e) => ToggleHidden();
    private void OpenSettings_Click(object sender, RoutedEventArgs e) => OpenSettings();
    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
