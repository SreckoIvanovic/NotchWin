namespace NotchWin.Services;

/// <summary>
/// While it is on, the PC and its display don't go to sleep by themselves, as if a film was playing. It isn't a setting:
/// Windows forgets it when NotchWin ends.
/// </summary>
public sealed class KeepAwake
{
    private bool _on;

    /// <summary>Windows ties it to the thread that asks for it, so it always has to be the same one.</summary>
    public bool On
    {
        get => _on;
        set
        {
            if (value == _on) return;
            uint wish = value ? NativeMethods.ES_SYSTEM_REQUIRED | NativeMethods.ES_DISPLAY_REQUIRED : 0;
            if (NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS | wish) != 0) _on = value;
            else Log.Write("Windows didn't accept to stay awake");
        }
    }
}
