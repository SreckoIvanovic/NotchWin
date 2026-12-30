using System.Globalization;
using NotchWin.Views;

namespace NotchWin.Tests;

public class CountdownTests
{
    private DateTime _now = new(2026, 12, 30, 9, 41, 7, DateTimeKind.Utc);
    private readonly Countdown _timer;

    public CountdownTests() => _timer = new Countdown(() => _now);

    private static TimeSpan Minutes(double m) => TimeSpan.FromMinutes(m);
    private void Later(double seconds) => _now += TimeSpan.FromSeconds(seconds);

    [Fact]
    public void It_counts_from_its_whole_length_down_to_nothing()
    {
        Assert.False(_timer.On || _timer.Running || _timer.Over);
        _timer.Start(Minutes(1));
        Assert.Equal(("1:00", 1.0, true), (_timer.Text, _timer.Part, _timer.Running));

        var seen = new List<string>();
        for (int i = 0; i < 61 * 4; i++) { Later(0.25); if (seen.LastOrDefault() != _timer.Text) seen.Add(_timer.Text); }
        Assert.Equal(Enumerable.Range(0, 61).Reverse().Select(s => s == 60 ? "1:00" : $"0:{s:00}"), seen);
        Assert.Equal((true, true, false, 0.0), (_timer.On, _timer.Over, _timer.Running, _timer.Part));
        Assert.Equal(new DateTime(2026, 12, 30, 9, 42, 7, DateTimeKind.Utc).ToLocalTime(), _timer.End);

        _timer.Stop();
        Assert.False(_timer.On || _timer.Over);
        Assert.Equal(TimeSpan.Zero, _timer.Left);
    }

    [Fact]
    public void Sleep_does_not_make_it_late()
    {
        _timer.Start(Minutes(25));
        Later(8 * 3600);
        Assert.True(_timer.Over);
        Assert.Equal("0:00", _timer.Text);
        Assert.Equal(new DateTime(2026, 12, 30, 10, 6, 7, DateTimeKind.Utc).ToLocalTime(), _timer.End); // when it was, not now
    }

    [Fact]
    public void It_can_wait()
    {
        _timer.Start(Minutes(10));
        Later(60);
        _timer.Pause();
        Later(3600);
        Assert.Equal(("9:00", true, false, 0.9), (_timer.Text, _timer.Paused, _timer.Running, _timer.Part));
        Assert.Equal(_now.AddMinutes(9).ToLocalTime(), _timer.End);
        _timer.Pause(); // twice
        _timer.Resume();
        Later(60);
        Assert.Equal(("8:00", false, true), (_timer.Text, _timer.Paused, _timer.Running));
        _timer.Resume();
        Assert.Equal("8:00", _timer.Text);
    }

    [Fact]
    public void Time_can_be_added_whatever_it_does()
    {
        _timer.Add(Minutes(5));
        Assert.False(_timer.On); // there is none

        _timer.Start(Minutes(10));
        Later(300);
        _timer.Add(Minutes(5));
        Assert.Equal(("10:00", 10.0 / 15), (_timer.Text, _timer.Part));
        _timer.Pause();
        _timer.Add(Minutes(5));
        Assert.Equal(("15:00", true, 0.75), (_timer.Text, _timer.Paused, _timer.Part));
        _timer.Resume();
        Later(15 * 60);
        Assert.True(_timer.Over);

        _timer.Add(Minutes(5)); // a little more, once it is over
        Assert.Equal(("5:00", true, 1.0), (_timer.Text, _timer.Running, _timer.Part));
        Later(300);
        _timer.Again();
        Assert.Equal("10:00", _timer.Text); // what people had chosen
    }

    [Fact]
    public void It_never_gets_longer_than_there_is_room_for()
    {
        _timer.Start(Minutes(300));
        for (int i = 0; i < 200; i++) _timer.Add(Minutes(5));
        Assert.True(_timer.Left < Countdown.Longest && _timer.Left > Minutes(590), _timer.Text);
        Assert.Equal(7, _timer.Text.Length);
    }

    [Theory]
    [InlineData(1, "1 2 3 4 5 6 7 8 9 10 15 20 25 30 35 40 45 50 55 60 75 90 105 120 135")]
    [InlineData(240, "240 255 270 285 300 300")]
    [InlineData(12, "12 15 20")]
    public void The_length_goes_in_steps_that_fit_it(int from, string expected)
    {
        var up = expected.Split(' ').Select(int.Parse).ToList();
        var there = new List<int> { from };
        while (there.Count < up.Count) there.Add(CalendarView.Further(there[^1], 1));
        Assert.Equal(up, there);
        Assert.Equal(up[^1], CalendarView.Further(from, up.Count - 1)); // all at once
        if (from == 12) return;
        for (int i = up.Count - 1; i > 0; i--) if (up[i] != up[i - 1]) Assert.Equal(up[i - 1], CalendarView.Further(up[i], -1));
        Assert.Equal(1, CalendarView.Further(from, -100));
    }

    [Theory]
    [InlineData(1, "1 min")]
    [InlineData(60, "1 h")]
    [InlineData(75, "1 h 15 min")]
    [InlineData(300, "5 h")]
    public void Minutes_are_easy_to_read(int minutes, string expected) => Assert.Equal(expected, Formatting.Minutes(minutes));
}
