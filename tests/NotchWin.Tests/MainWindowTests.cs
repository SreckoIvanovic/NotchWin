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
    [Fact]
    public void The_timer_that_people_start_is_the_one_in_the_closed_notch() => wpf.Run(() =>
    {
        var notch = new MainWindow(new Settings { AutoStart = false, TimerMinutes = 10 }).Notch;
        var page = notch.CalendarPage;
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        Click(page.TimerButton);
        Click(page.StartButton);
        Assert.Equal((NotchMode.Closed, "10:00", "10:00"), (notch.Mode, page.LeftText.Text, notch.TimerText.Text));
        Click(page.StopButton);
        Assert.Equal(Visibility.Visible, page.Today.Visibility);
    });
}
