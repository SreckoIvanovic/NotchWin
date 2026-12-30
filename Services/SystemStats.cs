using System.Runtime.InteropServices;

namespace NotchWin.Services;

public sealed class SystemStats
{
    public const int HistorySeconds = 60;
    private const int UseSeconds = 5 * 60, FirstGuess = 5;

    private readonly List<int> _cpuHistory = new();
    private ulong _lastIdle, _lastTotal;
    private double _use;
    private int _uses;

    public int CpuPercent { get; private set; }

    /// <summary>CPU use of the last minute, oldest first.</summary>
    public IReadOnlyList<int> CpuHistory => _cpuHistory;

    public int RamPercent { get; private set; }
    public double MemUsedGB { get; private set; }
    public double MemTotalGB { get; private set; }

    /// <summary>-1 without a battery.</summary>
    public int BatteryPercent { get; private set; } = -1;
    public bool PluggedIn { get; private set; }

    /// <summary>Not the same as plugged in: many laptops stop charging at 80 %.</summary>
    public bool Charging { get; private set; }
    public TimeSpan? TimeLeft { get; private set; }

    /// <summary>Whether Windows is saving the battery.</summary>
    public bool Saver { get; private set; }

    /// <summary>Call this once a second. It takes a few microseconds.</summary>
    public void Update()
    {
        if (NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong i = idle.Value, total = kernel.Value + user.Value; // kernel time includes idle time
            if (_lastTotal != 0 && total > _lastTotal)
                AddCpu(BusyPercent(i - _lastIdle, total - _lastTotal));
            _lastIdle = i;
            _lastTotal = total;
        }

        var mem = new NativeMethods.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            SetMemory(mem.ullTotalPhys - mem.ullAvailPhys, mem.ullTotalPhys);

        UpdatePower();
        if (BatteryPercent >= 0 && !PluggedIn && NativeMethods.CallNtPowerInformation(NativeMethods.SystemBatteryState, 0, 0,
                out var b, Marshal.SizeOf<NativeMethods.SYSTEM_BATTERY_STATE>()) == 0)
            SetUse(b.RemainingCapacity, b.Rate);
    }

    /// <summary>Only the battery and the charger, for the moment that one is plugged in.</summary>
    public void UpdatePower()
    {
        if (NativeMethods.GetSystemPowerStatus(out var p)) SetPower(p);
    }

    internal void AddCpu(int percent)
    {
        CpuPercent = percent;
        _cpuHistory.Add(percent);
        if (_cpuHistory.Count > HistorySeconds) _cpuHistory.RemoveAt(0);
    }

    internal void SetMemory(ulong used, ulong total)
    {
        const double gb = 1024 * 1024 * 1024;
        MemUsedGB = used / gb;
        MemTotalGB = total / gb;
        RamPercent = total == 0 ? 0 : (int)Math.Round(100.0 * used / total);
    }

    internal void SetPower(NativeMethods.SYSTEM_POWER_STATUS p)
    {
        const byte unknown = 255, charging = 8, noBattery = 128;
        bool battery = p.BatteryLifePercent != unknown && (p.BatteryFlag == unknown || (p.BatteryFlag & noBattery) == 0);
        BatteryPercent = battery ? Math.Min(p.BatteryLifePercent, (byte)100) : -1;
        PluggedIn = p.ACLineStatus == 1;
        Charging = battery && PluggedIn && p.BatteryFlag != unknown && (p.BatteryFlag & charging) != 0;
        Saver = battery && p.SystemStatusFlag == 1;
        TimeLeft = battery && !PluggedIn && p.BatteryLifeTime != uint.MaxValue ? TimeSpan.FromSeconds(p.BatteryLifeTime) : null;
        // The next time on battery starts with what the last one was like, until there is something newer to go by
        if (PluggedIn) _uses = Math.Min(_uses, FirstGuess);
    }

    /// <summary>
    /// Works out the time left from the average use of the last five minutes. Windows has no answer for a while after the
    /// laptop is unplugged, and then one that goes by the moment: it can jump by half an hour within seconds.
    /// </summary>
    /// <param name="remaining">What is left in the battery, in mWh.</param>
    /// <param name="rate">In mW, and negative while the battery is used.</param>
    internal void SetUse(uint remaining, int rate)
    {
        const int least = 1000; // no laptop gets by on less than a watt, so the battery hasn't noticed yet that it is in use
        if (remaining == uint.MaxValue || rate == int.MinValue) return; // it doesn't say
        if (rate <= -least)
        {
            _uses = Math.Min(_uses + 1, UseSeconds);
            _use += (-rate - _use) / _uses;
        }
        if (_uses >= FirstGuess) TimeLeft = TimeSpan.FromHours(remaining / _use);
    }

    internal static int BusyPercent(ulong idle, ulong total) =>
        (int)Math.Clamp(100.0 * (total - Math.Min(idle, total)) / total, 0, 100);
}
