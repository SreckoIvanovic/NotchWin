using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Trailer;

/// <summary>
/// What happens in the trailer. The music has 100 beats per minute and what matters happens on a beat, so everything here
/// is timed in bars of four beats.
/// </summary>
internal sealed class Story
{
    /// <summary>The Store doesn't want more than a minute, and the sound in the file is always a few milliseconds longer.</summary>
    public const double Length = 25 * Bar - 0.1;
    public const double Beat = 0.6, Bar = 4 * Beat;

    /// <summary>Of the short one without words for the README, see <see cref="Loop"/>.</summary>
    public const double LoopLength = 15.6;

    /// <summary>Where the pointer goes to open the notch.</summary>
    private static readonly Point Pill = new(664, 15);
    private static readonly Point FolderAt = new(166, 234), MessageAt = new(694, 234);
    /// <summary>What people have chosen in Windows. Its own blue would look like the cover of the song.</summary>
    private static readonly Color Rose = Color.FromRgb(0xC3, 0x00, 0x52);
    private static readonly TimeSpan[] Songs = { TimeSpan.FromSeconds(222), TimeSpan.FromSeconds(187), TimeSpan.FromSeconds(254) };

    private readonly NotchView _notch;
    private readonly Pointer _pointer;
    private readonly Countdown _timer;
    private readonly IEnumerator<double> _script;
    private double _next, _songSince;
    private int _song;
    private bool _awake, _saving;

    public Story(bool loop = false)
    {
        Scene = new Scene(startsBlack: !loop);
        (_notch, _pointer) = (Scene.Notch, Scene.Pointer);
        _notch.ShowTrack(Demo.Tracks[0] with { Playing = false }, inPill: false);
        _notch.MusicPage.ShowTime(TimeSpan.Zero, Songs[0]);
        _notch.MusicPage.PlayPause += () => Play(0);
        _notch.MusicPage.Next += () => Play(_song + 1);
        foreach (var (path, picture) in Demo.Files().Skip(1).Take(3)) _notch.FilesPage.Add(path, picture);
        _notch.ControlsPage.KeepAwakeSwitched += on => Switch(on, _saving);
        _notch.ControlsPage.BatterySaverSwitched += on => Switch(_awake, on);
        _notch.ControlsPage.ListClicked += list => _notch.ControlsPage.Connections.Show(list == ConnectionList.Wifi ? Demo.Networks : Demo.Devices);
        Switch(false, false);
        _timer = new Countdown(() => Demo.Now.ToUniversalTime().AddSeconds(Scene.Now));
        _notch.ShowTimer(_timer);
        _notch.CalendarPage.TimerUsed += () => _notch.ShowTimer(_timer);
        _notch.Motion.Finish();
        int second = -1, left = 0;
        Scene.EveryFrame(() =>
        {
            if (_timer.On && _timer.Seconds != left)
            {
                left = _timer.Seconds;
                _notch.ShowTimer(_timer);
            }
            if ((int)Scene.Now == second) return;
            second = (int)Scene.Now;
            _notch.SystemPage.Show(Demo.Stats(second), _saving);
            if (Scene.Playing) _notch.MusicPage.ShowTime(TimeSpan.FromSeconds(Scene.Now - _songSince), Songs[_song]);
        });
        var acts = loop ? new[] { Loop() } : new[] { Opening(), Music(), Files(), Notifications(), Switches(), Sliders(), Day(), News(), Themes(), Fullscreen(), Ending() };
        _script = acts.SelectMany(act => act).GetEnumerator();
        if (!loop) return;
        Play(0); // since long before the first picture
        _notch.Motion.Finish();
    }

    public Scene Scene { get; }

    public void Step()
    {
        while (Scene.Now >= _next - 1e-6 && _script.MoveNext()) _next = _script.Current;
        Scene.Step();
    }

    // Each act returns the times when it wants to go on, in seconds from the start of the film

    private static double At(double bar, double beat = 0) => bar * Bar + beat * Beat;

    /// <summary>A black screen turns out to be the notch.</summary>
    private IEnumerable<double> Opening()
    {
        yield return 0.15;
        Scene.Say("A notch for Windows", Scene.Height / 2.0, size: 92);
        yield return At(1) - 0.36;
        Scene.Hush();
        yield return At(1) - 0.1;
        Scene.ShrinkBlack();
        yield return At(1);
        Scene.Cue("land");
        yield return At(1) + 0.75;
        Scene.RevealNotch();
        yield return At(1, 1.6);
        Scene.Say("Small until you need it", 640);
        Zoom(2.35, 2.2);
        yield return At(1, 2.8);
        _pointer.Appear(new Point(840, 330));
        yield return At(2, 0.05);
        _pointer.Go(Pill, 0.85);
    }

    /// <summary>It opens, and a click on Play starts the music of the film.</summary>
    private IEnumerable<double> Music()
    {
        yield return At(2, 1) - 0.22;
        _notch.Touched = true;
        Scene.Hush();
        yield return At(2, 1);
        Open();
        yield return At(2, 2);
        _pointer.Go(Scene.On(Scene.Button("Play")), 0.85);
        foreach (double t in ClickAt(At(3))) yield return t;
        Zoom(2.5, 5.2);
        yield return At(3, 0.7);
        Scene.Say("Controls whatever is playing");
        yield return At(3, 2);
        _pointer.Go(Scene.On(Scene.Button("Next track")), 0.6);
        foreach (double t in ClickAt(At(4))) yield return t;
        foreach (double t in ClickAt(At(5))) yield return t;
        yield return At(5, 1);
        Scene.Hush();
        _pointer.Go(new Point(860, 300), 0.8);
        yield return At(5, 2);
        Close();
        Zoom(3.1, 1.1);
        yield return At(5, 2.5);
        Scene.Say("The song stays in view", 760);
    }

    /// <summary>A photo from a folder waits in the notch, and goes into a message from there.</summary>
    private IEnumerable<double> Files()
    {
        yield return At(6) - 0.24;
        Scene.Hush();
        Zoom(1.85, 1.1);
        yield return At(6, 0.4);
        var closeFolder = Scene.Open(Mock.Folder(), FolderAt.X - Mock.Margin, FolderAt.Y - Mock.Margin);
        yield return At(6, 0.7);
        var photo = Mock.PhotoAt(0);
        _pointer.Go(FolderAt + new Vector(photo.X + photo.Width / 2, photo.Y + photo.Height / 2), 0.72);
        Scene.Say("Drop files on it", 740, center: 1392);
        yield return At(6, 2);
        var print = Mock.Print(Mock.Photos[0].Picture);
        Carry(print);
        yield return At(6, 2.2);
        _pointer.Go(Pill + new Vector(-20, 4), 0.75);
        yield return At(7) - 0.1;
        _notch.SelectTab(NotchTab.Files);
        _notch.FilesPage.Expecting = true;
        Open();
        yield return At(7, 0.6);
        _pointer.Go(new Point(690, 116), 0.42);
        yield return At(7, 1.5);
        Drop();
        _notch.FilesPage.Expecting = false;
        _notch.FilesPage.Add(@"C:\Demo\Morning.jpg", Icons.Photo(Mock.Photos[0].Picture));
        yield return At(7, 2.5);
        Scene.Hush();
        closeFolder();
        _pointer.Go(new Point(790, 300), 0.55);
        yield return At(7, 3);
        Close();

        yield return At(7, 3.4);
        var closeMessage = Scene.Open(Mock.Message(), MessageAt.X - Mock.Margin, MessageAt.Y - Mock.Margin);
        Scene.Say("Drag them out anywhere", 740, center: 528);
        yield return At(8) - 0.5;
        _pointer.Go(Pill, 0.5);
        yield return At(8) - 0.02;
        _notch.Touched = true;
        yield return At(8, 0.3);
        Open();
        yield return At(8, 1);
        var tile = Scene.Find<Image>(_notch.FilesPage.List, i => (i.DataContext as ShelfItem)?.Name == "Morning.jpg");
        _pointer.Go(Scene.On(tile), 0.45);
        yield return At(8, 2);
        Carry(print);
        yield return At(8, 2.2);
        _pointer.Go(MessageAt + new Vector(Mock.Attachment.X + Mock.Attachment.Width / 2, Mock.Attachment.Y + Mock.Attachment.Height / 2), 0.7);
        yield return At(8, 3.5);
        Drop();
        var attachment = new Image { Source = print, Width = Mock.Attachment.Width, Height = Mock.Attachment.Height };
        var closeAttachment = Scene.Open(attachment, MessageAt.X + Mock.Attachment.X, MessageAt.Y + Mock.Attachment.Y);
        yield return At(9, 0.2);
        Close();
        Scene.Hush();
        _pointer.Go(new Point(900, 560), 0.8);
        yield return At(9, 1);
        closeMessage();
        closeAttachment();
        Zoom(2.4, 1.1);
    }

    /// <summary>The answer drops out of the notch, goes away again and is still in the list.</summary>
    private IEnumerable<double> Notifications()
    {
        yield return At(9, 2);
        _notch.ShowUnread(1);
        _notch.ShowBanner(Demo.Notifications()[0]);
        Scene.Cue("banner");
        yield return At(9, 2.8);
        Scene.Say("Notifications drop in", 640);
        yield return At(10, 0.2);
        _pointer.Go(new Point(700, 62), 0.7);
        yield return At(10, 1.5);
        Scene.Say("Swipe them away", 640);
        yield return At(10, 1.75);
        var swipe = new Swipe(_notch.Banner);
        _pointer.Press();
        _pointer.Go(new Point(706, -6), 0.36);
        while (Scene.Now < At(10, 2.4))
        {
            swipe.Push(62 - _pointer.At.Y);
            yield return Scene.Now + 1.0 / Scene.Fps;
        }
        swipe.LetGo();
        _pointer.Release();
        _notch.GoTo(NotchMode.Closed);
        Scene.Cue("swipe");

        yield return At(10, 2.9);
        _pointer.Go(Pill + new Vector(0, 2), 0.35);
        yield return At(11) - 0.22;
        Scene.Hush();
        _notch.Touched = true;
        yield return At(11);
        Open();
        yield return At(11, 0.5);
        _pointer.Go(Scene.On(Tab(NotchTab.Notifications)), 0.45);
        foreach (double t in ClickAt(At(11, 1.5))) yield return t;
        _notch.ShowUnread(0);
        yield return At(11, 1.8);
        Scene.Say("Catch up later");
        yield return At(11, 2.5);
        _pointer.Go(Scene.On(_notch.NotificationsPage.List, 0.6, 0.18), 0.6);
    }

    /// <summary>One of the switches, and what is behind the arrow of another one.</summary>
    private IEnumerable<double> Switches()
    {
        yield return At(12, 0.6);
        Scene.Hush();
        _pointer.Go(Scene.On(Tab(NotchTab.Controls)), 0.5);
        foreach (double t in ClickAt(At(12, 1.5))) yield return t;
        yield return At(12, 1.8);
        Scene.Say("Keep it awake");
        yield return At(12, 2.2);
        _pointer.Go(Scene.On(_notch.ControlsPage.KeepAwake, 0.44, 0.58), 0.45);
        foreach (double t in ClickAt(At(12, 3))) yield return t;
        yield return At(13, 0.1);
        _pointer.Go(Scene.On(_notch.ControlsPage.WifiList), 0.5);
        foreach (double t in ClickAt(At(13, 1))) yield return t;
        Scene.Hush();
        yield return At(13, 1.3);
        Scene.Say("Pick a network");
        yield return At(13, 2);
        _pointer.Go(Scene.On(_notch.ControlsPage.Connections.List, 0.34, 0.41), 0.5);
    }

    /// <summary>Turning it down turns down the music of the film, and the lights go out in it.</summary>
    private IEnumerable<double> Sliders()
    {
        yield return At(13, 3.6);
        Scene.Hush();
        _pointer.Go(Scene.On(Tab(NotchTab.System)), 0.45);
        foreach (double t in ClickAt(At(14, 0.5))) yield return t;
        yield return At(14, 0.8);
        Scene.Say("Turn it down");
        _pointer.Go(Scene.On(_notch.SystemPage.Volume, Scene.Volume.At(0)), 0.5);
        yield return At(14, 1.9);
        foreach (double t in Slide(Scene.Volume, _notch.SystemPage.Volume, 0.06, 0.62)) yield return t;
        yield return At(15);
        foreach (double t in Slide(Scene.Volume, _notch.SystemPage.Volume, 0.62, 0.42)) yield return t;
        yield return At(15, 0.9);
        Scene.Hush();
        _pointer.Go(Scene.On(_notch.SystemPage.Brightness, Scene.Brightness.At(0)), 0.5);
        yield return At(15, 1.2);
        Scene.Say("Dim the lights");
        yield return At(15, 1.9);
        foreach (double t in Slide(Scene.Brightness, _notch.SystemPage.Brightness, 0.18, 0.75)) yield return t;
        yield return At(15, 3.7);
        foreach (double t in Slide(Scene.Brightness, _notch.SystemPage.Brightness, 0.75, 0.6)) yield return t;
    }

    /// <summary>The weather, the calendar and a timer, which goes on in the closed notch.</summary>
    private IEnumerable<double> Day()
    {
        yield return At(16, 0.8);
        Scene.Hush();
        _pointer.Go(Scene.On(Tab(NotchTab.Weather)), 0.45);
        foreach (double t in ClickAt(At(16, 1.65))) yield return t;
        yield return At(16, 1.9);
        Scene.Say("See what the day brings");
        yield return At(16, 3.4);
        _pointer.Go(Scene.On(Tab(NotchTab.Calendar)), 0.4);
        foreach (double t in ClickAt(At(17, 0.25))) yield return t;
        yield return At(17, 1.1);
        Scene.Hush();
        _pointer.Go(Scene.On(_notch.CalendarPage.TimerButton), 0.48);
        foreach (double t in ClickAt(At(17, 2))) yield return t;
        yield return At(17, 2.2);
        Scene.Say("Set a timer");
        _pointer.Go(Scene.On(_notch.CalendarPage.StartButton), 0.42);
        foreach (double t in ClickAt(At(17, 3.25))) yield return t;
        yield return At(17, 3.7);
        _pointer.Go(new Point(870, 320), 0.6);
        yield return At(18, 0.4);
        Close();
        Zoom(3.1, 1.1);
    }

    /// <summary>What the closed notch has to say now and then.</summary>
    private IEnumerable<double> News()
    {
        yield return At(18, 2.1);
        Scene.Hush();
        yield return At(18, 2.5);
        _notch.ShowBattery(Demo.Percent, pluggedIn: true);
        Say(Message.Power(Demo.Percent, charging: true));
        yield return At(18, 2.7);
        Scene.Say("A quick word when it matters", 760);
        yield return At(19, 0.5);
        Say(Message.Headphones("Headphones", 80));
        yield return At(19, 2);
        _pointer.Go(Pill + new Vector(0, 2), 0.45);
        Zoom(2.4, 0.9);
    }

    /// <summary>On every beat another one.</summary>
    private IEnumerable<double> Themes()
    {
        yield return At(19, 2.55);
        _notch.Touched = true;
        yield return At(19, 2.9);
        Scene.Hush();
        Open();
        yield return At(19, 3.4);
        Scene.Say("Make it yours");
        _pointer.Go(new Point(604, 172), 0.6);
        foreach (var (theme, time) in new[] { (Theme.Graphite, At(20)), (Theme.Light, At(20, 1)), (Theme.Accent, At(20, 2)), (Theme.Cover, At(20, 3)) })
        {
            yield return time;
            _notch.ShowTheme(theme, WindowsColors.Default with { Accent = Rose });
            Scene.Cue("theme");
        }
    }

    /// <summary>A film gets the whole screen, without a notch in it.</summary>
    private IEnumerable<double> Fullscreen()
    {
        yield return At(21, 0.4);
        Scene.Hush();
        _pointer.Go(new Point(760, 420), 0.7);
        Zoom(Scene.WholeDesk, 1.1);
        yield return At(21, 1.2);
        Close();
        var player = new Player(Scene);
        var closePlayer = Scene.Open(player, 0, 0);
        yield return At(21, 1.7);
        _pointer.Go(Player.FullscreenButton, 0.6);
        yield return At(21, 3);
        Scene.NotchVisible.Go(Scene.Now, 0, 0.18);
        player.Full.Go(Scene.Now, 1, 0.55);
        Scene.Cue("fullscreen");
        yield return At(21, 3.3);
        _pointer.Vanish();
        // Nobody can see it now, and in the end it has to be as black and as small as at the start
        _notch.ShowTheme(Theme.Black, WindowsColors.Default);
        _timer.Stop();
        _notch.ShowTimer(_timer);
        yield return At(21, 3.8);
        Scene.Say("Makes room for fullscreen", 660);
        yield return At(23) - 1.3;
        Scene.Hush();
        yield return At(23) - 1.15;
        player.Full.Go(Scene.Now, 0, 0.45);
        closePlayer();
        Scene.NotchVisible.Go(Scene.Now, 1, 0.18);
    }

    /// <summary>In the end there is nothing but the notch.</summary>
    private IEnumerable<double> Ending()
    {
        yield return At(23) - 0.72;
        Scene.EmptyNotch();
        yield return At(23) - 0.58;
        Scene.GrowBlack();
        yield return At(23);
        Scene.Cue("end");
        yield return At(23) + 0.12;
        Scene.ShowEndCard();
        yield return double.MaxValue;
    }

    /// <summary>A quick tour that ends the way it began, so that it can start over without anybody noticing.</summary>
    private IEnumerable<double> Loop()
    {
        var away = new Point(850, 420);
        _pointer.Appear(away);
        yield return 0.5;
        _pointer.Go(Pill, 0.8);
        yield return 1.1;
        _notch.Touched = true;
        yield return 1.3;
        Open();
        yield return 2.2;
        _pointer.Go(Scene.On(Scene.Button("Next track")), 0.7);
        foreach (double t in ClickAt(3)) yield return t;
        foreach (var (tab, time) in new[] { (NotchTab.Controls, 4.4), (NotchTab.System, 7), (NotchTab.Weather, 8.3), (NotchTab.Calendar, 9.6) })
        {
            yield return time - 0.55;
            _pointer.Go(Scene.On(Tab(tab)), 0.45);
            foreach (double t in ClickAt(time)) yield return t;
            if (tab != NotchTab.Controls) continue;
            yield return time + 0.3;
            _pointer.Go(Scene.On(_notch.ControlsPage.WifiList), 0.5);
            foreach (double t in ClickAt(time + 0.95)) yield return t;
            yield return time + 1.25;
            _pointer.Go(Scene.On(_notch.ControlsPage.Connections.List, 0.34, 0.41), 0.4);
        }
        yield return 10.1;
        _pointer.Go(new Point(604, 172), 0.6);
        foreach (var (theme, time) in new[] { (Theme.Graphite, 10.7), (Theme.Light, 11.3), (Theme.Accent, 11.9), (Theme.Cover, 12.5), (Theme.Black, 13.1) })
        {
            yield return time;
            _notch.ShowTheme(theme, WindowsColors.Default with { Accent = Rose });
        }
        yield return 13.2;
        _pointer.Go(away, 0.8);
        yield return 13.7;
        Close();
        yield return 14.8;
        Play(0); // the next song begins, which is the one from the start
        yield return double.MaxValue;
    }

    // ---- What happens more than once ----

    private void Play(int song)
    {
        (_song, _songSince) = (song, Scene.Now);
        Scene.Playing = true;
        _notch.ShowTrack(Demo.Tracks[song], inPill: true);
        _notch.MusicPage.ShowTime(TimeSpan.Zero, Songs[song]);
        Scene.Cue("song");
    }

    private void Switch(bool awake, bool saving)
    {
        (_awake, _saving) = (awake, saving);
        _notch.ShowControls(Demo.Wifi, Demo.Bluetooth, awake ? Demo.Awake : SwitchState.Of(false), SwitchState.Of(saving));
        _notch.ShowBattery(Demo.Percent, pluggedIn: false, saver: saving);
    }

    private void Say(Message message) { _notch.Say(message); Scene.Cue("message"); }
    private void Zoom(double to, double seconds) => Scene.Zoom.Go(Scene.Now, to, seconds);
    private void Open() { _notch.GoTo(NotchMode.Open); Scene.Cue("open"); }
    private void Close() { _notch.GoTo(NotchMode.Closed); Scene.Cue("close"); }
    private void Carry(System.Windows.Media.ImageSource picture) { _pointer.Carry(picture); Scene.Cue("pick"); }
    private void Drop() { _pointer.LetGo(); Scene.Cue("drop"); }

    private FrameworkElement Tab(NotchTab tab) => _notch.ButtonOf(tab);

    /// <summary>The button does its work when it is let go, so that is what happens on the beat.</summary>
    private IEnumerable<double> ClickAt(double time)
    {
        yield return time - 0.09;
        _pointer.Press();
        yield return time;
        _pointer.Release();
        Scene.Cue("click");
    }

    /// <summary>Drags a slider to a level, with the pointer on it.</summary>
    private IEnumerable<double> Slide(Tween level, FrameworkElement bar, double to, double seconds)
    {
        _pointer.Press();
        level.Go(Scene.Now, to, seconds);
        _pointer.Go(Scene.On(bar, to), seconds);
        yield return Scene.Now + seconds;
        _pointer.Release();
    }

    /// <summary>Pushes a banner like the mouse does. Its own code asks where the real mouse is.</summary>
    private sealed class Swipe(BannerView banner)
    {
        private const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        private readonly System.Reflection.FieldInfo _pressedAt = typeof(BannerView).GetField("_pressedAt", Hidden)!;
        private readonly Action<double> _pushed = (Action<double>)typeof(BannerView).GetField("Pushed", Hidden)!.GetValue(banner)!;

        public void Push(double up)
        {
            _pressedAt.SetValue(banner, new Point());
            if (up > 4) _pushed(up);
        }

        public void LetGo() => _pressedAt.SetValue(banner, null);
    }
}
