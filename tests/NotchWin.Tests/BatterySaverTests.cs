using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>With a power plan that is made up. The real one of the person running the tests is never touched.</summary>
public class BatterySaverTests
{
    private const uint Own = 30, Always = 100, Never = 0;

    private sealed class Plan : BatterySaver.IPlan
    {
        private uint _level = Own;

        public uint Level
        {
            get => _level;
            set => _level = ReadOnly && value != Own ? throw new InvalidOperationException("not allowed") : value;
        }

        /// <summary>What Windows goes by, one for every time that it looked.</summary>
        public List<uint> InForce { get; } = new();
        public bool Refuses { get; set; }
        public bool ReadOnly { get; set; }

        /// <summary>As long as this is closed, Windows is still at it.</summary>
        public ManualResetEventSlim Gate { get; } = new(true);

        public void TurnOn()
        {
            Assert.True(Gate.Wait(5000));
            if (Refuses) throw new InvalidOperationException("not allowed");
            InForce.Add(Level);
        }
    }

    private readonly Plan _plan = new();
    private uint? _kept;

    private BatterySaver New(uint? kept = null)
    {
        _kept = kept;
        return new BatterySaver(_plan, kept, own => _kept = own);
    }

    private BatterySaver At(int percent, bool pluggedIn = false, bool saver = false)
    {
        var s = New();
        s.Follow(percent, pluggedIn, saver);
        return s;
    }

    private static void Wait(BatterySaver s) => Assert.True(SpinWait.SpinUntil(() => !s.Busy, 5000));

    [Fact]
    public async Task Switched_on_it_is_on_at_any_level_and_the_settings_of_Windows_stay()
    {
        var s = At(percent: 80);

        Assert.True(await s.SwitchAsync(true));

        Assert.Equal(new[] { Always }, _plan.InForce);
        Assert.Equal(Own, _plan.Level);
        Assert.Equal(Own, _kept);
        Assert.True(s.On);
    }

    [Fact]
    public async Task Switched_off_Windows_goes_by_its_settings_again()
    {
        var s = At(percent: 80);
        await s.SwitchAsync(true);
        s.Follow(80, pluggedIn: false, on: true);

        await s.SwitchAsync(false);

        Assert.Equal(new[] { Always, Own }, _plan.InForce);
        Assert.Null(_kept);
        Assert.False(s.On);
        s.Dispose();
        Assert.Equal(2, _plan.InForce.Count); // there is nothing left to put right
    }

    [Fact]
    public async Task Below_the_level_of_Windows_it_can_be_switched_off_too()
    {
        var s = At(percent: 25, saver: true);

        await s.SwitchAsync(false);
        Assert.Equal(new[] { Never }, _plan.InForce);
        Assert.Equal(Own, _plan.Level);

        await s.SwitchAsync(true); // down here Windows does that by itself
        Assert.Equal(new[] { Never, Own }, _plan.InForce);
    }

    [Theory]
    [InlineData(80, true, false)]
    [InlineData(25, false, true)]
    public async Task What_was_switched_in_Windows_can_be_switched_back_here(int percent, bool now, bool wanted)
    {
        var s = At(percent, saver: now);

        await s.SwitchAsync(wanted); // the level of Windows alone would not do it, or it wouldn't be like this now

        Assert.Equal(new[] { wanted ? Always : Never }, _plan.InForce);
    }

    [Theory]
    [InlineData(80, true)]
    [InlineData(25, false)]
    public async Task Plugging_it_in_ends_what_people_chose(int percent, bool on)
    {
        var s = At(percent, saver: !on);
        await s.SwitchAsync(on);

        foreach (bool pluggedIn in new[] { true, true, false })
        {
            s.Follow(percent, pluggedIn, on: false);
            Wait(s);
        }

        Assert.Equal(new[] { on ? Always : Never, Own }, _plan.InForce); // once is enough
        Assert.Null(_kept);
    }

    [Fact]
    public async Task While_plugged_in_only_Windows_can_switch_it()
    {
        var s = At(percent: 80, pluggedIn: true, saver: true); // newer versions of Windows can do that

        Assert.False(await s.SwitchAsync(false));

        Assert.True(s.On);
        Assert.Empty(_plan.InForce);
        s.Follow(80, pluggedIn: true, on: false);
        Assert.Null(s.On);
    }

    [Fact]
    public async Task Of_several_quick_clicks_the_last_one_counts()
    {
        var s = At(percent: 80);
        _plan.Gate.Reset();
        var (first, second) = (s.SwitchAsync(true), s.SwitchAsync(false));
        s.Follow(80, pluggedIn: false, on: false); // how it was, which happens to be what people want now
        s.Follow(80, pluggedIn: false, on: true);  // the first click
        Assert.False(s.On);

        _plan.Gate.Set();
        Assert.True(await first && await second);

        Assert.Equal(new[] { Always, Own }, _plan.InForce);
        Assert.False(s.On);
    }

    [Fact]
    public async Task Closing_NotchWin_leaves_nothing_behind()
    {
        var s = At(percent: 80);
        await s.SwitchAsync(true);

        s.Dispose();

        Assert.Equal(new[] { Always, Own }, _plan.InForce);
        Assert.Equal(Own, _plan.Level);
        Assert.Null(_kept);
    }

    [Fact]
    public void After_a_crash_the_next_start_puts_it_right()
    {
        Wait(New(kept: Own));

        Assert.Equal(new[] { Own }, _plan.InForce);
        Assert.Null(_kept);
    }

    [Fact]
    public void Even_after_a_crash_right_in_the_middle()
    {
        _plan.Level = Always;
        Wait(New(kept: Own));

        Assert.Equal(new[] { Own }, _plan.InForce);
        Assert.Equal(Own, _plan.Level);
    }

    [Fact]
    public void A_normal_start_leaves_the_plan_alone()
    {
        var s = At(percent: 80, pluggedIn: true);
        Wait(s);
        s.Dispose();

        Assert.Empty(_plan.InForce);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_refusal_shows_and_changes_nothing(bool refuses, bool readOnly)
    {
        var s = At(percent: 80);
        (_plan.Refuses, _plan.ReadOnly) = (refuses, readOnly);

        Assert.False(await s.SwitchAsync(true));
        s.Follow(80, pluggedIn: false, on: false);

        Assert.False(s.On);
        Assert.Equal(Own, _plan.Level);
        s.Dispose(); // and no error either
    }

    [Theory]
    [InlineData(-1, true, null)] // a desktop PC
    [InlineData(80, true, null)]
    [InlineData(80, false, false)]
    public void Without_anything_to_save_there_is_no_switch(int percent, bool pluggedIn, bool? expected)
    {
        var s = At(percent, pluggedIn);
        Wait(s);
        s.Follow(percent, pluggedIn, on: false);

        Assert.Equal(expected, s.On);
    }
}
