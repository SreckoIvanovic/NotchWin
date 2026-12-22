namespace NotchWin.Tests;

public class FormattingTests
{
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
    [InlineData(2026, 6, 1, 0)]  // Monday
    [InlineData(2026, 12, 1, 1)] // Tuesday
    [InlineData(2026, 8, 1, 5)]  // Saturday
    [InlineData(2026, 11, 1, 6)] // Sunday
    public void Calendar_weeks_start_on_Monday(int year, int month, int day, int expected) =>
        Assert.Equal(expected, Formatting.MondayOffset(new DateTime(year, month, day)));
}
