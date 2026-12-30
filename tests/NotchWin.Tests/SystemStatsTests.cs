using NotchWin.Services;

namespace NotchWin.Tests;

public class SystemStatsTests
{
    [Theory]
    [InlineData(1000, 1000, 0)]
    [InlineData(750, 1000, 25)]
    [InlineData(0, 1000, 100)]
    public void Cpu_usage_is_the_share_of_time_not_idle(ulong idle, ulong total, int expected) =>
        Assert.Equal(expected, SystemStats.BusyPercent(idle, total));

    [Fact]
    public void Only_the_last_minute_is_kept()
    {
        var s = new SystemStats();
        for (int i = 1; i <= 75; i++) s.AddCpu(i);

        Assert.Equal(75, s.CpuPercent);
        Assert.Equal(Enumerable.Range(16, 60), s.CpuHistory);
    }

    [Fact]
    public void Memory_is_counted_in_gigabytes_of_1024_megabytes()
    {
        var s = new SystemStats();
        s.SetMemory(used: 6UL << 30, total: 8UL << 30);

        Assert.Equal((75, 6.0, 8.0), (s.RamPercent, s.MemUsedGB, s.MemTotalGB));
    }

    private static SystemStats With(byte plugged, byte flag, byte percent, uint seconds = uint.MaxValue)
    {
        var s = new SystemStats();
        s.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { ACLineStatus = plugged, BatteryFlag = flag, BatteryLifePercent = percent, BatteryLifeTime = seconds });
        return s;
    }

    [Fact]
    public void A_desktop_PC_has_no_battery()
    {
        var s = With(plugged: 1, flag: 128, percent: 255);

        Assert.Equal(-1, s.BatteryPercent);
        Assert.False(s.Charging);
        Assert.Null(s.TimeLeft);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(1, false)] // plugged in, but held at 80 % to protect the battery
    public void Plugged_in_is_not_the_same_as_charging(byte flag, bool charging)
    {
        var s = With(plugged: 1, flag, percent: 80);

        Assert.True(s.PluggedIn);
        Assert.Equal(charging, s.Charging);
    }

    [Theory]
    [InlineData(1, 60, true)]
    [InlineData(0, 60, false)]
    [InlineData(1, 255, false)] // no battery to save
    public void Windows_says_when_it_saves_the_battery(byte flag, byte percent, bool expected)
    {
        var s = new SystemStats();
        s.SetPower(new NativeMethods.SYSTEM_POWER_STATUS { BatteryFlag = 1, BatteryLifePercent = percent, SystemStatusFlag = flag });

        Assert.Equal(expected, s.Saver);
    }

    private static readonly NativeMethods.SYSTEM_POWER_STATUS
        OnBattery = new() { ACLineStatus = 0, BatteryFlag = 1, BatteryLifePercent = 60, BatteryLifeTime = uint.MaxValue },
        PluggedIn = new() { ACLineStatus = 1, BatteryFlag = 8, BatteryLifePercent = 60, BatteryLifeTime = uint.MaxValue };

    /// <summary>Time on battery with 24 Wh left in it.</summary>
    /// <returns>How many minutes are left in the end.</returns>
    private static double? Use(SystemStats s, double watts, int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            s.SetPower(OnBattery);
            s.SetUse(remaining: 24_000, rate: (int)(-1000 * watts));
        }
        return s.TimeLeft?.TotalMinutes;
    }

    [Fact]
    public void The_time_left_follows_soon_after_the_laptop_is_unplugged()
    {
        var s = new SystemStats();

        Assert.Null(Use(s, watts: 0, seconds: 10)); // the battery hasn't noticed yet
        Assert.Null(Use(s, watts: 12, seconds: 4));
        Assert.Equal(120, Use(s, watts: 12, seconds: 1));
    }

    [Fact]
    public void The_time_left_does_not_jump_with_every_reading()
    {
        var s = new SystemStats();
        Use(s, watts: 12, seconds: 300);

        Assert.InRange(Use(s, watts: 40, seconds: 1)!.Value, 118, 120);
        // but it does follow when the laptop has more to do for a while
        Assert.InRange(Use(s, watts: 24, seconds: 1200)!.Value, 60, 62);
    }

    [Fact]
    public void Plugged_in_there_is_no_time_left_and_then_the_last_use_is_the_first_guess()
    {
        var s = new SystemStats();
        Use(s, watts: 12, seconds: 300);
        s.SetPower(PluggedIn);
        Assert.Null(s.TimeLeft);

        Assert.Equal(120, Use(s, watts: 0, seconds: 1));
        Assert.InRange(Use(s, watts: 24, seconds: 60)!.Value, 60, 65); // newer readings soon count for more
    }

    [Fact]
    public void A_battery_that_does_not_say_what_it_loses_leaves_the_time_to_Windows()
    {
        var s = With(plugged: 0, flag: 1, percent: 90, seconds: 7200);
        s.SetUse(remaining: 24_000, rate: int.MinValue);
        s.SetUse(remaining: uint.MaxValue, rate: -12_000);

        Assert.Equal(TimeSpan.FromHours(2), s.TimeLeft);
        Assert.Null(With(plugged: 0, flag: 1, percent: 90).TimeLeft);
    }
}
