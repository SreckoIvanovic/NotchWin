namespace NotchWin.Tests;

public class HoverGateTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(220);
    private static readonly DateTime Start = new(2026, 12, 30, 12, 0, 0);

    private readonly HoverGate _gate = new();

    private bool At(int ms, bool over = true, bool pressed = false, bool movingWindow = false) =>
        _gate.Update(over, pressed, movingWindow, Delay, Start.AddMilliseconds(ms));

    [Fact]
    public void Opens_after_a_short_rest()
    {
        Assert.False(At(0));
        Assert.False(At(200));
        Assert.True(At(220));
    }

    [Fact]
    public void Passing_by_does_not_open_it()
    {
        At(0);
        At(150, over: false);
        Assert.False(At(230));
        Assert.False(At(400));
        Assert.True(At(450));
    }

    [Fact]
    public void A_click_on_the_window_beneath_starts_the_rest_over()
    {
        At(0);
        At(200, pressed: true);
        Assert.False(At(250));
        Assert.True(At(250 + 220));
    }

    [Fact]
    public void Dragging_something_there_takes_a_longer_rest()
    {
        At(0, pressed: true);
        Assert.False(At(300, pressed: true)); // selecting text or drawing past the pill
        Assert.True(At(450, pressed: true));
    }

    [Fact]
    public void Moving_a_window_never_opens_it()
    {
        for (int ms = 0; ms < 3000; ms += 30) Assert.False(At(ms, pressed: true, movingWindow: true));
    }
}
