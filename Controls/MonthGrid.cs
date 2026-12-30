using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>The days of one month under the first letters of the weekdays.</summary>
internal sealed class MonthGrid : FrameworkElement
{
    private DateTime _month, _today;
    private DayOfWeek _firstDay;

    public void Show(DateTime month, DateTime today, DayOfWeek firstDay)
    {
        if ((month, today, firstDay) == (_month, _today, _firstDay)) return;
        (_month, _today, _firstDay) = (month, today, firstDay);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_month == default) return;
        double w = ActualWidth / 7, h = ActualHeight / 7;
        var colors = Palette.Of(this);
        void Put(string text, int column, int row, Tone tone, Typeface face)
        {
            var t = Ink.Write(text, face, 11.5, colors[tone], this);
            dc.DrawText(t, new Point(column * w + (w - t.Width) / 2, row * h + (h - t.Height) / 2));
        }

        for (int i = 0; i < 7; i++)
        {
            var name = CultureInfo.InvariantCulture.DateTimeFormat.GetDayName((DayOfWeek)(((int)_firstDay + i) % 7));
            Put(name[..1], i, 0, Tone.Faint, Ink.SemiBold);
        }

        var first = new DateTime(_month.Year, _month.Month, 1);
        int offset = Formatting.WeekOffset(first, _firstDay);
        for (int d = 0; d < DateTime.DaysInMonth(first.Year, first.Month); d++)
        {
            var date = first.AddDays(d);
            int column = (offset + d) % 7, row = 1 + (offset + d) / 7;
            bool today = date == _today.Date;
            if (today) dc.DrawEllipse(colors[Tone.Ink], null, new Point((column + 0.5) * w, (row + 0.5) * h), h / 2 + 0.5, h / 2 + 0.5);
            bool weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            Put(date.Day.ToString(CultureInfo.InvariantCulture), column, row, today ? Tone.OnInk : weekend ? Tone.Weekend : Tone.Ink, today ? Ink.SemiBold : Ink.Regular);
        }
    }
}
