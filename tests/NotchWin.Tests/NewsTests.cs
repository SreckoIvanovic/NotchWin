using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>When the closed notch has something to say, and when it better doesn't.</summary>
public class NewsTests
{
    private readonly News _news = new();
    private DateTime _now = new(2026, 12, 30, 9, 41, 0, DateTimeKind.Utc);

    private Message? Power(bool pluggedIn, bool charging = false, byte percent = 82)
    {
        var s = new SystemStats();
        s.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { ACLineStatus = (byte)(pluggedIn ? 1 : 0), BatteryFlag = (byte)(charging ? 8 : 0), BatteryLifePercent = percent, BatteryLifeTime = uint.MaxValue });
        return _news.Power(s, _now);
    }

    private void Later(double seconds) => _now += TimeSpan.FromSeconds(seconds);

    [Fact]
    public void A_charger_that_is_plugged_in_is_news_once()
    {
        Assert.Null(Power(false));
        Assert.Equal(("Charging", "82%"), Power(true, charging: true) is { } m ? (m.Title, m.Value) : default);
        Later(1);
        Assert.Null(Power(true, charging: true));
        Assert.Null(Power(false)); // people see that themselves
        Assert.NotNull(Power(true, charging: true));
    }

    [Fact]
    public void How_it_is_at_the_start_is_no_news()
    {
        Assert.Null(Power(true, charging: true));
        Later(5);
        Assert.Null(Power(true, charging: true));
        Assert.Null(_news.Volume(0.4, false, _now));
        Assert.False(_news.Output(new SoundOutput("a", Headphones: true, default), _now));
    }

    [Theory]
    [InlineData(80, "Plugged in")]
    [InlineData(100, "Fully charged")]
    public void A_battery_that_does_not_charge_is_told_after_a_while(byte percent, string expected)
    {
        Power(false, percent: percent);
        Assert.Null(Power(true, percent: percent)); // Windows may only not have noticed yet
        Later(News.ChargerSettles.TotalSeconds - 0.1);
        Assert.Null(Power(true, percent: percent));
        Later(0.2);
        Assert.Equal(expected, Power(true, percent: percent)?.Title);
    }

    [Fact]
    public void A_charger_that_comes_off_again_was_nothing()
    {
        Power(false);
        Power(true);
        Later(1);
        Power(false);
        Later(5);
        Assert.Null(Power(false));
    }

    [Fact]
    public void A_PC_without_a_battery_has_no_news_about_power()
    {
        Power(false, percent: 255);
        Later(5);
        Assert.Null(Power(true, percent: 255));
        Later(5);
        Assert.Null(Power(true, percent: 255));
    }

    [Fact]
    public void Only_a_volume_that_looks_different_is_news()
    {
        _news.Volume(0.6, false, _now);

        Assert.Null(_news.Volume(0.6, false, _now));
        Assert.Null(_news.Volume(0.6004, false, _now)); // still 60
        Assert.Equal(("Volume", "62", 0.62), _news.Volume(0.62, false, _now) is { } m ? (m.Title, m.Value, m.Bar) : default);
        Assert.Equal("Off", _news.Volume(0.62, true, _now)?.Value);
        Assert.Equal("62", _news.Volume(0.62, false, _now)?.Value);
    }

    [Fact]
    public void Headphones_are_news_but_not_the_volume_they_come_with()
    {
        SoundOutput speakers = new("s", false, default), headphones = new("h", true, Guid.NewGuid());
        _news.Output(speakers, _now);
        _news.Volume(0.6, false, _now);

        Assert.True(_news.Output(headphones, _now));
        Assert.False(_news.Output(headphones, _now)); // Windows says it several times
        Later(0.5);
        Assert.Null(_news.Volume(0.35, false, _now));
        Later(2);
        Assert.Equal("36", _news.Volume(0.36, false, _now)?.Value);

        Assert.False(_news.Output(speakers, _now)); // back again
        Assert.False(_news.Output(null, _now));
        Assert.True(_news.Output(headphones, _now));
    }

    [Fact]
    public void Headphones_say_their_name_and_how_full_they_are_if_that_is_known()
    {
        Assert.Equal(("Headphones", "", null), Message.Headphones("", null) is var a ? (a.Title, a.Value, a.Ring) : default);
        Assert.Equal(("Buds", "80%", 0.8, Tone.Green), Message.Headphones("Buds", 80) is var b ? (b.Title, b.Value, b.Ring, b.LevelTone) : default);
        Assert.Equal(Tone.Alert, Message.Headphones("Buds", 15).LevelTone);
    }
}
