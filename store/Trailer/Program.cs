using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Trailer;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Numbers and dates look the same wherever this runs
        Thread.CurrentThread.CurrentCulture = new CultureInfo("en-GB");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/NotchWin;component/Theme.xaml") });

        switch (args)
        {
            case ["film", var folder]:
                Film.Shoot(Directory.CreateDirectory(folder).FullName);
                return 0;
            case ["frames", var sound, var first, var every]: // started by "film"
                Film.SendFrames(sound, int.Parse(first), int.Parse(every));
                return 0;
            case ["pictures", var store, var readme]:
                Pictures.Save(Directory.CreateDirectory(store).FullName, Directory.CreateDirectory(readme).FullName);
                return 0;
            case ["loop", var folder]:
                Film.Loop(Directory.CreateDirectory(folder).FullName);
                return 0;
            case ["sound", var file]:
                Film.Record(file);
                return 0;
            case ["look", var folder, .. var times]:
                Film.Look(Directory.CreateDirectory(folder).FullName, Seconds(times));
                return 0;
            case ["peek", var file, var folder, .. var times]:
                Movie.Peek(file, Directory.CreateDirectory(folder).FullName, Seconds(times));
                return 0;
            case ["check", var folder, .. var theme]:
                if (theme is [var name]) Demo.Theme = Enum.Parse<Theme>(name, ignoreCase: true);
                Stills.Check(Directory.CreateDirectory(folder).FullName);
                return 0;
            default:
                Console.WriteLine("""
                    film <folder>                      the trailer for the Store and a smaller one to share
                    pictures <store> <readme>          the screenshots and the other pictures, in two folders
                    loop <folder>                      the pictures for make_loop.py
                    sound <wav>                        only what can be heard in it
                    look <folder> <seconds ...>        only single pictures of it
                    peek <mp4> <folder> <seconds ...>  single pictures out of a finished file
                    check <folder> [theme]             every state of the notch
                    """);
                return 1;
        }
    }

    private static List<double> Seconds(string[] times) => times.Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToList();
}

internal static class Stills
{
    /// <summary>Every state of the notch, to look at after a change.</summary>
    public static void Check(string folder)
    {
        void Shot(string name, NotchView notch, bool light = false)
        {
            notch.Motion.Finish();
            Save(Render(notch, light ? Brushes.White : Desk, 2), Path.Combine(folder, name + ".png"));
        }

        NotchView Playing(NotchTab tab = NotchTab.Music, NotchMode mode = NotchMode.Open)
        {
            var n = Demo.Notch();
            n.ShowTrack(Demo.Tracks[0], inPill: true);
            n.SelectTab(tab);
            n.GoTo(mode);
            n.Dance();
            return n;
        }

        Shot("pill", Demo.Notch());
        Shot("pill-light", Demo.Notch(), light: true);
        var unread = Demo.Notch();
        unread.ShowUnread(2);
        Shot("pill-unread", unread);
        Shot("pill-music", Playing(mode: NotchMode.Closed));
        var pc = Demo.Notch();
        pc.ShowBattery(-1, false);
        Shot("pill-desktop-pc", pc);
        var low = Playing(mode: NotchMode.Closed);
        low.ShowBattery(14, false);
        Shot("pill-low", low);
        var charging = Demo.Notch();
        charging.ShowBattery(64, true);
        Shot("pill-charging", charging);
        charging.ShowBattery(100, true);
        Shot("pill-charged", charging);
        var saving = Demo.Notch();
        saving.ShowBattery(64, false, saver: true);
        Shot("pill-saver", saving);

        foreach (var (name, marks) in new (string, PillMark[])[]
        {
            ("everything", Enum.GetValues<PillMark>()), ("nothing", Array.Empty<PillMark>()), ("clock", new[] { PillMark.Clock }), ("no-clock", new[] { PillMark.Battery, PillMark.Weather }),
            ("date", new[] { PillMark.Date, PillMark.Clock, PillMark.Weather }), ("processor", new[] { PillMark.Battery, PillMark.Clock, PillMark.Processor }),
        })
        {
            var pill = Demo.Notch();
            pill.ShowInPill(marks);
            pill.ShowProcessor(21);
            pill.ShowUnread(name is "everything" or "no-clock" ? 2 : 0);
            Shot("pill-with-" + name, pill);
        }

        foreach (var (name, state) in new[] { ("-always", SwitchState.KeepAwake(true, null, 0)), ("-30", SwitchState.KeepAwake(true, Demo.Now.AddMinutes(30), 30)) })
        {
            var awake = Playing(NotchTab.Controls);
            awake.ShowControls(Demo.Wifi, Demo.Bluetooth, state, SwitchState.Of(false));
            Shot("controls-awake" + name, awake);
        }
        foreach (var (what, notch) in new[] { ("", Demo.Notch()), ("-music", Playing(mode: NotchMode.Closed)), ("-timer", Demo.Notch()) })
        {
            if (what == "-timer") notch.ShowTimer(Demo.Timer(1453, 40));
            notch.ShowControls(Demo.Wifi, Demo.Bluetooth, SwitchState.Of(true), SwitchState.Of(false));
            Shot("awake-pill" + what, notch);
        }

        NotchView List(ConnectionList which, IReadOnlyList<Connection>? all)
        {
            var n = Playing(NotchTab.Controls);
            n.ShowList(which);
            n.ControlsPage.Connections.Show(all);
            return n;
        }
        IReadOnlyList<Connection> With(IReadOnlyList<Connection> all, string id, Func<Connection, Connection> change) => all.Select(c => c.Id == id ? change(c) : c).ToList();
        Shot("list-wifi", List(ConnectionList.Wifi, Demo.Networks));
        Shot("list-wifi-connecting", List(ConnectionList.Wifi, With(Demo.Networks, "Home", c => c with { State = "Connecting…", Action = "" })));
        Shot("list-wifi-failed", List(ConnectionList.Wifi, With(Demo.Networks, "Studio", c => c with { State = "Couldn't connect" })));
        Shot("list-wifi-long", List(ConnectionList.Wifi, new[] { Connection.Of(new WifiNetwork("A network with a really very long name", 4, true, false, "")), Connection.Of(new WifiNetwork("A network with a really very long name 2", 2, true, true, "x")) }));
        Shot("list-wifi-hidden", List(ConnectionList.Wifi, null));
        Shot("list-wifi-none", List(ConnectionList.Wifi, Array.Empty<Connection>()));
        var looking = List(ConnectionList.Wifi, null);
        looking.ControlsPage.Connections.Show(Array.Empty<Connection>(), looking: true);
        Shot("list-wifi-looking", looking);
        Shot("list-bluetooth", List(ConnectionList.Bluetooth, Demo.Devices));
        Shot("list-bluetooth-low", List(ConnectionList.Bluetooth, With(Demo.Devices, "1", c => c with { Percent = 15 }).Take(1).ToList()));
        Shot("list-bluetooth-none", List(ConnectionList.Bluetooth, Array.Empty<Connection>()));

        var setting = Playing(NotchTab.Calendar);
        ((Button)setting.CalendarPage.FindName("TimerButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Shot("timer-setting", setting);
        setting.CalendarPage.TimerMinutes = 75;
        Shot("timer-setting-long", setting);
        foreach (var (name, left, minutes, paused) in new[] { ("", 1453, 40, false), ("-paused", 1453, 40, true), ("-over", 0, 25, false), ("-long", 5053, 300, false) })
        {
            var timer = Demo.Timer(left, minutes);
            if (paused) timer.Pause();
            foreach (var (what, notch) in new[] { ("open", Playing(NotchTab.Calendar)), ("pill", Demo.Notch()), ("pill-music", Playing(mode: NotchMode.Closed)) })
            {
                notch.ShowTimer(timer);
                Shot($"timer{name}-{what}", notch);
            }
        }
        var rings = Demo.Notch();
        rings.ShowBanner(new NotifItem(0, "Timer", "Time is up", "The timer ran for 25 min.", Demo.Now, Tile.Of("\uE916", Palette.Black[Tone.Orange].Color)), canRemove: false);
        Shot("timer-banner", rings);

        foreach (var (name, message) in new (string, Message)[]
        {
            ("charging", Message.Power(Demo.Percent, charging: true)), ("plugged-in", Message.Power(80, charging: false)), ("charged", Message.Power(100, charging: false)),
            ("headphones", Message.Headphones("Headphones", 80)), ("headphones-low", Message.Headphones("Headphones", 12)), ("headphones-cable", Message.Headphones("", null)),
            ("volume", Message.Volume(0.62, muted: false)), ("volume-full", Message.Volume(1, muted: false)), ("volume-off", Message.Volume(0.62, muted: true)),
            ("awake", Message.KeepAwake("until 11:24")),
        })
        {
            var saying = Demo.Notch();
            saying.Say(message);
            Shot("message-" + name, saying);
        }

        Shot("music", Playing());
        var second = Playing();
        second.ShowTrack(Demo.Tracks[1] with { Repeat = RepeatMode.One, Shuffle = false }, true);
        Shot("music-2", second);
        var third = Playing();
        third.ShowTrack(Demo.Tracks[2] with { Playing = false }, true);
        third.Dance(playing: false);
        Shot("music-paused", third);
        var nothing = Demo.Notch();
        nothing.GoTo(NotchMode.Open);
        Shot("music-nothing-ever", nothing);
        nothing.ShowTrack(NowPlaying.Nothing, inPill: true, playOpens: true);
        Shot("music-nothing", nothing);
        nothing.ShowTrack(new NowPlaying { Playing = true, App = "Player", Unnamed = true }, inPill: true);
        Shot("music-unnamed", nothing);
        Shot("music-light", Playing(), light: true);

        var controls = Playing(NotchTab.Controls);
        controls.ShowControls(Demo.Wifi, Demo.Bluetooth, Demo.Awake, SwitchState.Of(false));
        Shot("controls", controls);
        controls.ShowControls(SwitchState.Of(false), SwitchState.Of(false), SwitchState.Of(false), SwitchState.Of(false));
        Shot("controls-off", controls);
        controls.ShowControls(SwitchState.Of(true, Array.Empty<string>()), SwitchState.Of(true, new[] { "Mouse", "Keyboard" }), SwitchState.Of(true), SwitchState.Of(true));
        controls.ShowBattery(Demo.Percent, false, saver: true);
        Shot("controls-on", controls);
        controls.ShowControls(new SwitchState(true, "The network with a really very long name"), SwitchState.Of(null), SwitchState.Of(false), SwitchState.Of(null, "Only on battery"));
        controls.ShowBattery(Demo.Percent, true);
        Shot("controls-missing", controls);

        var files = Playing(NotchTab.Files);
        Shot("files-empty", files);
        foreach (var (path, picture) in Demo.Files()) files.FilesPage.Add(path, picture);
        Shot("files", files);
        files.FilesPage.Expecting = true;
        Shot("files-expecting", files);

        Shot("system", Playing(NotchTab.System));
        var thrifty = Playing(NotchTab.System);
        thrifty.ShowBattery(Demo.Percent, false, saver: true);
        thrifty.SystemPage.Show(Demo.Stats(), saver: true);
        Shot("system-saver", thrifty);
        var desktop = Playing(NotchTab.System);
        var stats = Demo.Stats();
        stats.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { ACLineStatus = 1, BatteryFlag = 128, BatteryLifePercent = 255 });
        desktop.ShowBattery(-1, false);
        desktop.SystemPage.Show(stats);
        desktop.SystemPage.ShowBrightness(null);
        desktop.SystemPage.ShowVolume(0.42, muted: true);
        Shot("system-desktop-pc", desktop);
        Shot("calendar", Playing(NotchTab.Calendar));
        Shot("weather", Playing(NotchTab.Weather));
        var f = Playing(NotchTab.Weather);
        f.ShowWeather(Demo.Weather(), fahrenheit: true);
        Shot("weather-fahrenheit", f);
        var lost = Playing(NotchTab.Weather);
        var nowhere = new WeatherService(new System.Net.Http.HttpClient(), () => Task.FromResult<(double, double)?>(null));
        nowhere.RefreshAsync("").GetAwaiter().GetResult();
        lost.ShowWeather(nowhere, false);
        Shot("weather-no-location", lost);

        var notifs = Playing(NotchTab.Notifications);
        Shot("notifications", notifs);
        notifs.NotificationsPage.Show(Array.Empty<NotifItem>(), allowed: true, Demo.Now);
        Shot("notifications-none", notifs);
        notifs.NotificationsPage.Show(Array.Empty<NotifItem>(), allowed: false, Demo.Now);
        notifs.ShowUnread(3);
        Shot("notifications-denied", notifs);

        var few = Playing(NotchTab.System);
        few.ShowTabs(new[] { NotchTab.System, NotchTab.Music, NotchTab.Weather, NotchTab.Calendar });
        Shot("tabs-few", few);
        few.ShowTabs(new[] { NotchTab.Music });
        Shot("tabs-one", few);

        Save(Render(Settings(new Settings { City = "Vienna" }), 2), Path.Combine(folder, "settings.png"));
        Save(Render(Settings(new Settings
        {
            Theme = "Cover", AutoHide = false, Tabs = new[] { "Controls", "Music", "Calendar", "Weather" }, HiddenTabs = new[] { "Files", "Notifications" },
            ClosedNotch = new[] { "Date", "Clock", "Processor" },
        }), 2), Path.Combine(folder, "settings-changed.png"));

        var banner = Demo.Notch();
        banner.ShowBanner(Demo.Notifications()[0]);
        Shot("banner", banner);
        banner.ShowBanner(Demo.Notifications()[0] with { Body = "Dinner at eight? I booked the table by the window, and Tom brings the pictures from the coast. Tell me if you can't make it so I can call them." });
        Shot("banner-long", banner);
        banner.ShowBanner(Demo.Notifications()[1] with { Body = "" });
        Shot("banner-short", banner);

        // Halfway: the shapes in between
        void Film(string name, NotchView notch, int frames, int every)
        {
            for (int i = 1; i <= frames; i++)
            {
                notch.Motion.Step(1 / 60.0);
                if (i % every == 0) Save(Render(notch, Desk, 2), Path.Combine(folder, $"{name}-{i:00}.png"));
            }
        }
        var moving = Playing(mode: NotchMode.Closed);
        moving.Motion.Finish();
        moving.GoTo(NotchMode.Open);
        Film("opening", moving, 24, 3);
        moving.Motion.Finish();
        moving.GoTo(NotchMode.Closed);
        Film("closing", moving, 24, 3);
        moving.Motion.Finish();
        moving.SelectTab(NotchTab.System);
        moving.GoTo(NotchMode.Open);
        moving.Motion.Finish();
        moving.SelectTab(NotchTab.Music);
        Film("tab", moving, 24, 3);
        moving.SelectTab(NotchTab.Controls);
        moving.Motion.Finish();
        moving.ShowControls(SwitchState.Of(false), new SwitchState(true, "Headphones"), SwitchState.Of(true), SwitchState.Of(true));
        Film("switching", moving, 16, 2);
        moving.Motion.Finish();
        moving.ShowControls(Demo.Wifi, Demo.Bluetooth, SwitchState.Of(false), SwitchState.Of(false));
        moving.Motion.Finish();
        moving.ShowList(ConnectionList.Wifi);
        moving.ControlsPage.Connections.Show(Demo.Networks);
        Film("list-in", moving, 24, 3);
        moving.Motion.Finish();
        moving.ShowList(null);
        Film("list-out", moving, 24, 3);
        var talking = Playing(mode: NotchMode.Closed);
        talking.Motion.Finish();
        talking.Say(Message.Volume(0.4, muted: false));
        Film("message-in", talking, 24, 3);
        talking.Motion.Finish();
        talking.Say(null);
        Film("message-out", talking, 24, 3);
        var touched = Demo.Notch();
        touched.Touched = true;
        Shot("pill-touched", touched);
        var quiet = Demo.Notch();
        quiet.GoTo(NotchMode.Open);
        Film("opening-quiet", quiet, 24, 3);
        var news = Demo.Notch();
        news.ShowBanner(Demo.Notifications()[0]);
        Film("banner-in", news, 24, 3);
        news.Motion.Finish();
        news.SelectTab(NotchTab.Notifications);
        news.GoTo(NotchMode.Open);
        Film("banner-open", news, 24, 3);
    }

    private static readonly Brush Desk = new LinearGradientBrush(Ink.Color(0x6C86B8), Ink.Color(0xC9A7B8), 60);

    /// <summary>What is in the settings window, without the window.</summary>
    public static FrameworkElement Settings(Settings settings)
    {
        var window = new SettingsWindow(settings, _ => { }, _ => Task.FromResult(""));
        window.ShowValues(settings, fahrenheit: false, hasBattery: true);
        window.ShowAccent(WindowsColors.Default.Accent);
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var page = new ContentControl { Width = 470, Background = window.Background, Foreground = window.Foreground, FontFamily = window.FontFamily, FontSize = window.FontSize, Content = content, UseLayoutRounding = true };
        return new Border { Background = window.Background, Child = page };
    }

    private static BitmapSource Render(NotchView notch, Brush background, double scale)
    {
        if (notch.Parent is Panel old) old.Children.Clear();
        return Render(new Grid { Width = notch.Width, Height = notch.Height, Background = background, Children = { notch } }, scale);
    }

    public static BitmapSource Render(FrameworkElement what, double scale)
    {
        what.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        what.Arrange(new Rect(what.DesiredSize));
        what.UpdateLayout();
        var b = new RenderTargetBitmap((int)(what.ActualWidth * scale), (int)(what.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        b.Render(what);
        b.Freeze();
        return b;
    }

    public static void Save(BitmapSource image, string path)
    {
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var file = File.Create(path);
        png.Save(file);
    }
}
