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
}
