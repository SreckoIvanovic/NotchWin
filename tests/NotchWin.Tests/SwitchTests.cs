using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Tests;

public class SwitchTests
{
    private DateTime _now = new(2026, 12, 30, 12, 0, 0);
    private Switch New() => new(() => _now);

    [Fact]
    public void It_shows_what_Windows_says()
    {
        var s = New();
        Assert.Null(s.On);

        foreach (bool? on in new bool?[] { true, false, null, true })
        {
            s.Report(on);
            Assert.Equal(on, s.On);
        }
    }

    [Fact]
    public void A_click_shows_at_once_and_an_old_report_does_not_take_it_back()
    {
        var s = New();
        s.Report(false);

        s.Choose(true);
        Assert.True(s.On);
        s.Report(false); // Windows is still at it
        Assert.True(s.On);

        s.Report(true);
        s.Report(false); // switched off somewhere else later
        Assert.False(s.On);
    }

    [Fact]
    public void What_Windows_never_does_does_not_show_forever()
    {
        var s = New();
        s.Report(false);
        s.Choose(true);

        _now += TimeSpan.FromSeconds(11);
        s.Report(false);

        Assert.False(s.On);
    }

    [Fact]
    public void After_a_refusal_the_next_report_counts()
    {
        var s = New();
        s.Choose(true);
        s.GiveUp();
        s.Report(false);

        Assert.False(s.On);
    }

    [Fact]
    public void An_adapter_that_is_pulled_out_is_gone_at_once()
    {
        var s = New();
        s.Choose(true);
        s.Report(null);

        Assert.Null(s.On);
    }

    [Fact]
    public void The_PC_stays_awake_only_as_long_as_it_is_on()
    {
        const uint nothing = NativeMethods.ES_CONTINUOUS, awake = nothing | NativeMethods.ES_SYSTEM_REQUIRED | NativeMethods.ES_DISPLAY_REQUIRED;
        // Asking for the same again answers with what applied before
        var keep = new KeepAwake { On = true };
        Assert.True(keep.On);
        Assert.Equal(awake, NativeMethods.SetThreadExecutionState(awake));

        keep.On = false;
        Assert.False(keep.On);
        Assert.Equal(nothing, NativeMethods.SetThreadExecutionState(nothing));
    }
}
