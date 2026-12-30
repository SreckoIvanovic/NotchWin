using System.Runtime.InteropServices;

namespace NotchWin.Services;

public sealed class SystemStats
{
    public const int HistorySeconds = 60;

    private readonly List<int> _cpuHistory = new();
    private ulong _lastIdle, _lastTotal;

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
        TimeLeft = battery && !PluggedIn && p.BatteryLifeTime != uint.MaxValue ? TimeSpan.FromSeconds(p.BatteryLifeTime) : null;
    }

    internal static int BusyPercent(ulong idle, ulong total) =>
        (int)Math.Clamp(100.0 * (total - Math.Min(idle, total)) / total, 0, 100);
}
