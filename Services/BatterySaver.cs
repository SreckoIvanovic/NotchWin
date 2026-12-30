using System.ComponentModel;
using System.Runtime.InteropServices;

namespace NotchWin.Services;

/// <summary>
/// Windows has no switch for this that a program may use. What it does have is the battery level at which the saver comes
/// on by itself: at 100 % that is always, at 0 % never. It only looks at that level when a power plan is turned on, so the
/// level is another one for just this moment, and what people have set in Windows stays as it is.
/// All this is only true on battery. Newer versions of Windows can save while the PC is plugged in too, but they don't go
/// by the level then, so that is up to Windows.
/// </summary>
public sealed class BatterySaver : IDisposable
{
    internal interface IPlan
    {
        /// <summary>The battery level in percent at which Windows starts to save.</summary>
        uint Level { get; set; }

        /// <summary>From here on the level counts. Windows takes almost 100 ms for this.</summary>
        void TurnOn();
    }

    private const uint Always = 100, Never = 0;

    private readonly IPlan _plan;
    private readonly Action<uint?> _keep;
    private readonly Switch _switch = new();
    private readonly PowerSetting? _status;
    private readonly SemaphoreSlim _turn = new(1);
    private Task _work = Task.CompletedTask;
    private uint? _own; // the level that people have set in Windows, while something else applies
    private int _percent;
    private bool _pluggedIn;

    /// <param name="own">What was kept, if NotchWin ended without a chance to put things right.</param>
    /// <param name="keep">Keeps the level that people have set, for as long as something else applies.</param>
    public BatterySaver(uint? own, Action<uint?> keep) : this(new ActivePlan(), own, keep) =>
        _status = new PowerSetting(new Guid("550E8400-E29B-41D4-A716-446655440000")); // the only one that also knows about it while plugged in

    internal BatterySaver(IPlan plan, uint? own, Action<uint?> keep)
    {
        (_plan, _own, _keep) = (plan, own, keep);
        if (own != null) _ = LeaveToWindowsAsync(afterCrash: true);
    }

    /// <summary>Null when there is nothing to save.</summary>
    public bool? On => _switch.On;

    /// <summary>In the middle of switching, when Windows still says how it was before.</summary>
    internal bool Busy => _turn.CurrentCount == 0;

    /// <summary>Call this once a second. It only compares a few numbers.</summary>
    public void Follow(SystemStats stats) => Follow(stats.BatteryPercent, stats.PluggedIn, _status?.Value is { } value ? value > 0 : stats.Saver);

    internal void Follow(int percent, bool pluggedIn, bool on)
    {
        // What people choose here lasts until the laptop is plugged in. After that Windows goes by its settings again
        if (pluggedIn && !_pluggedIn) _ = LeaveToWindowsAsync();
        (_percent, _pluggedIn) = (percent, pluggedIn);
        if (!Busy) _switch.Report(percent < 0 || pluggedIn && !on ? null : on);
    }

    /// <returns>False when only Windows itself can do it.</returns>
    public async Task<bool> SwitchAsync(bool on)
    {
        if (_pluggedIn) return false;
        _switch.Choose(on);
        await _turn.WaitAsync(); // one after the other, so that the last click counts
        try
        {
            uint own = _plan.Level;
            bool byItself = _percent <= own;
            if (_own != null && on == byItself) await LetGoAsync();
            else
            {
                Keep(own);
                await (_work = Task.Run(() =>
                {
                    try
                    {
                        _plan.Level = on ? Always : Never;
                        _plan.TurnOn();
                    }
                    finally { _plan.Level = own; }
                }));
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("The battery saver could not be switched", ex);
            _switch.GiveUp();
            return false;
        }
        finally { _turn.Release(); }
    }

    private async Task LeaveToWindowsAsync(bool afterCrash = false)
    {
        await _turn.WaitAsync();
        try
        {
            if (_own is not { } own) return;
            if (afterCrash && _plan.Level is Always or Never) _plan.Level = own; // it was right in the middle
            await LetGoAsync();
        }
        catch (Exception ex) { Log.Error("The power plan could not be turned on again", ex); }
        finally { _turn.Release(); }
    }

    private async Task LetGoAsync()
    {
        await (_work = Task.Run(_plan.TurnOn));
        Keep(null);
    }

    private void Keep(uint? own)
    {
        if (own != _own) _keep(own);
        _own = own;
    }

    public void Dispose()
    {
        _status?.Dispose();
        if (_own == null) return;
        Task.WaitAny(_work); // a click right before the end
        try
        {
            _plan.TurnOn();
            Keep(null);
        }
        catch (Exception ex) { Log.Error("The power plan could not be turned on again", ex); }
    }

    private sealed class ActivePlan : IPlan
    {
        private static readonly Guid Saver = new("de830923-a562-41af-a086-e3a2c6bad2da"), StartsAt = new("e69653ca-cf7f-4f05-aa73-cb833fa90ad4");

        public uint Level
        {
            get
            {
                Check(PowerReadDCValueIndex(0, Active(), Saver, StartsAt, out uint level));
                return level;
            }
            set => Check(PowerWriteDCValueIndex(0, Active(), Saver, StartsAt, value));
        }

        public void TurnOn() => Check(PowerSetActiveScheme(0, Active()));

        private static Guid Active()
        {
            Check(PowerGetActiveScheme(0, out var found));
            try { return Marshal.PtrToStructure<Guid>(found); }
            finally { LocalFree(found); }
        }

        private static void Check(uint error)
        {
            if (error != 0) throw new Win32Exception((int)error);
        }

        [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr plan);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, in Guid plan);
        [DllImport("powrprof.dll")] private static extern uint PowerReadDCValueIndex(IntPtr root, in Guid plan, in Guid group, in Guid setting, out uint value);
        [DllImport("powrprof.dll")] private static extern uint PowerWriteDCValueIndex(IntPtr root, in Guid plan, in Guid group, in Guid setting, uint value);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    }

    /// <summary>A number that Windows keeps up to date. It costs nothing until it changes.</summary>
    private sealed class PowerSetting : IDisposable
    {
        private readonly Callback _callback; // Windows holds on to it, and the garbage collector doesn't know
        private readonly IntPtr _registration;
        private volatile int _value = Unknown;
        private const int Unknown = -1, Callbacks = 2, Changed = 0x8013;

        public PowerSetting(Guid setting)
        {
            _callback = (_, type, data) =>
            {
                if (type == Changed && Marshal.PtrToStructure<Message>(data) is { Length: 4 } message) _value = message.Value;
                return 0;
            };
            if (PowerSettingRegisterNotification(setting, Callbacks, new Recipient { Callback = _callback }, out _registration) != 0) _registration = 0;
        }

        /// <summary>Null when this version of Windows doesn't know it.</summary>
        public int? Value => _value == Unknown ? null : _value;

        public void Dispose()
        {
            if (_registration != 0) PowerSettingUnregisterNotification(_registration);
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate uint Callback(IntPtr context, uint type, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] private struct Recipient { public Callback Callback; public IntPtr Context; }
        [StructLayout(LayoutKind.Sequential)] private struct Message { public Guid Setting; public uint Length; public int Value; }
        [DllImport("powrprof.dll")] private static extern uint PowerSettingRegisterNotification(in Guid setting, uint flags, in Recipient recipient, out IntPtr registration);
        [DllImport("powrprof.dll")] private static extern uint PowerSettingUnregisterNotification(IntPtr registration);
    }
}
