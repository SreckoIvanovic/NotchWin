using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NotchWin.Views;

internal sealed partial class CalendarView : UserControl
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private DateTime _now;
    private int _monthsAway;
    private double _wheel;

    public CalendarView() => InitializeComponent();

    public void Show(DateTime now)
    {
        _now = now;
        var culture = CultureInfo.CurrentCulture;
        ClockText.Text = Formatting.Clock(now, culture);
        WeekdayText.Text = now.ToString("dddd", En);
        DateText.Text = now.ToString("MMMM d", En);
        ShowMonth();
    }

    private void ShowMonth()
    {
        var month = new DateTime(_now.Year, _now.Month, 1).AddMonths(_monthsAway);
        MonthText.Text = month.ToString("MMMM yyyy", En);
        Days.Show(month, _now.Date, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
    }

    public void BackToToday()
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
        _wheel += e.Delta / 120.0; // touchpads send many small steps
        int steps = (int)_wheel;
        if (steps == 0) return;
        _wheel -= steps;
        Turn(-steps);
    }
}
