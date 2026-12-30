using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Tests;

/// <summary>The real notch, stepped by hand and without a window.</summary>
[Collection(WpfThread.Name)]
public class NotchViewTests(WpfThread wpf)
{
    private static NotchView NewNotch()
    {
        var notch = new NotchView();
        notch.Motion.Manual = true;
        notch.ShowTime(new DateTime(2026, 12, 30, 9, 41, 0));
        LayOut(notch);
        return notch;
    }

    private static void LayOut(NotchView notch)
    {
        notch.Motion.Finish();
        notch.Measure(new Size(notch.Width, notch.Height));
        notch.Arrange(new Rect(0, 0, notch.Width, notch.Height));
        notch.UpdateLayout();
    }

    /// <summary>At rest the edges are on whole pixels, so on a display with 125 % they are a bit off.</summary>
    private static void AssertSize(Size expected, NotchView notch)
    {
        Assert.Equal(expected.Width, notch.Outline.Width, tolerance: 0.5);
        Assert.Equal(expected.Height, notch.Outline.Height, tolerance: 0.5);
    }

    private static readonly NowPlaying Song = new() { Title = "Song", Artist = "Someone", Playing = true };

    private static WeatherService Weather(double temperature = 6.4)
    {
        var w = new WeatherService();
        w.Apply(FormattableString.Invariant($$"""
            {
              "current": { "time": "2026-12-30T09:41", "temperature_2m": {{temperature}}, "weather_code": 61, "is_day": 1, "relative_humidity_2m": 100, "wind_speed_10m": 120 },
              "hourly": { "time": ["2026-12-30T09:00", "2026-12-30T10:00"], "temperature_2m": [1, 2], "weather_code": [0, 0], "is_day": [1, 1] },
              "daily": { "temperature_2m_max": [1], "temperature_2m_min": [0], "uv_index_max": [11.2] }
            }
            """));
        return w;
    }

    private static NotifItem News(string body = "") => new(1, "Mail", "Hello", body, new DateTime(2026, 12, 30, 9, 40, 0), null);

    private static readonly NotchTab[] AllTabs = Enum.GetValues<NotchTab>();

    [Fact]
    public void Opens_and_closes_to_its_full_sizes() => wpf.Run(() =>
    {
        var notch = NewNotch();
        AssertSize(NotchView.ClosedSize, notch);

        notch.GoTo(NotchMode.Open);
        for (int i = 0; i < 120; i++) notch.Motion.Step(1.0 / 60);
        Assert.True(notch.Motion.AtRest);
        AssertSize(NotchView.OpenSize, notch);
        Assert.Equal(notch.Width / 2, notch.Outline.Left + notch.Outline.Width / 2, tolerance: 0.5);

        notch.GoTo(NotchMode.Closed);
        double narrowest = double.MaxValue;
        for (int i = 0; i < 120; i++) { notch.Motion.Step(1.0 / 60); narrowest = Math.Min(narrowest, notch.Outline.Width); }
        AssertSize(NotchView.ClosedSize, notch);
        Assert.True(narrowest > NotchView.ClosedSize.Width - 3, "it swings back too far");
    });

    [Fact]
    public void The_pill_swells_under_the_mouse() => wpf.Run(() =>
    {
        var notch = NewNotch();

        notch.Touched = true;
        notch.Motion.Finish();
        Assert.True(notch.Outline.Width > NotchView.ClosedSize.Width);

        notch.Touched = false;
        notch.Motion.Finish();
        AssertSize(NotchView.ClosedSize, notch);
    });

    [Fact]
    public void Shows_one_page_at_a_time() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.GoTo(NotchMode.Open);
        foreach (var tab in AllTabs)
        {
            notch.SelectTab(tab);
            notch.Motion.Finish();

            var visible = notch.Pages.Children.Cast<UIElement>().Select((p, i) => (p, i)).Where(x => x.p.Visibility == Visibility.Visible).ToList();
            Assert.Equal((int)tab, Assert.Single(visible).i);
            Assert.True(visible[0].p.IsHitTestVisible);
        }

        notch.GoTo(NotchMode.Closed);
        notch.Motion.Finish();
        Assert.DoesNotContain(notch.Pages.Children.Cast<UIElement>(), p => p.Visibility == Visibility.Visible);
    });

    private static string Shown(NotchView notch) =>
        string.Join(' ', notch.TabButtons.Children.Cast<RadioButton>().Select(b => AutomationProperties.GetName(b) + (b.IsChecked == true ? "*" : "")));

    [Fact]
    public void There_are_only_the_tabs_that_people_want_and_in_their_order() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.GoTo(NotchMode.Open);
        Assert.Equal("Music* Controls Files System Calendar Weather Notifications", Shown(notch));

        notch.ShowTabs(new[] { NotchTab.Weather, NotchTab.Music, NotchTab.Calendar });
        LayOut(notch);
        Assert.Equal("Weather Music* Calendar", Shown(notch));
        Assert.Equal(NotchTab.Music, notch.Tab);
        Assert.Equal(notch.Width / 2, notch.Tabs.TransformToAncestor(notch).TransformBounds(new Rect(notch.Tabs.RenderSize)) is var r ? r.Left + r.Width / 2 : 0, tolerance: 1);
        Assert.Equal(42, notch.TabIndicator.X);

        notch.SelectTab(NotchTab.Files);
        Assert.Equal(NotchTab.Music, notch.Tab);
        Assert.False(notch.Has(NotchTab.Files));

        // The one that is open goes away
        notch.ShowTabs(new[] { NotchTab.Calendar, NotchTab.Weather });
        LayOut(notch);
        Assert.Equal((NotchTab.Calendar, "Calendar* Weather", 0.0), (notch.Tab, Shown(notch), notch.TabIndicator.X));
        Assert.Equal(Visibility.Visible, notch.CalendarPage.Visibility);
        Assert.Equal(Visibility.Hidden, notch.MusicPage.Visibility);

        notch.ShowTabs(AllTabs);
        Assert.Equal("Music Controls Files System Calendar* Weather Notifications", Shown(notch));
    });

    [Fact]
    public void The_wheel_goes_through_the_tabs_in_their_order() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowTabs(new[] { NotchTab.System, NotchTab.Music, NotchTab.Controls });
        notch.GoTo(NotchMode.Open);
        NotchTab Turn(int delta)
        {
            notch.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
            return notch.Tab;
        }

        Assert.Equal(NotchTab.Controls, Turn(-120));
        Assert.Equal(NotchTab.Controls, Turn(-120)); // it stops at the end
        Assert.Equal(NotchTab.Music, Turn(120));
        Assert.Equal(NotchTab.System, Turn(240));
    });

    [Fact]
    public void A_banner_is_as_high_as_its_text() => wpf.Run(() =>
    {
        var notch = NewNotch();
        double Height(string body)
        {
            notch.ShowBanner(News(body));
            LayOut(notch);
            return notch.Outline.Height;
        }

        double none = Height(""), one = Height("One line"), two = Height(string.Join(' ', Enumerable.Repeat("many words", 40)));

        Assert.True(none < one && one < two, $"{none}, {one}, {two}");
        Assert.Equal(none, Height("")); // not the height of the one before
    });

    public static TheoryData<bool, bool, bool> Marks()
    {
        var all = new TheoryData<bool, bool, bool>();
        foreach (bool battery in new[] { true, false })
            foreach (bool music in new[] { true, false })
                foreach (bool open in new[] { true, false }) all.Add(battery, music, open);
        return all;
    }

    [Theory]
    [MemberData(nameof(Marks))]
    public void Nothing_in_the_header_overlaps(bool battery, bool music, bool open) => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(battery ? 100 : -1, pluggedIn: true);
        notch.ShowWeather(Weather(-28.4), fahrenheit: false);
        notch.ShowUnread(12);
        if (music) notch.ShowTrack(Song, inPill: true);
        if (open) notch.GoTo(NotchMode.Open);

        foreach (var tab in AllTabs)
        {
            notch.SelectTab(tab);
            LayOut(notch);
            Assert.True(AssertNothingOverlaps(notch, tab.ToString()).Count >= 2);
        }
    });

    /// <returns>Everything that can be seen in the header or in the closed notch.</returns>
    private static List<string> AssertNothingOverlaps(NotchView notch, string where)
    {
        var marks = notch.Stage.Children.Cast<FrameworkElement>()
            .Where(e => e != notch.Pages && e != notch.Banner && e.Visibility == Visibility.Visible && e.Opacity > 0)
            .Select(e => (e.Name, Box: Inner(e.TransformToAncestor(notch).TransformBounds(new Rect(e.RenderSize))))).ToList();

        Assert.All(marks, m => Assert.True(notch.Outline.Contains(m.Box), $"{where}: {m.Name} sticks out: {m.Box}"));
        for (int i = 0; i < marks.Count; i++)
            for (int k = i + 1; k < marks.Count; k++)
                Assert.False(marks[i].Box.IntersectsWith(marks[k].Box), $"{where}: {marks[i].Name} and {marks[k].Name}");
        return marks.Select(m => m.Name).ToList();
        // The empty line above and below a text doesn't count
        static Rect Inner(Rect r) => new(r.X, r.Y + r.Height / 5, r.Width, r.Height * 3 / 5);
    }

    [Theory]
    [InlineData(false, 0, 0, false)]
    [InlineData(false, 3, 0, false)]
    [InlineData(true, 0, 0, false)]
    [InlineData(true, 3, 0, true)]
    [InlineData(false, 0, 0, true)]
    [InlineData(false, 0, 25, false)]
    [InlineData(false, 3, 300, true)]
    [InlineData(true, 0, 300, true)]
    [InlineData(true, 3, 25, false)]
    public void The_closed_notch_shows_what_people_want_and_has_room_for_it(bool music, int unread, int timer, bool awake) => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(-28.4), fahrenheit: false);
        notch.ShowUnread(unread);
        if (music) notch.ShowTrack(Song, inPill: true);
        if (timer > 0) notch.ShowTimer(Timer(timer));
        notch.ShowControls(SwitchState.Of(null), SwitchState.Of(null), SwitchState.Of(awake), SwitchState.Of(null));
        var all = Enum.GetValues<PillMark>();
        var elements = new Dictionary<PillMark, string>
        {
            [PillMark.Battery] = "BatteryMark", [PillMark.Clock] = "ClockMark", [PillMark.Date] = "DateMark", [PillMark.Weather] = "SkyMark", [PillMark.Processor] = "ProcessorMark",
        };

        for (int choice = 0; choice < 1 << all.Length; choice++)
        {
            var chosen = all.Where(m => (choice >> (int)m & 1) == 1).ToList();
            string what = $"[{string.Join(' ', chosen)}]";
            notch.ShowInPill(chosen);
            notch.ShowProcessor(100);
            LayOut(notch);

            var seen = AssertNothingOverlaps(notch, what);
            // The cover and the equalizer are there instead of everything but the time, and a timer instead of the battery
            Assert.All(all, m => Assert.True(seen.Contains(elements[m]) == (chosen.Contains(m) && (!music || m == PillMark.Clock) && (timer == 0 || m != PillMark.Battery)), $"{what}: {m}"));
            Assert.Equal((music, music, unread > 0, timer > 0, awake), (seen.Contains("Cover"), seen.Contains("Equalizer"), seen.Contains("UnreadDot"), seen.Contains("TimerMark"), seen.Contains("CupMark")));
            Assert.True(notch.Pill.Width >= NotchView.ClosedSize.Width, what);
            Assert.Equal(notch.Pill.Width, notch.Outline.Width, tolerance: 0.5); // where the mouse finds it is where it is
            Assert.Equal(notch.Pill.Left, notch.Outline.Left, tolerance: 0.5);
            if (seen.Contains("ClockMark"))
            {
                var clock = notch.ClockMark.TransformToAncestor(notch).TransformBounds(new Rect(notch.ClockMark.RenderSize));
                Assert.Equal(notch.Width / 2, clock.Left + clock.Width / 2, tolerance: 1);
            }
        }
    });

    [Theory]
    [InlineData(82, "BatteryMark SkyMark DegreesMark ClockMark")]
    [InlineData(-1, "DateMark SkyMark DegreesMark ClockMark")]
    public void Without_a_choice_the_closed_notch_suits_the_PC(int battery, string expected) => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(battery, pluggedIn: false);
        notch.ShowWeather(Weather(), fahrenheit: false);
        notch.ShowProcessor(21);
        LayOut(notch);

        Assert.Equal(expected, string.Join(' ', AssertNothingOverlaps(notch, "")));
        AssertSize(NotchView.ClosedSize, notch);
    });

    [Fact]
    public void A_busy_processor_has_enough_room_at_once() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(), fahrenheit: false);
        notch.ShowInPill(Enum.GetValues<PillMark>());
        notch.ShowProcessor(5);
        LayOut(notch);

        notch.ShowProcessor(100);
        LayOut(notch);
        double width = notch.Pill.Width;
        notch.ShowTime(new DateTime(2026, 12, 30, 9, 42, 0)); // everything is placed again
        Assert.Equal(width, notch.Pill.Width);
    });

    [Fact]
    public void A_wider_closed_notch_is_still_found_after_it_was_open() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(), fahrenheit: false);
        notch.ShowInPill(Enum.GetValues<PillMark>());
        notch.ShowProcessor(21);
        LayOut(notch);
        var before = notch.Pill;
        Assert.True(before.Width > NotchView.ClosedSize.Width);

        notch.GoTo(NotchMode.Open);
        LayOut(notch);
        AssertSize(NotchView.OpenSize, notch);
        Assert.Equal(before, notch.Pill);
        Assert.Equal(Visibility.Hidden, notch.ProcessorMark.Visibility); // the System tab has it
        Assert.Equal(Visibility.Hidden, notch.DateMark.Visibility);

        notch.GoTo(NotchMode.Closed);
        LayOut(notch);
        AssertSize(before.Size, notch);
    });

    public static TheoryData<string> Messages() => new() { "power", "headphones", "volume", "muted", "awake", "long" };

    private static Message MessageAbout(string what) => what switch
    {
        "power" => Message.Power(82, charging: true),
        "headphones" => Message.Headphones("Headphones", 80),
        "volume" => Message.Volume(1, muted: false),
        "muted" => Message.Volume(0.5, muted: true),
        "awake" => Message.KeepAwake("until 11:24 PM"),
        _ => Message.Headphones("The headphones with a really very long name", 100),
    };

    [Theory]
    [MemberData(nameof(Messages))]
    public void The_closed_notch_says_something_and_then_is_as_before(string what) => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(), fahrenheit: false);
        notch.ShowTrack(Song, inPill: true);
        notch.ShowUnread(2);
        LayOut(notch);
        var before = AssertNothingOverlaps(notch, "before");

        notch.Say(MessageAbout(what));
        LayOut(notch);
        AssertSize(new Size(310, 38), notch);
        Assert.Equal(new Size(310, 38), notch.Pill.Size); // resting the mouse anywhere on it opens the notch
        Assert.Equal(new[] { "MessageMark" }, AssertNothingOverlaps(notch, what));
        Assert.False(notch.PillShowsMusic);
        // Everything in it is one after the other and none is cut off
        var parts = Descendants(notch.MessageMark).Where(e => e.IsVisible || e.Visibility == Visibility.Visible)
            .Where(e => e is TextBlock { Text.Length: > 0 } or BatteryIcon or Ring || e == notch.MessageMark.Bar)
            .Where(e => VisualTreeHelper.GetParent(e) is not UIElement { Visibility: not Visibility.Visible } && e.ActualWidth > 0)
            .Select(e => (e, Box: e.TransformToAncestor(notch).TransformBounds(new Rect(e.RenderSize)))).OrderBy(x => x.Box.Left).ToList();
        Assert.True(parts.Count >= 3, $"{parts.Count}");
        for (int i = 1; i < parts.Count; i++) Assert.True(parts[i].Box.Left >= parts[i - 1].Box.Right + 8, $"{what}: {parts[i - 1].Box} {parts[i].Box}");
        Assert.Equal(notch.Outline.Left + 15, parts[0].Box.Left, tolerance: 1);
        Assert.Equal(notch.Outline.Right - 15, parts[^1].Box.Right, tolerance: 1);

        notch.Say(null);
        LayOut(notch);
        AssertSize(NotchView.ClosedSize, notch);
        Assert.Equal(before, AssertNothingOverlaps(notch, "after"));
    });

    private static IEnumerable<FrameworkElement> Descendants(DependencyObject of)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(of); i++)
        {
            var child = VisualTreeHelper.GetChild(of, i);
            if (child is FrameworkElement e) yield return e;
            foreach (var further in Descendants(child)) yield return further;
        }
    }

    [Fact]
    public void Only_the_closed_notch_says_something() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.Say(MessageAbout("volume"));
        notch.GoTo(NotchMode.Open); // someone rests the mouse on it
        LayOut(notch);
        Assert.Null(notch.Saying);
        Assert.Equal(Visibility.Hidden, notch.MessageMark.Visibility);
        AssertSize(NotchView.OpenSize, notch);

        notch.Say(MessageAbout("volume"));
        Assert.Null(notch.Saying);
        notch.ShowBanner(News("Text"));
        notch.Say(MessageAbout("volume"));
        Assert.Equal((null, NotchMode.Banner), (notch.Saying, notch.Mode));

        notch.GoTo(NotchMode.Closed);
        LayOut(notch);
        AssertSize(NotchView.ClosedSize, notch);
    });

    [Fact]
    public void A_wide_closed_notch_does_not_get_narrower_for_a_message() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(-28.4), fahrenheit: false);
        notch.ShowInPill(Enum.GetValues<PillMark>());
        notch.ShowProcessor(100);
        notch.ShowUnread(3);
        LayOut(notch);
        double width = notch.Pill.Width;
        notch.Say(MessageAbout("volume"));
        notch.ShowTime(new DateTime(2026, 12, 30, 9, 42, 0)); // the marks change while nobody sees them
        LayOut(notch);
        Assert.Equal(Math.Max(310, width), notch.Outline.Width, tolerance: 0.5);
        notch.Say(null);
        LayOut(notch);
        Assert.Equal(width, notch.Outline.Width, tolerance: 0.5);
    });

    [Fact]
    public void The_bar_moves_from_step_to_step_but_starts_where_it_is() => wpf.Run(() =>
    {
        var notch = NewNotch();
        double Filled() => notch.MessageMark.Filled.Width / notch.MessageMark.Bar.Width;

        notch.Say(Message.Volume(0.6, false));
        notch.Motion.Step(1.0 / 60);
        Assert.Equal(0.6, Filled(), tolerance: 0.001);

        notch.Say(Message.Volume(0.8, false));
        notch.Motion.Step(1.0 / 60);
        Assert.InRange(Filled(), 0.601, 0.799);
        notch.Motion.Finish();
        Assert.Equal(0.8, Filled(), tolerance: 0.001);
    });

    [Fact]
    public void A_touchpad_does_not_race_through_the_months() => wpf.Run(() =>
    {
        var calendar = new CalendarView();
        calendar.Show(new DateTime(2026, 12, 30, 9, 41, 0));
        string Scroll(int delta)
        {
            calendar.Days.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.MouseWheelEvent });
            return calendar.MonthText.Text;
        }

        Assert.Equal("December 2026", Scroll(-30));
        Assert.Equal("December 2026", Scroll(-60));
        Assert.Equal("January 2027", Scroll(-30));
        Assert.Equal("November 2026", Scroll(240));
        calendar.Leave();
        Assert.Equal("December 2026", calendar.MonthText.Text);
    });

    [Fact]
    public void Nothing_moves_in_the_player_when_the_music_starts_or_ends() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var page = notch.MusicPage;
        notch.GoTo(NotchMode.Open);
        Rect[] Places()
        {
            LayOut(notch);
            return new FrameworkElement[] { notch.Cover, page.Position, page.ShuffleButton, page.PreviousButton, page.PlayButton, page.NextButton, page.RepeatButton }
                .Select(e => e.TransformToAncestor(notch).TransformBounds(new Rect(e.RenderSize))).ToArray();
        }

        var before = Places();
        Assert.Equal(CoverArt.Big, notch.Cover.Side, tolerance: 1);
        Assert.Equal(notch.Outline.Left + 20, before[0].Left, tolerance: 1);

        page.ShowTime(TimeSpan.Zero, TimeSpan.FromMinutes(3)); // as wide as it gets without an hour
        foreach (var track in new[] { Song, NowPlaying.Nothing })
        {
            notch.ShowTrack(track, inPill: true);
            foreach (var (was, now) in before.Zip(Places()))
            {
                Assert.Equal(was.Left, now.Left, tolerance: 4); // "--:--" isn't quite as wide as a time
                Assert.Equal(was.Top, now.Top, tolerance: 0.5);
            }
        }
    });

    [Fact]
    public void Without_music_the_player_says_so_and_only_play_is_left() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var page = notch.MusicPage;
        Button[] others = { page.PreviousButton, page.NextButton, page.ShuffleButton, page.RepeatButton };

        page.ShowTime(TimeSpan.FromSeconds(74), TimeSpan.FromSeconds(222));
        Assert.Equal(("Not playing", "", "--:--", "--:--", 0.0), (page.TitleText.Text, page.ArtistText.Text, page.PositionText.Text, page.LengthText.Text, page.Position.Value));
        Assert.False(page.PlayButton.IsEnabled); // no player has ever been used

        notch.ShowTrack(NowPlaying.Nothing, inPill: true, playOpens: true);
        Assert.True(page.PlayButton.IsEnabled);
        Assert.DoesNotContain(others, b => b.IsEnabled);
        Assert.False(page.Position.IsEnabled);

        notch.ShowTrack(Song with { CanShuffle = true, CanRepeat = true, CanSeek = true }, inPill: true);
        Assert.Equal(("Song", "Someone", "1:14", "3:42"), (page.TitleText.Text, page.ArtistText.Text, page.PositionText.Text, page.LengthText.Text));
        Assert.DoesNotContain(others.Append(page.PlayButton), b => !b.IsEnabled);
        Assert.True(page.Position.IsEnabled);
    });

    [Fact]
    public void A_player_that_does_not_say_what_it_plays_can_still_be_paused() => wpf.Run(() =>
    {
        var page = NewNotch().MusicPage;

        page.Show(new NowPlaying { App = "Player", Playing = true }, Brushes.White, playOpens: false);
        Assert.Equal("", page.TitleText.Text); // it has only just started
        page.Show(new NowPlaying { App = "Player", Playing = true, Unnamed = true }, Brushes.White, playOpens: false);
        Assert.Equal("Unknown title", page.TitleText.Text);
        Assert.True(page.NextButton.IsEnabled);

        page.Show(new NowPlaying { App = "Player" }, Brushes.White, playOpens: false);
        Assert.Equal("Not playing", page.TitleText.Text);
        Assert.True(page.PlayButton.IsEnabled); // it goes on with what it has
    });

    private DateTime _clock = new(2026, 12, 30, 9, 41, 0, DateTimeKind.Utc);

    private Countdown Timer(int minutes)
    {
        var timer = new Countdown(() => _clock);
        timer.Start(TimeSpan.FromMinutes(minutes));
        return timer;
    }

    [Fact]
    public void A_timer_takes_the_place_of_the_battery_until_people_have_seen_its_end() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBattery(82, pluggedIn: false);
        notch.ShowWeather(Weather(), fahrenheit: false);
        string Seen() { LayOut(notch); return string.Join(' ', AssertNothingOverlaps(notch, "")); }
        string without = Seen();
        Assert.Contains("BatteryMark", without);

        var timer = Timer(25);
        notch.ShowTimer(timer);
        Assert.Equal(without.Replace("BatteryMark ", "") + " TimerMark", Seen());
        Assert.Equal(("25:00", 1.0), (notch.TimerText.Text, notch.TimerRing.Part));

        _clock = _clock.AddMinutes(10);
        notch.ShowTimer(timer);
        Assert.Equal(("15:00", 0.6, 1.0), (notch.TimerText.Text, notch.TimerRing.Part, notch.TimerText.Opacity));
        timer.Pause();
        notch.ShowTimer(timer);
        Assert.True(notch.TimerText.Opacity < 0.7);
        timer.Resume();

        // The battery is the more urgent news, but the timer stays
        notch.ShowBattery(8, pluggedIn: false);
        notch.ShowTimer(timer);
        Assert.Contains("BatteryMark", Seen());
        Assert.Contains("TimerMark", Seen());
        notch.ShowBattery(82, pluggedIn: false);

        _clock = _clock.AddMinutes(20);
        notch.ShowTimer(timer);
        Assert.Contains("TimerMark", Seen());
        Assert.Equal(("0:00", 0.0), (notch.TimerText.Text, notch.TimerRing.Part));
        timer.Stop();
        notch.ShowTimer(timer);
        Assert.Equal(without, Seen());
    });

    private static void Click(System.Windows.Controls.Primitives.ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

    [Fact]
    public void The_timer_is_set_and_used_in_the_calendar() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var (page, timer, used) = (notch.CalendarPage, new Countdown(() => _clock), 0);
        page.TimerUsed += () => used++;
        page.Show(new DateTime(2026, 12, 30, 9, 41, 0));
        page.TimerMinutes = 25;
        notch.ShowTimer(timer);
        notch.SelectTab(NotchTab.Calendar);
        notch.GoTo(NotchMode.Open);

        string View() { LayOut(notch); return string.Join(' ', new FrameworkElement[] { page.Today, page.Setting, page.Timer }.Where(v => v.IsVisible || v.Visibility == Visibility.Visible).Select(v => v.Name)); }
        List<Button> Buttons(FrameworkElement of) => Descendants(of).OfType<Button>().ToList();
        Assert.Equal("Today", View());

        Click(page.TimerButton);
        Assert.Equal("Setting", View());
        var setting = Buttons(page.Setting); // shorter, longer, start, cancel
        Click(setting[1]);
        Assert.Equal("30:00", page.LengthText.Text);
        Assert.DoesNotContain(page.Lengths.Children.Cast<RadioButton>(), l => l.IsChecked == true);
        Click(setting[0]); Click(setting[0]);
        Assert.Equal("20:00", page.LengthText.Text);
        page.Setting.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, 120) { RoutedEvent = UIElement.MouseWheelEvent });
        Assert.Equal("25:00", page.LengthText.Text);
        Assert.Equal("25 min", page.Lengths.Children.Cast<RadioButton>().Single(l => l.IsChecked == true).Content);
        Click(setting[3]);
        Assert.Equal(("Today", 0), (View(), used));

        Click(page.TimerButton);
        View();
        notch.GoTo(NotchMode.Closed); // nobody wants to find it like that the next time
        notch.GoTo(NotchMode.Open);
        Assert.Equal("Today", View());

        Click(page.TimerButton);
        View();
        Click(Buttons(page.Setting)[2]);
        Assert.Equal(("Timer", 1, true, "25:00"), (View(), used, timer.Running, page.LeftText.Text));
        Assert.Equal("Ends at " + Formatting.Clock(timer.End, System.Globalization.CultureInfo.CurrentCulture), page.EndText.Text);
        Click(page.PauseButton);
        Assert.Equal((true, "Resume", "Paused"), (timer.Paused, page.PauseButton.Content, page.EndText.Text));
        Click(page.PauseButton);
        Assert.Equal((true, "Pause"), (timer.Running, page.PauseButton.Content));
        Click(Buttons(page.Timer)[1]);
        Assert.Equal("30:00", page.LeftText.Text);

        _clock = _clock.AddMinutes(31);
        notch.ShowTimer(timer);
        Assert.Equal(("0:00", "Time is up", "Again", "Done"), (page.LeftText.Text, page.TimerText.Text, page.PauseButton.Content, page.StopButton.Content));
        Click(page.PauseButton);
        Assert.Equal(("25:00", true), (page.LeftText.Text, timer.Running));
        Click(page.StopButton);
        Assert.Equal(("Today", false, 6), (View(), timer.On, used));
    });

    [Fact]
    public void Whatever_the_calendar_shows_fits_beside_the_month() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var page = notch.CalendarPage;
        notch.SelectTab(NotchTab.Calendar);
        notch.GoTo(NotchMode.Open);
        void Check(string what, FrameworkElement view)
        {
            LayOut(notch);
            var month = page.Month.TransformToAncestor(page).TransformBounds(new Rect(page.Month.RenderSize));
            foreach (var e in Descendants(view).Where(e => e is TextBlock or Button or RadioButton && e.ActualWidth > 0))
            {
                var box = e.TransformToAncestor(page).TransformBounds(new Rect(e.RenderSize));
                Assert.True(box.Right <= month.Left - 6 && box.Bottom <= page.ActualHeight + 1 && box.Top >= -1, $"{what}: {e} at {box}, the month begins at {month.Left}");
                if (e is TextBlock t) { t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Assert.True(t.DesiredSize.Width <= t.ActualWidth + t.Margin.Left + t.Margin.Right + 0.6, $"{what}: “{t.Text}” is cut off"); }
            }
        }

        // The longest names there are
        page.Show(new DateTime(2026, 9, 30, 22, 48, 0));
        Check("Wednesday, September 30", page.Today);
        Click(page.TimerButton);
        foreach (int minutes in new[] { 1, 25, 300 }) { page.TimerMinutes = minutes; Check($"{minutes} minutes", page.Setting); }
        var timer = Timer(300);
        for (int i = 0; i < 80; i++) timer.Add(TimeSpan.FromMinutes(5));
        notch.ShowTimer(timer);
        Check("a long timer", page.Timer);
        timer.Pause();
        notch.ShowTimer(timer);
        Check("a paused timer", page.Timer);
    });

    [Fact]
    public void A_switch_asks_and_waits_for_the_answer() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var page = notch.ControlsPage;
        var asked = new List<(string, bool)>();
        page.WifiSwitched += on => asked.Add(("Wi-Fi", on));
        page.BluetoothSwitched += on => asked.Add(("Bluetooth", on));
        page.KeepAwakeSwitched += on => asked.Add(("Keep awake", on));
        page.BatterySaverSwitched += on => asked.Add(("Battery saver", on));
        notch.ShowControls(new SwitchState(true, "Home"), SwitchState.Of(false), SwitchState.Of(true), SwitchState.Of(false));

        // The way a screen reader does it
        foreach (var tile in page.Tiles) ((IToggleProvider)new ToggleButtonAutomationPeer(tile)).Toggle();

        Assert.Equal(new[] { ("Wi-Fi", false), ("Bluetooth", true), ("Keep awake", false), ("Battery saver", true) }, asked);
        Assert.Equal(new bool?[] { true, false, true, false }, page.Tiles.Select(t => t.IsChecked));
        Assert.Equal("Home", AutomationProperties.GetHelpText(page.Wifi));

        notch.ShowControls(SwitchState.Of(null), SwitchState.Of(null), SwitchState.Of(false), SwitchState.Of(null));
        Assert.Equal(new[] { false, false, true, false }, page.Tiles.Select(t => t.IsEnabled));
    });

    [Fact]
    public void How_long_the_PC_stays_awake_is_chosen_on_the_tile() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var page = notch.ControlsPage;
        notch.SelectTab(NotchTab.Controls);
        notch.GoTo(NotchMode.Open);
        int clicks = 0;
        page.AwakeLengthClicked += () => clicks++;
        void Show(SwitchState state) { notch.ShowControls(SwitchState.Of(null), SwitchState.Of(null), state, SwitchState.Of(null)); LayOut(notch); }

        Show(SwitchState.KeepAwake(false, null, 60));
        Assert.Equal(Visibility.Collapsed, page.AwakeLength.Visibility); // nothing to choose while it is off
        foreach (int minutes in KeepAwake.Lengths)
        {
            Show(SwitchState.KeepAwake(true, minutes > 0 ? new DateTime(2026, 12, 30, 22, 48, 0) : null, minutes));
            Assert.Equal(minutes switch { 0 => "∞", 30 => "30 min", 60 => "1 h", _ => "2 h" }, page.AwakeLengthText.Text);
            var (tile, chip) = (page.KeepAwake.TransformToAncestor(page).TransformBounds(new Rect(page.KeepAwake.RenderSize)), page.AwakeLength.TransformToAncestor(page).TransformBounds(new Rect(page.AwakeLength.RenderSize)));
            Assert.Equal(14, tile.Right - chip.Right, tolerance: 1);
            Assert.Equal(26, chip.Height, tolerance: 1);
            Assert.Equal(tile.Top + tile.Height / 2, chip.Top + chip.Height / 2, tolerance: 1);
            Assert.True(chip.Left >= tile.Right - page.KeepAwake.End, $"{minutes}: the words of the tile run under it");
        }
        Click(page.AwakeLength);
        Assert.Equal(1, clicks);
    });

    private static readonly Connection
        Home = Connection.Of(new WifiNetwork("Home", 4, true, true, "Home")),
        Studio = Connection.Of(new WifiNetwork("Studio", 3, true, false, "Studio")),
        Upstairs = Connection.Of(new WifiNetwork("Upstairs", 2, true, false, "")),
        Buds = Connection.Of(new PairedDevice("1", "Buds", DeviceKind.Headphones, true, 80));

    private static NotchView Controls()
    {
        var notch = NewNotch();
        notch.ShowControls(new SwitchState(true, "Home"), new SwitchState(true, "Buds"), SwitchState.Of(false), SwitchState.Of(false));
        notch.SelectTab(NotchTab.Controls);
        notch.GoTo(NotchMode.Open);
        LayOut(notch);
        return notch;
    }

    [Fact]
    public void An_arrow_opens_the_list_and_another_one_leads_back() => wpf.Run(() =>
    {
        var notch = Controls();
        var page = notch.ControlsPage;
        int changes = 0;
        notch.Changed += () => changes++;
        (bool, bool) Seen() { LayOut(notch); return (page.Switches.Visibility == Visibility.Visible && page.Switches.IsHitTestVisible, page.Connections.Visibility == Visibility.Visible && page.Connections.IsHitTestVisible); }
        Button Back() => (Button)((Grid)((Grid)page.Connections.Content).Children[0]).Children[0];
        Assert.Equal((true, false), Seen());

        Click(page.WifiList);
        Assert.Equal((ConnectionList.Wifi, 1), (notch.List, changes));
        Assert.Equal((false, true), Seen());
        Click(Back());
        Assert.Equal((null, 2), (notch.List, changes));
        Assert.Equal((true, false), Seen());

        Click(page.BluetoothList);
        Assert.Equal(ConnectionList.Bluetooth, notch.List);
        Click((RadioButton)notch.ButtonOf(NotchTab.Controls)); // the tab that is open already
        Assert.Equal((true, false), Seen());

        // Whoever comes back finds the switches
        Click(page.WifiList);
        notch.SelectTab(NotchTab.System);
        notch.SelectTab(NotchTab.Controls);
        Assert.Equal((null, (true, false)), (notch.List, Seen()));
        Click(page.WifiList);
        notch.GoTo(NotchMode.Closed);
        notch.GoTo(NotchMode.Open);
        Assert.Equal((null, (true, false)), (notch.List, Seen()));
    });

    [Fact]
    public void There_is_only_a_list_while_the_switch_is_on() => wpf.Run(() =>
    {
        var notch = Controls();
        var page = notch.ControlsPage;
        void Check(bool? on, bool expected)
        {
            notch.ShowControls(new SwitchState(on, "Something with a really very long name"), new SwitchState(on, "x"), SwitchState.Of(false), SwitchState.Of(false));
            LayOut(notch);
            foreach (var (tile, list) in new[] { (page.Wifi, page.WifiList), (page.Bluetooth, page.BluetoothList) })
            {
                Assert.Equal(expected, list.Visibility == Visibility.Visible);
                if (!expected) continue;
                var (outer, inner) = (tile.TransformToAncestor(page).TransformBounds(new Rect(tile.RenderSize)), list.TransformToAncestor(page).TransformBounds(new Rect(list.RenderSize)));
                Assert.Equal((outer.Right, outer.Top, outer.Bottom), (inner.Right, inner.Top, inner.Bottom));
                Assert.True(tile.End >= inner.Width - 6, "the words of the tile run under the arrow");
            }
        }
        Check(true, true);
        Check(false, false);
        Check(null, false);
        Check(true, true);
    });

    private static List<Button> Rows(NotchView notch)
    {
        LayOut(notch);
        var list = notch.ControlsPage.Connections.List;
        return Enumerable.Range(0, list.Items.Count).Select(i => (Button)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(i), 0)).ToList();
    }

    [Fact]
    public void A_list_keeps_its_order_while_things_change() => wpf.Run(() =>
    {
        var notch = Controls();
        var page = notch.ControlsPage.Connections;
        notch.ShowList(ConnectionList.Wifi);
        string Names() => string.Join(' ', Rows(notch).Select(r => ((ConnectionsView.Row)r.DataContext).It.Name));
        page.Show(new[] { Home, Studio });
        var before = Rows(notch);

        // Connected to the other one, and one more in range that would belong in between
        page.Show(new[] { Studio with { On = true, State = "Connected", Action = "" }, Upstairs, Home with { On = false, State = "", Action = "Connect" } });
        Assert.Equal("Home Studio Upstairs", Names());
        Assert.Equal(before, Rows(notch).Take(2)); // not new ones, or the mouse would lose them
        Assert.Equal("3 networks", page.CountText.Text);
        Assert.Equal(new[] { "Home", "Studio, Connected", "Upstairs, Needs a password" }, Rows(notch).Select(AutomationProperties.GetName));

        page.Show(new[] { Upstairs });
        Assert.Equal(("Upstairs", "1 network"), (Names(), page.CountText.Text));

        // The other list doesn't start with the content of this one
        notch.ShowList(null);
        notch.ShowList(ConnectionList.Bluetooth);
        Assert.Equal(("", ""), (Names(), page.CountText.Text));
        page.Show(new[] { Buds });
        Assert.Equal(("Buds", "1 device"), (Names(), page.CountText.Text));
    });

    [Fact]
    public void Only_a_row_that_does_something_can_be_clicked() => wpf.Run(() =>
    {
        var notch = Controls();
        var page = notch.ControlsPage.Connections;
        var chosen = new List<Connection>();
        page.Chosen += chosen.Add;
        notch.ShowList(ConnectionList.Wifi);
        page.Show(new[] { Home, Studio, Upstairs });
        Assert.Equal(new[] { false, true, true }, Rows(notch).Select(r => r.IsEnabled));
        Click(Rows(notch)[1]);
        page.Show(new[] { Home, Studio with { State = "Connecting…", Action = "" }, Upstairs });
        Assert.Equal(new[] { false, false, true }, Rows(notch).Select(r => r.IsEnabled));
        Click(Rows(notch)[2]);
        Assert.Equal(new[] { Studio, Upstairs }, chosen);
    });

    [Fact]
    public void An_empty_list_says_why() => wpf.Run(() =>
    {
        var notch = Controls();
        var page = notch.ControlsPage.Connections;
        (string, bool)? Said() => page.None.Visibility == Visibility.Visible ? (page.NoneTitle.Text, page.AccessButton.Visibility == Visibility.Visible) : null;
        notch.ShowList(ConnectionList.Wifi);
        Assert.Null(Said()); // Windows hasn't answered yet
        page.Show(null);
        Assert.Equal(("NotchWin can't see the networks", true), Said());
        page.Show(Array.Empty<Connection>(), looking: true);
        Assert.Equal(("Looking for networks", false), Said());
        page.Show(Array.Empty<Connection>());
        Assert.Equal(("No networks in range", false), Said());
        page.Show(new[] { Home });
        Assert.Null(Said());
        notch.ShowList(ConnectionList.Bluetooth);
        page.Show(Array.Empty<Connection>());
        Assert.Equal(("No paired devices", false), Said());

        // It has room for all of it
        notch.ShowList(ConnectionList.Wifi);
        page.Show(null);
        LayOut(notch);
        var (inside, whole) = (page.None.TransformToAncestor(page).TransformBounds(new Rect(page.None.RenderSize)), new Rect(page.RenderSize));
        Assert.True(whole.Contains(inside), $"{inside} in {whole}");
    });

    [Fact]
    public void A_switch_lights_up_softly_where_it_can_be_seen() => wpf.Run(() =>
    {
        var notch = NewNotch();
        void Wifi(bool on) => notch.ShowControls(SwitchState.Of(on), SwitchState.Of(false), SwitchState.Of(false), SwitchState.Of(false));

        Wifi(true);
        Assert.Equal(1, notch.ControlsPage.Wifi.Lit); // the notch is closed

        notch.SelectTab(NotchTab.Controls);
        notch.GoTo(NotchMode.Open);
        LayOut(notch);
        Wifi(false);
        notch.Motion.Step(1.0 / 60);
        Assert.InRange(notch.ControlsPage.Wifi.Lit, 0.5, 0.999);
        notch.Motion.Finish();
        Assert.Equal(0, notch.ControlsPage.Wifi.Lit);
    });

    [Theory]
    [InlineData(80, false, false, 0xFFFFFF)]
    [InlineData(80, true, false, 0x32D74B)] // where many laptops stop charging
    [InlineData(100, true, false, 0x32D74B)]
    [InlineData(10, true, false, 0x32D74B)]
    [InlineData(80, true, true, 0x32D74B)]
    [InlineData(10, false, false, 0xFF453A)]
    [InlineData(80, false, true, 0xFFD60A)]
    [InlineData(10, false, true, 0xFFD60A)]
    public void The_battery_has_the_color_of_how_it_is_doing(int percent, bool pluggedIn, bool saver, int expected) => wpf.Run(() =>
    {
        var battery = new BatteryIcon();
        battery.Show(percent, pluggedIn, saver);
        battery.Measure(new Size(26, 12));
        battery.Arrange(new Rect(0, 0, 26, 12));
        var picture = new RenderTargetBitmap(26, 12, 96, 96, PixelFormats.Pbgra32);
        picture.Render(battery);
        int ColorAt(int x)
        {
            var pixel = new byte[4];
            picture.CopyPixels(new Int32Rect(x, 6, 1, 1), pixel, 4, 0);
            return pixel[2] << 16 | pixel[1] << 8 | pixel[0];
        }

        Assert.Equal(expected, ColorAt(3)); // inside, at the left end
        Assert.Equal(pluggedIn ? 0xFFFFFF : percent == 80 ? expected : 0, ColorAt(12)); // the bolt is in the middle
    });

    [Fact]
    public void The_charger_makes_the_battery_green_in_the_system_tab_too() => wpf.Run(() =>
    {
        var page = new SystemView();
        Tone Meter(bool pluggedIn, byte percent, bool saver = false)
        {
            var s = new SystemStats();
            s.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { ACLineStatus = (byte)(pluggedIn ? 1 : 0), BatteryFlag = 1, BatteryLifePercent = percent, BatteryLifeTime = uint.MaxValue });
            page.Show(s, saver);
            return page.BatteryMeter.Color;
        }
        Assert.Equal((Tone.Green, Tone.Green, Tone.Green), (Meter(true, 79), Meter(true, 12), Meter(true, 79, saver: true)));
        Assert.Equal((Tone.Green, Tone.Alert, Tone.Yellow), (Meter(false, 79), Meter(false, 12), Meter(false, 79, saver: true)));
    });

    [Fact]
    public void An_almost_empty_battery_takes_the_place_of_the_music() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowTrack(Song, inPill: true);
        notch.ShowBattery(80, pluggedIn: false);
        Assert.True(notch.PillShowsMusic);

        notch.ShowBattery(BatteryIcon.LowPercent, pluggedIn: false);
        Assert.False(notch.PillShowsMusic);

        notch.ShowBattery(BatteryIcon.LowPercent, pluggedIn: true);
        Assert.True(notch.PillShowsMusic);

        // Someone who doesn't want to see the battery there keeps the music
        notch.ShowInPill(new[] { PillMark.Clock });
        notch.ShowBattery(BatteryIcon.LowPercent, pluggedIn: false);
        Assert.True(notch.PillShowsMusic);
    });

    [Fact]
    public void A_new_notification_replaces_the_pill_and_goes_away() => wpf.Run(() =>
    {
        var notch = NewNotch();
        notch.ShowBanner(News("Text"));
        LayOut(notch);
        Assert.Equal((NotchMode.Banner, Visibility.Visible), (notch.Mode, notch.Banner.Visibility));
        Assert.Equal(Visibility.Hidden, notch.ClockMark.Visibility);

        notch.GoTo(NotchMode.Closed);
        LayOut(notch);
        Assert.Equal((Visibility.Hidden, Visibility.Visible), (notch.Banner.Visibility, notch.ClockMark.Visibility));
    });

    [Fact]
    public void Another_tab_in_the_closed_notch_does_not_move_anything() => wpf.Run(() =>
    {
        var notch = NewNotch();
        var before = notch.Outline;

        notch.SelectTab(NotchTab.Weather);
        notch.Motion.Step(1.0 / 60);

        Assert.Equal(before, notch.Outline);
        Assert.Equal(Visibility.Hidden, notch.WeatherPage.Visibility);
    });

    [Theory]
    [InlineData("Photo.jpg", "Photo.jpg")]
    [InlineData("A really long name of a document.docx", ".docx")]
    [InlineData("WWWWWWWWWWWWWWWWWWWWWWWW", "W")]
    [InlineData("archive.with-a-very-long-extension-for-some-reason", "reason")]
    public void Long_file_names_keep_their_end(string name, string end)
    {
        var s = ShelfItem.Shorten(name, 71);

        Assert.EndsWith(end, s);
        Assert.StartsWith(name[..1], s);
        Assert.True(s == name || s.Contains('…'));
        var text = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Regular, 11, Brushes.White, 1);
        Assert.True(text.Width <= 80, $"{s}: {text.Width}");
    }

    [Theory]
    [InlineData(@"C:\Users\Me\Photo.jpg", "Photo.jpg")]
    [InlineData(@"C:\Users\Me\Folder\", "Folder")]
    [InlineData(@"D:\", @"D:\")]
    public void Drives_and_folders_have_a_name_on_the_shelf(string path, string expected) => Assert.Equal(expected, new ShelfItem(path).Name);

    [Fact]
    public void The_same_file_is_kept_only_once() => wpf.Run(() =>
    {
        var files = new FilesView();
        files.Add(new[] { @"C:\Missing\a.txt", @"c:\missing\A.TXT", @"C:\Missing\b.txt" });

        Assert.Equal(2, files.Items.Count);
    });

    [Theory]
    [InlineData(true, true, 50, null, "Charging")]
    [InlineData(true, false, 80, null, "Plugged in")]
    [InlineData(true, false, 100, null, "Fully charged")]
    [InlineData(false, false, 50, 320, "5 h 20 min left")]
    [InlineData(false, false, 50, 158, "2 h 40 min left")]
    [InlineData(false, false, 50, 178, "3 h left")]
    [InlineData(false, false, 20, 59, "59 min left")]
    [InlineData(false, false, 10, 9, "9 min left")]
    [InlineData(false, false, 1, 0, "On battery")]
    [InlineData(false, false, 50, null, "On battery")]
    public void The_battery_says_how_it_is_doing(bool pluggedIn, bool charging, int percent, int? minutes, string expected) =>
        Assert.Equal(expected, SystemView.Describe(pluggedIn, charging, percent, minutes is { } m ? TimeSpan.FromMinutes(m) : null));

    [Theory]
    [InlineData(0, "low")]
    [InlineData(2.4, "low")]
    [InlineData(2.6, "moderate")] // shown as 3
    [InlineData(7.6, "very high")]
    [InlineData(12, "extreme")]
    public void The_uv_level_goes_with_the_number_that_is_shown(double uv, string expected) => Assert.Equal(expected, WeatherView.UvLevel(uv));

    [Theory]
    [InlineData(-40)]
    [InlineData(-15)]
    [InlineData(7.5)]
    [InlineData(50)]
    public void Every_temperature_has_a_color(double celsius) => Assert.NotEqual(default, TemperatureCurve.ColorOf(celsius));
}
