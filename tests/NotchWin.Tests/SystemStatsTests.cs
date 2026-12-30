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

    [Fact]
    public void The_time_left_is_known_only_after_a_while_on_battery()
    {
        Assert.Null(With(plugged: 0, flag: 1, percent: 90).TimeLeft);
        Assert.Equal(TimeSpan.FromHours(2), With(plugged: 0, flag: 1, percent: 90, seconds: 7200).TimeLeft);
    }
}
