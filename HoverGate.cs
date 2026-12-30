namespace NotchWin;

/// <summary>
/// Decides when a mouse that rests on the pill opens it. The pill lets clicks through to the window beneath, so a pressed
/// button there is meant for that window and not for the notch.
/// </summary>
internal sealed class HoverGate
{
    /// <summary>With a button down it takes a longer rest: enough to drop a file, but not to select text or draw past the pill.</summary>
    public static readonly TimeSpan PressedDelay = TimeSpan.FromMilliseconds(450);

    private DateTime? _since;
    private bool _pressed;

    /// <param name="movingWindow">A window is being moved: at the top edge it is about to be maximized or snapped.</param>
    /// <returns>True once the notch should open.</returns>
    public bool Update(bool over, bool pressed, bool movingWindow, TimeSpan delay, DateTime now)
    {
        // Pressing or releasing a button starts the rest over
        if (!over || movingWindow || pressed != _pressed) _since = null;
        _pressed = pressed;
        if (!over || movingWindow) return false;

        _since ??= now;
        if (now - _since < (pressed && delay < PressedDelay ? PressedDelay : delay)) return false;
        _since = null;
        return true;
    }

    public void Reset() => _since = null;
}
