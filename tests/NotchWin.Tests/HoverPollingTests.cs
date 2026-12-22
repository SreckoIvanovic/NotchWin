using System.Windows;

namespace NotchWin.Tests;

public class HoverPollingTests
{
    // The collapsed pill at the top of a 1920 px wide screen
    private static readonly Rect Pill = new(830, 0, 260, 34);

    [Theory]
    [InlineData(960, 10)]   // on the pill
    [InlineData(960, 0)]    // top edge of the screen
    [InlineData(640, 100)]  // on its way there
    [InlineData(1280, 230)]
    public void Polls_quickly_near_the_pill(double x, double y) =>
        Assert.Equal(HoverPolling.Fast, HoverPolling.IntervalFor(new Point(x, y), Pill));

    [Theory]
    [InlineData(960, 540)]
    [InlineData(0, 0)]
    [InlineData(1919, 1079)]
    [InlineData(-800, 10)]  // on a monitor to the left
    public void Polls_slowly_everywhere_else(double x, double y) =>
        Assert.Equal(HoverPolling.Slow, HoverPolling.IntervalFor(new Point(x, y), Pill));
}
