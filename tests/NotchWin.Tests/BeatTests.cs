namespace NotchWin.Tests;

public class BeatTests
{
    private const double Tick = 0.05;

    private static double Play(Beat beat, double seconds, Func<double, double> loudness, bool playing = true)
    {
        double highest = 0;
        for (double t = 0; t < seconds; t += Tick)
        {
            beat.Step(Tick, loudness(t), playing);
            Assert.All(beat.Levels, l => Assert.InRange(l, 0, 1));
            highest = Math.Max(highest, beat.Levels.Max());
        }
        return highest;
    }

    [Fact]
    public void Rests_until_something_plays()
    {
        var beat = new Beat();
        Assert.True(beat.AtRest);

        Assert.True(Play(beat, 2, _ => 0.8) > 0.6);
        Assert.False(beat.AtRest);
    }

    [Fact]
    public void Quiet_music_moves_the_bars_as_well()
    {
        var beat = new Beat();
        Play(beat, 15, _ => 0.03); // getting used to it

        Assert.True(Play(beat, 2, t => 0.03 * Math.Abs(Math.Sin(t * 6))) > 0.5);
    }

    [Fact]
    public void Falls_back_to_rest_when_paused()
    {
        var beat = new Beat();
        Play(beat, 2, _ => 0.8);

        Play(beat, 1.5, _ => 0, playing: false);

        Assert.True(beat.AtRest);
    }

    [Fact]
    public void Keeps_moving_when_the_sound_comes_out_of_another_device()
    {
        var beat = new Beat();

        Play(beat, 3, _ => 0);

        Assert.True(Play(beat, 2, _ => 0) > 0.35);
    }

    [Fact]
    public void The_bars_do_not_move_as_one()
    {
        var beat = new Beat();
        Play(beat, 3, _ => 0.7);

        Assert.True(beat.Levels.Distinct().Count() == Beat.Bars);
    }
}
