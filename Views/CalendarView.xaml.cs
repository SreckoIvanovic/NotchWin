using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NotchWin.Views;

internal sealed partial class CalendarView : UserControl
{
    private const int LongestTimer = 300; // minutes
    private static readonly TimeSpan More = TimeSpan.FromMinutes(5);
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private DateTime _now;
    private int _monthsAway, _timerMinutes = 25;
    private double _monthWheel, _timerWheel;
    private Countdown _timer = new();
    private bool _setting;

    public CalendarView() => InitializeComponent();

    /// <summary>People have started the timer, or done something else with it.</summary>
    public event Action? TimerUsed;

    /// <summary>How long the next timer is going to be, in minutes.</summary>
    public int TimerMinutes
    {
        get => _timerMinutes;
        set
        {
            _timerMinutes = Math.Clamp(value, 1, LongestTimer);
            LengthText.Text = Formatting.Duration(TimeSpan.FromMinutes(_timerMinutes));
            foreach (RadioButton length in Lengths.Children) length.IsChecked = MinutesOf(length) == _timerMinutes;
        }
    }

    public void Show(DateTime now)
    {
        _now = now;
        var culture = CultureInfo.CurrentCulture;
        ClockText.Text = Formatting.Clock(now, culture);
        WeekdayText.Text = now.ToString("dddd", En);
        DateText.Text = now.ToString("MMMM d", En);
        ShowMonth();
    }

    /// <param name="timer">The buttons are for this one from now on.</param>
    public void ShowTimer(Countdown timer)
    {
        _timer = timer;
        if (timer.On) _setting = false;
        Show(Today, !timer.On && !_setting);
        Show(Setting, _setting);
        Show(Timer, timer.On);
        if (!timer.On) return;
        LeftText.Text = timer.Text;
        TimerText.Text = timer.Over ? "Time is up" : "Timer";
        EndText.Text = timer.Paused ? "Paused" : (timer.Over ? "Ended at " : "Ends at ") + Formatting.Clock(timer.End, CultureInfo.CurrentCulture);
        PauseButton.Content = timer.Over ? "Again" : timer.Paused ? "Resume" : "Pause";
        StopButton.Content = timer.Over ? "Done" : "Stop";
    }

    private static void Show(UIElement e, bool visible) => e.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The next time somebody opens it, it is as they know it.</summary>
    public void Leave()
    {
        BackToToday();
        SetTimer(false);
    }

    // ---- The timer ----

    private void SetTimer(bool setting)
    {
        _setting = setting;
        TimerMinutes = _timerMinutes;
        ShowTimer(_timer);
    }

    /// <summary>The next time that is longer or shorter: at first every minute, then every five and from an hour on every quarter.</summary>
    internal static int Further(int minutes, int steps)
    {
        for (; steps > 0; steps--)
        {
            int step = minutes < 10 ? 1 : minutes < 60 ? 5 : 15;
            minutes = (minutes / step + 1) * step;
        }
        for (; steps < 0 && minutes > 1; steps++)
        {
            int step = minutes <= 10 ? 1 : minutes <= 60 ? 5 : 15;
            minutes = (minutes - 1) / step * step;
        }
        return Math.Clamp(minutes, 1, LongestTimer);
    }

    private static int MinutesOf(object length) => int.Parse((string)((FrameworkElement)length).Tag, CultureInfo.InvariantCulture);

    private void SetTimer_Click(object sender, RoutedEventArgs e) => SetTimer(true);
    private void Cancel_Click(object sender, RoutedEventArgs e) => SetTimer(false);
    private void Shorter_Click(object sender, RoutedEventArgs e) => TimerMinutes = Further(TimerMinutes, -1);
    private void Longer_Click(object sender, RoutedEventArgs e) => TimerMinutes = Further(TimerMinutes, 1);
    private void Length_Click(object sender, RoutedEventArgs e) => TimerMinutes = MinutesOf(sender);

    private void Setting_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        if (Steps(ref _timerWheel, e.Delta) is var steps && steps != 0) TimerMinutes = Further(TimerMinutes, steps);
    }

    private void Start_Click(object sender, RoutedEventArgs e) => Use(() => _timer.Start(TimeSpan.FromMinutes(TimerMinutes)));
    private void More_Click(object sender, RoutedEventArgs e) => Use(() => _timer.Add(More));
    private void Stop_Click(object sender, RoutedEventArgs e) => Use(_timer.Stop);
    private void Pause_Click(object sender, RoutedEventArgs e) => Use(_timer.Over ? _timer.Again : _timer.Paused ? _timer.Resume : _timer.Pause);

    private void Use(Action how)
    {
        how();
        ShowTimer(_timer);
        TimerUsed?.Invoke();
    }

    // ---- The month ----

    private void ShowMonth()
    {
        var month = new DateTime(_now.Year, _now.Month, 1).AddMonths(_monthsAway);
        MonthText.Text = month.ToString("MMMM yyyy", En);
        Days.Show(month, _now.Date, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
    }

    private void BackToToday()
    {
        _monthsAway = 0;
        if (_now != default) ShowMonth();
    }

    private void Turn(int months)
    {
        _monthsAway = Math.Clamp(_monthsAway + months, -1200, 1200);
        ShowMonth();
    }

    private void Today_Click(object sender, RoutedEventArgs e) => BackToToday();
    private void Earlier_Click(object sender, RoutedEventArgs e) => Turn(-1);
    private void Later_Click(object sender, RoutedEventArgs e) => Turn(1);

    private void Month_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        if (Steps(ref _monthWheel, e.Delta) is var steps && steps != 0) Turn(-steps);
    }

    /// <summary>Whole steps of the wheel. Touchpads send many small ones.</summary>
    private static int Steps(ref double wheel, int delta)
    {
        wheel += delta / 120.0;
        int steps = (int)wheel;
        wheel -= steps;
        return steps;
    }
}
