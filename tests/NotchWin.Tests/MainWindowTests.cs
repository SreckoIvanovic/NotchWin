using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Tests;

/// <summary>What the window and the notch only do together. The window itself is never shown.</summary>
[Collection(WpfThread.Name)]
public class MainWindowTests(WpfThread wpf)
{
    private static MainWindow Window(Settings? settings = null) => new(settings ?? new Settings { AutoStart = false, TimerMinutes = 10 });

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [Fact]
    public void The_timer_that_people_start_is_the_one_in_the_closed_notch() => wpf.Run(() =>
    {
        var notch = Window().Notch;
        var page = notch.CalendarPage;

        Click(page.TimerButton);
        Click(page.StartButton);
        Assert.Equal((NotchMode.Closed, "10:00", "10:00"), (notch.Mode, page.LeftText.Text, notch.TimerText.Text));
        Click(page.StopButton);
        Assert.Equal(Visibility.Visible, page.Today.Visibility);
    });

    [Fact]
    public void Hiding_the_calendar_waits_for_its_timer() => wpf.Run(() =>
    {
        var settings = new Settings { AutoStart = false };
        var window = Window(settings);
        var notch = window.Notch;
        Click(notch.CalendarPage.StartButton);

        settings.HiddenTabs = [nameof(NotchTab.Files), nameof(NotchTab.Calendar)];
        window.ShowSettings();
        Assert.Equal((false, true), (notch.Has(NotchTab.Files), notch.Has(NotchTab.Calendar))); // or nobody could stop it
        notch.SelectTab(NotchTab.Calendar);
        Click(notch.CalendarPage.StopButton);
        Assert.Equal((false, NotchTab.Music), (notch.Has(NotchTab.Calendar), notch.Tab));
    });

    /// <summary>The mouse, and what the notch does while time goes by.</summary>
    private sealed class Hand
    {
        private readonly MainWindow _window = Window();
        private readonly DateTime _start = DateTime.UtcNow;
        private double _seconds;
        private Point _place;

        public Hand(double fromTop) => MoveTo(new Point(_window.Notch.Width / 2, fromTop));

        public MainWindow Window => _window;

        public void MoveTo(Point p)
        {
            _place = p;
            Wait(0.05);
        }

        public void MoveBy(double x) => MoveTo(_place + new Vector(x, 0));

        public void Wait(double seconds)
        {
            for (double end = _seconds + seconds; _seconds < end; _seconds += 0.05)
            {
                _window.Notch.Motion.Finish();
                _window.FollowPointer(_place, pressed: false, _start.AddSeconds(_seconds));
            }
        }
    }

    private static NotifItem News => new(1, "Mail", "Sofia Lindqvist", "The slides are ready", DateTime.Now, null);

    [Fact]
    public void A_banner_that_comes_down_onto_a_mouse_nobody_moves_goes_again() => wpf.Run(() =>
    {
        var hand = new Hand(fromTop: 50);
        var notch = hand.Window.Notch;
        hand.Window.ShowBanner(News, NotchTab.Calendar, TimeSpan.FromSeconds(5));
        hand.Wait(4);
        Assert.Equal(NotchMode.Banner, notch.Mode);
        hand.Wait(1.5);
        Assert.Equal(NotchMode.Closed, notch.Mode);

        hand.Window.ShowBanner(News, NotchTab.Calendar, TimeSpan.FromSeconds(20));
        hand.MoveBy(10);
        hand.Wait(1.2);
        Assert.Equal((NotchMode.Open, NotchTab.Calendar), (notch.Mode, notch.Tab));
    });

    [Fact]
    public void A_message_that_comes_down_onto_a_mouse_nobody_moves_does_not_open_the_notch() => wpf.Run(() =>
    {
        var hand = new Hand(fromTop: 36); // just under the closed notch, where only the message reaches
        var notch = hand.Window.Notch;
        hand.Window.Say(Message.Volume(0.4, muted: false));
        hand.Wait(1);
        Assert.Equal(NotchMode.Closed, notch.Mode);
        hand.MoveBy(10);
        hand.Wait(0.5);
        Assert.Equal(NotchMode.Open, notch.Mode);

        // On its way into the notch, on the other hand, it may stop for a message
        hand = new Hand(fromTop: 100);
        hand.MoveTo(new Point(hand.Window.Notch.Width / 2, 20));
        hand.Window.Say(Message.Volume(0.4, muted: false));
        hand.Wait(0.5);
        Assert.Equal(NotchMode.Open, hand.Window.Notch.Mode);
    });
}
