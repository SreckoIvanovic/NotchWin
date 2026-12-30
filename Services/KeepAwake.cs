namespace NotchWin.Services;

/// <summary>
/// Keeps the PC from going to sleep by itself. It isn't a setting: Windows forgets it when NotchWin ends. Windows also ties it
/// to the thread that asks for it, so it always has to be the same one.
/// </summary>
/// <param name="clock">What time it is in UTC.</param>
internal sealed class KeepAwake(Func<DateTime>? clock = null)
{
    /// <summary>For how many minutes people can have it. 0 is for as long as they don't switch it off.</summary>
    public static readonly int[] Lengths = { 0, 30, 60, 120 };

    private readonly Func<DateTime> _clock = clock ?? (() => DateTime.UtcNow);
    private bool _on, _forTimer;
    private DateTime? _until;

    /// <summary>The PC and its display stay awake, as if a film was playing.</summary>
    public bool On => _on;

    /// <summary>When it goes off by itself, by the clock on the wall. Null when it doesn't.</summary>
    public DateTime? Until => _until?.ToLocalTime();

    /// <param name="minutes">One of <see cref="Lengths"/>. When it is on already, they count from now.</param>
    public void SwitchOn(int minutes)
    {
        if (!_on && !Ask(true, _forTimer)) return;
        (_on, _until) = (true, minutes > 0 ? _clock().AddMinutes(minutes) : null);
    }

    public void SwitchOff()
    {
        if (_on && Ask(false, _forTimer)) (_on, _until) = (false, null);
    }

    /// <returns>True when its time is over and it has gone off just now.</returns>
    public bool GoesOff()
    {
        if (!_on || !(_clock() >= _until)) return false;
        SwitchOff();
        return !_on;
    }

    /// <summary>The next one people can choose, and after the last the first again.</summary>
    public static int LengthAfter(int minutes) => Lengths[(Array.IndexOf(Lengths, minutes) + 1) % Lengths.Length];

    /// <summary>A timer runs, which couldn't ring while the PC is asleep. The display may go off meanwhile.</summary>
    public bool ForTimer
    {
        get => _forTimer;
        set { if (value != _forTimer && Ask(_on, value)) _forTimer = value; }
    }

    private static bool Ask(bool on, bool forTimer)
    {
        uint wish = on ? NativeMethods.ES_SYSTEM_REQUIRED | NativeMethods.ES_DISPLAY_REQUIRED : forTimer ? NativeMethods.ES_SYSTEM_REQUIRED : 0;
        if (NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS | wish) != 0) return true;
        Log.Write("Windows didn't accept to stay awake");
        return false;
    }
}
