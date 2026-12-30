using NotchWin.Services;

namespace NotchWin;

/// <summary>
/// Notices what is worth a <see cref="Message"/>. How things are at the start is no news, and neither is what only comes
/// along with something else, like the volume of headphones that were just connected.
/// </summary>
internal sealed class News
{
    /// <summary>It takes Windows a moment to notice that the battery is charging. Many laptops don't charge above 80 % at all.</summary>
    public static readonly TimeSpan ChargerSettles = TimeSpan.FromSeconds(3);

    public static readonly TimeSpan OutputSettles = TimeSpan.FromSeconds(1.5);

    private bool? _pluggedIn;
    private DateTime? _pluggedInAt;
    private (string? Id, bool Known) _output;
    private (double Percent, bool Muted)? _volume;
    private DateTime _volumeCounts;

    /// <summary>Call this again and again: the message comes as soon as it is known whether the battery is charging.</summary>
    public Message? Power(SystemStats s, DateTime now)
    {
        if (_pluggedIn == false && s.PluggedIn) _pluggedInAt = now;
        _pluggedIn = s.PluggedIn;
        if (!s.PluggedIn || s.BatteryPercent < 0) _pluggedInAt = null;
        if (_pluggedInAt is not { } since || !s.Charging && now - since < ChargerSettles) return null;
        _pluggedInAt = null;
        return Message.Power(s.BatteryPercent, s.Charging, s.Saver);
    }

    /// <param name="level">0 to 1.</param>
    public Message? Volume(double level, bool muted, DateTime now)
    {
        (double Percent, bool Muted) volume = (Math.Round(level * 100), muted);
        bool changed = _volume is { } before && before != volume;
        _volume = volume;
        return changed && now >= _volumeCounts ? Message.Volume(level, muted) : null;
    }

    /// <summary>The sound comes out of something else.</summary>
    /// <returns>True when these are headphones.</returns>
    public bool Output(SoundOutput? output, DateTime now)
    {
        var before = _output;
        _output = (output?.Id, true);
        if (!before.Known || before == _output) return false;
        _volumeCounts = now + OutputSettles; // every output has a volume of its own
        return output is { Headphones: true };
    }
}
