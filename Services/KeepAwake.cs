namespace NotchWin.Services;

/// <summary>
/// Keeps the PC from going to sleep by itself. It isn't a setting: Windows forgets it when NotchWin ends. Windows also ties it
/// to the thread that asks for it, so it always has to be the same one.
/// </summary>
public sealed class KeepAwake
{
    private bool _on, _forTimer;

    /// <summary>The PC and its display stay awake, as if a film was playing.</summary>
    public bool On
    {
        get => _on;
        set { if (value != _on && Ask(value, _forTimer)) _on = value; }
    }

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
