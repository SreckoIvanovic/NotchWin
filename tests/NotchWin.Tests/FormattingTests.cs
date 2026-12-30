using System.Globalization;

namespace NotchWin.Tests;

public class FormattingTests
{
    private static readonly CultureInfo American = new("en-US", useUserOverride: false), Slovenian = new("sl-SI", useUserOverride: false);

    [Theory]
    [InlineData(21.4, "21°")]
    [InlineData(21.5, "22°")]
    [InlineData(-3.5, "-4°")]
    [InlineData(0.0, "0°")]
    [InlineData(-0.4, "0°")] // was shown as "-0°"
    public void Degrees_are_rounded_to_whole_numbers(double value, string expected) =>
        Assert.Equal(expected, Formatting.Degrees(value));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(65, "1:05")]
    [InlineData(3599, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(7384, "2:03:04")]
    public void Durations_show_hours_only_when_needed(int seconds, string expected) =>
        Assert.Equal(expected, Formatting.Duration(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0, "32°")]
    [InlineData(-40, "-40°")]
    [InlineData(21.4, "71°")]
    [InlineData(-17.9, "0°")]
    public void Fahrenheit_is_converted_before_rounding(double celsius, string expected) =>
        Assert.Equal(expected, Formatting.Degrees(celsius, fahrenheit: true));

    [Fact]
    public void Wind_goes_with_the_unit_of_the_temperature()
    {
        Assert.Equal("16 km/h", Formatting.Wind(16.1));
        Assert.Equal("10 mph", Formatting.Wind(16.1, miles: true));
    }

    [Theory]
    [InlineData(2026, 6, 1, DayOfWeek.Monday, 0)]   // a Monday
    [InlineData(2026, 12, 1, DayOfWeek.Monday, 1)]  // a Tuesday
    [InlineData(2026, 11, 1, DayOfWeek.Monday, 6)]  // a Sunday
    [InlineData(2026, 11, 1, DayOfWeek.Sunday, 0)]
    [InlineData(2026, 6, 1, DayOfWeek.Sunday, 1)]
    [InlineData(2026, 6, 1, DayOfWeek.Saturday, 2)]
    public void Calendar_weeks_start_on_the_day_that_is_usual_there(int year, int month, int day, DayOfWeek first, int expected) =>
        Assert.Equal(expected, Formatting.WeekOffset(new DateTime(year, month, day), first));

    [Fact]
    public void The_time_follows_the_setting_of_Windows()
    {
        var t = new DateTime(2026, 12, 30, 15, 7, 0);
        Assert.Equal("3:07", Formatting.Clock(t, American)); // without PM, which there is no room for
        Assert.Equal("15:07", Formatting.Clock(t, Slovenian));
        Assert.Equal("3 PM", Formatting.Hour(t, American));
        Assert.Equal("15", Formatting.Hour(t, Slovenian));
    }

    [Theory]
    [InlineData("H 'h' mm", "15 h 07")]
    [InlineData("h:mm tt", "3:07")]
    [InlineData("tt h:mm", "3:07")]
    [InlineData("H", "15:07")] // one letter alone would mean something else to .NET
    public void Any_time_format_that_Windows_allows_works(string pattern, string expected)
    {
        var culture = (CultureInfo)American.Clone();
        culture.DateTimeFormat.ShortTimePattern = pattern;

        Assert.Equal(expected, Formatting.Clock(new DateTime(2026, 12, 30, 15, 7, 0), culture));
    }

    [Theory]
    [InlineData("2026-12-30T08:15", "08:15")]
    [InlineData("2026-12-29T23:59", "Yesterday")]
    [InlineData("2026-12-24T12:00", "Thursday")]
    [InlineData("2026-12-23T12:00", "Dec 23")]
    [InlineData("2026-12-30T21:00", "21:00")] // a sender whose clock is ahead
    public void Old_notifications_say_the_day(string then, string expected) => Assert.Equal(expected,
        Formatting.When(DateTime.Parse(then, CultureInfo.InvariantCulture), new DateTime(2026, 12, 30, 9, 0, 0), new CultureInfo("de-DE", false)));
}
