namespace NotchWin.Tests;

public class RoundsTests
{
    private TimeSpan _now = TimeSpan.FromHours(5);
    private readonly Rounds _rounds;

    public RoundsTests() => _rounds = new Rounds(() => _now);

    private void Pass(int milliseconds, int step)
    {
        for (int t = 0; t < milliseconds; t += step)
        {
            _now += TimeSpan.FromMilliseconds(step);
            _rounds.Go();
        }
    }

    [Fact]
    public void Everything_is_done_as_often_as_it_should_be()
    {
        int always = 0, everySecond = 0, everyTwo = 0;
        _rounds.Every(TimeSpan.Zero, () => always++);
        _rounds.Every(TimeSpan.FromSeconds(1), () => everySecond++);
        _rounds.Every(TimeSpan.FromSeconds(2), () => everyTwo++);

        Pass(60_000, step: 100);

        Assert.Equal((600, 60, 30), (always, everySecond, everyTwo));
    }

    [Fact]
    public void Rounds_that_do_not_fit_the_time_still_keep_the_pace()
    {
        // Windows rounds 250 ms up. Without catching up, a clock would lose a second about every 20
        int seconds = 0;
        _rounds.Every(TimeSpan.FromSeconds(1), () => seconds++);

        Pass(60_000, step: 264);

        Assert.InRange(seconds, 59, 60);
    }

    [Fact]
    public void After_a_long_gap_nothing_is_made_up_for()
    {
        int times = 0;
        _rounds.Every(TimeSpan.FromSeconds(1), () => times++);

        _now += TimeSpan.FromHours(8); // the PC was asleep
        _rounds.Go();
        _rounds.Go();
        Pass(900, step: 100);
        Assert.Equal(1, times);

        Pass(100, step: 100);
        Assert.Equal(2, times);
    }

    [Fact]
    public void A_new_time_starts_the_wait_over()
    {
        int times = 0;
        var job = _rounds.Every(TimeSpan.FromSeconds(30), () => times++);
        Pass(20_000, step: 250);

        job.Time = TimeSpan.FromSeconds(15);
        Pass(14_750, step: 250);
        Assert.Equal(0, times);

        Pass(250, step: 250);
        Assert.Equal(1, times);
    }

    [Fact]
    public void One_that_fails_does_not_stop_the_others()
    {
        int times = 0;
        _rounds.Every(TimeSpan.Zero, () => throw new InvalidOperationException("Only a test"));
        _rounds.Every(TimeSpan.Zero, () => times++);

        _rounds.Go();

        Assert.Equal(1, times);
    }
}
