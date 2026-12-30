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

    public static TheoryData<bool?, string[], string> Radios => new()
    {
        { null, new[] { "Headphones" }, "Not available" },
        { false, new[] { "Headphones" }, "Off" }, // Windows still lists it
        { true, Array.Empty<string>(), "Not connected" },
        { true, new[] { "Headphones" }, "Headphones" },
        { true, new[] { "Headphones", "Mouse", "Keyboard" }, "3 devices" },
    };

    [Theory]
    [MemberData(nameof(Radios))]
    public void A_radio_says_what_it_is_connected_to(bool? on, string[] names, string expected) =>
        Assert.Equal(new SwitchState(on, expected), SwitchState.Of(on, names));

    [Theory]
    [InlineData(null, "No battery")]
    [InlineData(true, "On")]
    [InlineData(false, "Off")]
    public void The_others_say_how_they_are(bool? on, string expected) => Assert.Equal(expected, SwitchState.Of(on, missing: "No battery").Text);

    [Fact]
    public void The_PC_stays_awake_only_as_long_as_it_is_on()
    {
        const uint nothing = NativeMethods.ES_CONTINUOUS, system = nothing | NativeMethods.ES_SYSTEM_REQUIRED, awake = system | NativeMethods.ES_DISPLAY_REQUIRED;
        // Asking for the same again answers with what applied before
        void Applies(uint expected) => Assert.Equal(expected, NativeMethods.SetThreadExecutionState(expected));
        var keep = new KeepAwake();
        keep.SwitchOn(0);
        Assert.Equal((true, null), (keep.On, keep.Until));
        Applies(awake);

        keep.SwitchOff();
        Assert.False(keep.On);
        Applies(nothing);

        // A timer needs the PC but not its display
        keep.ForTimer = true;
        Applies(system);
        keep.SwitchOn(0);
        Applies(awake);
        keep.ForTimer = false;
        Applies(awake);
        keep.ForTimer = true;
        keep.SwitchOff();
        Applies(system);
        keep.ForTimer = false;
        Applies(nothing);
    }

    [Fact]
    public void It_can_go_off_by_itself()
    {
        var now = new DateTime(2026, 12, 30, 9, 41, 0, DateTimeKind.Utc);
        var keep = new KeepAwake(() => now);
        Assert.False(keep.GoesOff());
        keep.SwitchOn(0);
        now = now.AddDays(3);
        Assert.False(keep.GoesOff()); // it has no end

        keep.SwitchOn(60);
        Assert.Equal(now.AddHours(1).ToLocalTime(), keep.Until);
        now = now.AddMinutes(20);
        keep.SwitchOn(30); // people changed their mind: from now on
        now = now.AddMinutes(29);
        Assert.False(keep.GoesOff());
        now = now.AddMinutes(1);
        Assert.True(keep.GoesOff());
        Assert.Equal((false, null), (keep.On, keep.Until));
        Assert.False(keep.GoesOff()); // only once
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(30, 60)]
    [InlineData(60, 120)]
    [InlineData(120, 0)]
    [InlineData(45, 0)] // written into the file by hand
    public void One_length_follows_the_other(int minutes, int expected) => Assert.Equal(expected, KeepAwake.LengthAfter(minutes));

    [Fact]
    public void Keep_awake_says_how_long()
    {
        var end = new DateTime(2026, 12, 30, 11, 24, 0);
        Assert.Equal(new SwitchState(true, "On") { Length = "∞" }, SwitchState.KeepAwake(true, null, 0));
        Assert.Equal(new SwitchState(true, "Until " + Formatting.Clock(end, System.Globalization.CultureInfo.CurrentCulture)) { Length = "1 h" }, SwitchState.KeepAwake(true, end, 60));
        Assert.Equal(new SwitchState(false, "Off"), SwitchState.KeepAwake(false, null, 60));
    }
}
