using System.Runtime.InteropServices;

namespace NotchWin.Services;

public sealed class SystemStats
{
    private ulong _lastIdle, _lastTotal;

    public int CpuPercent { get; private set; }
    public int RamPercent { get; private set; }
    /// <summary>-1 without a battery.</summary>
    public int BatteryPercent { get; private set; } = -1;
    public bool PluggedIn { get; private set; }

    /// <summary>Not the same as plugged in: many laptops stop charging at 80 %.</summary>
    public bool Charging { get; private set; }
    public double MemUsedGB { get; private set; }
    public double MemTotalGB { get; private set; }
    public TimeSpan? TimeLeft { get; private set; }

    public void Update()
    {
        if (NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong i = idle.Value, total = kernel.Value + user.Value;
            ulong dIdle = i - _lastIdle, dTotal = total - _lastTotal;
            if (_lastTotal != 0 && dTotal > 0)
                CpuPercent = BusyPercent(dIdle, dTotal);
            _lastIdle = i;
            _lastTotal = total;
        }

        var mem = new NativeMethods.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref mem))
        {
            RamPercent = (int)mem.dwMemoryLoad;
            MemTotalGB = mem.ullTotalPhys / 1073741824.0;
            MemUsedGB = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
        }

        UpdateBattery();
    }

    internal static int BusyPercent(ulong idle, ulong total) =>
        (int)Math.Clamp(100.0 * (total - idle) / total, 0, 100);

    public void UpdateBattery()
    {
        if (NativeMethods.GetSystemPowerStatus(out var p)) SetPower(p);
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
}
