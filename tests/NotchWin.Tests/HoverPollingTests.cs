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
        Assert.Equal(HoverPolling.Fast, HoverPolling.IntervalFor(new Point(x, y), Pill, still: TimeSpan.Zero));

    [Theory]
    [InlineData(960, 540)]
    [InlineData(0, 0)]
    [InlineData(1919, 1079)]
    [InlineData(-800, 10)]  // on a monitor to the left
    public void Polls_slowly_everywhere_else(double x, double y) =>
        Assert.Equal(HoverPolling.Slow, HoverPolling.IntervalFor(new Point(x, y), Pill, still: TimeSpan.Zero));

    [Fact]
    public void A_mouse_that_lies_still_is_checked_less_often()
    {
        var (far, near) = (new Point(960, 540), new Point(960, 100));
        TimeSpan After(Point p, double seconds) => HoverPolling.IntervalFor(p, Pill, TimeSpan.FromSeconds(seconds));

        Assert.Equal(HoverPolling.Slow, After(far, 1.9));
        Assert.Equal(HoverPolling.Idle, After(far, 2));
        Assert.Equal(HoverPolling.Slow, After(near, 60)); // from here it is a short way
    }
}
