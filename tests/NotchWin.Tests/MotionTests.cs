using System.Windows;
using System.Windows.Controls;

namespace NotchWin.Tests;

[Collection(WpfThread.Name)]
public class MotionTests(WpfThread wpf)
{
    private static Motion NewMotion() => new() { Manual = true };

    private static int StepsUntilRest(Motion motion)
    {
        int steps = 0;
        while (!motion.AtRest && steps < 600) { motion.Step(1.0 / 60); steps++; }
        return steps;
    }

    [Fact]
    public void Everything_arrives_exactly_and_then_it_rests() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var width = motion.Add(100);
        var opacity = motion.Add(0, precision: 0.004);
        (width.Target, opacity.Target) = (580, 1);
        motion.Start();
        Assert.False(motion.AtRest);

        Assert.InRange(StepsUntilRest(motion), 10, 120);

        Assert.Equal((580.0, 1.0), (width.Value, opacity.Value));
    });

    [Fact]
    public void Resting_costs_nothing() => wpf.Run(() =>
    {
        var motion = NewMotion();
        motion.Add(5);
        int drawn = 0;
        motion.Stepped += () => drawn++;

        for (int i = 0; i < 100; i++) motion.Step(1.0 / 60);

        Assert.Equal(0, drawn);
    });

    [Fact]
    public void Finish_skips_the_way_and_shows_the_result() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var x = motion.Add(0);
        double shown = -1;
        motion.Stepped += () => shown = x.Value;
        x.Target = 40;
        motion.Start();

        motion.Finish();

        Assert.True(motion.AtRest);
        Assert.Equal(40, shown);
    });

    [Fact]
    public void What_leaves_is_almost_gone_when_what_comes_shows_up()
    {
        Assert.Equal(1, Motion.Fade(1));
        for (double t = 0; t <= 1; t += 0.01) Assert.True(Motion.Fade(t) + Motion.Fade(1 - t) < 1.001 && Math.Min(Motion.Fade(t), Motion.Fade(1 - t)) < 0.25);
    }

    [Fact]
    public void A_mark_keeps_its_distance_to_the_edge_it_belongs_to() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var glide = new Glide(motion, new Border());
        glide.To(1, -50, 10);
        motion.Finish();

        glide.Apply(left: 100, width: 200, pages: 0, snap: null);
        Assert.Equal(250, glide.Left);
        glide.Apply(left: 0, width: 400, pages: 0, snap: null);
        Assert.Equal(350, glide.Left);
    });

    [Fact]
    public void A_mark_that_was_away_appears_in_its_place() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var glide = new Glide(motion, new Border());
        glide.To(0, 10, 10);
        motion.Finish();
        glide.Away();
        motion.Finish();
        Assert.False(glide.Visible);

        glide.To(0, 300, 10);
        motion.Start();
        motion.Step(1.0 / 60);
        glide.Apply(0, 400, pages: 0, snap: null);

        Assert.Equal(300, glide.Left);
    });

    [Fact]
    public void A_visible_mark_moves_there_step_by_step() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var glide = new Glide(motion, new Border());
        glide.To(0, 10, 10);
        motion.Finish();

        glide.To(0, 300, 10);
        motion.Start();
        motion.Step(1.0 / 60);
        glide.Apply(0, 400, pages: 0, snap: null);

        Assert.InRange(glide.Left, 10, 100);
    });

    [Fact]
    public void Marks_that_were_not_in_the_pill_come_with_the_pages() => wpf.Run(() =>
    {
        var motion = NewMotion();
        var (inPill, onlyOpen) = (new Border(), new Border());
        var (a, b) = (new Glide(motion, inPill), new Glide(motion, onlyOpen, visible: false));
        a.To(0, 10, 10, withPages: true);
        b.To(0, 60, 10, withPages: true);
        motion.Finish();

        foreach (var g in new[] { a, b }) g.Apply(0, 400, pages: 0, snap: null);
        Assert.Equal((Visibility.Visible, Visibility.Hidden), (inPill.Visibility, onlyOpen.Visibility));
        foreach (var g in new[] { a, b }) g.Apply(0, 400, pages: 1, snap: null);
        Assert.Equal((1.0, 1.0), (inPill.Opacity, onlyOpen.Opacity));
    });
}
