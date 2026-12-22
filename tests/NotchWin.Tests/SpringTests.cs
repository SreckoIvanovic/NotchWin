namespace NotchWin.Tests;

public class SpringTests
{
    private const double Frame = 1.0 / 60;

    private static void Run(Spring s, double seconds, double frame = Frame)
    {
        for (double t = 0; t < seconds; t += frame) s.Step(frame);
    }

    [Fact]
    public void New_spring_is_at_rest_on_its_value()
    {
        var s = new Spring(120);

        Assert.Equal(120, s.Value);
        Assert.Equal(120, s.Target);
        Assert.True(s.Settled);
    }

    [Theory]
    [InlineData(100, 400)]
    [InlineData(400, 100)]
    public void Reaches_a_new_target_and_settles(double from, double to)
    {
        var s = new Spring(from) { Target = to };
        Assert.False(s.Settled);

        Run(s, seconds: 2);

        Assert.True(s.Settled);
        Assert.Equal(to, s.Value, tolerance: 0.05);
    }

    [Fact]
    public void Default_spring_overshoots_only_slightly()
    {
        var s = new Spring(0) { Target = 100 };
        double max = 0;
        for (int i = 0; i < 120; i++) { s.Step(Frame); max = Math.Max(max, s.Value); }

        Assert.InRange(max, 100, 110);
    }

    [Fact]
    public void A_long_stall_between_frames_does_not_make_it_unstable()
    {
        var s = new Spring(0) { Target = 100 };

        s.Step(3);

        Assert.Equal(100, s.Value, tolerance: 0.05);
    }

    [Fact]
    public void Frame_rate_barely_changes_the_motion()
    {
        var at60 = new Spring(0) { Target = 100 };
        var at144 = new Spring(0) { Target = 100 };

        for (int i = 0; i < 15; i++) at60.Step(1.0 / 60);   // 0.25 s
        for (int i = 0; i < 36; i++) at144.Step(1.0 / 144); // 0.25 s

        Assert.Equal(at60.Value, at144.Value, tolerance: 1.5);
    }

    [Fact]
    public void Retargeting_mid_way_keeps_position_and_velocity()
    {
        var s = new Spring(0) { Target = 100 };
        Run(s, seconds: 0.1);
        var (value, velocity) = (s.Value, s.Velocity);

        s.Target = 0;

        Assert.Equal(value, s.Value);
        Assert.Equal(velocity, s.Velocity);
        Assert.True(velocity > 0);
    }

    [Fact]
    public void Snap_jumps_to_the_target_and_stops()
    {
        var s = new Spring(0) { Target = 100 };
        Run(s, seconds: 0.1);

        s.Snap();

        Assert.Equal(100, s.Value);
        Assert.Equal(0, s.Velocity);
        Assert.True(s.Settled);
    }
}
