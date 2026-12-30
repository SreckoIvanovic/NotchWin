namespace NotchWin.Services;

/// <summary>
/// Something in Windows that is on or off. What people choose shows at once, although Windows can take seconds to do it and
/// reports the old state until then.
/// </summary>
internal sealed class Switch(Func<DateTime>? clock = null)
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly Func<DateTime> _now = clock ?? (() => DateTime.UtcNow);
    private bool? _chosen;
    private DateTime _until;

    /// <summary>Null when there is nothing to switch.</summary>
    public bool? On { get; private set; }

    public void Choose(bool on)
    {
        (On, _chosen) = (on, on);
        _until = _now() + Patience;
    }

    /// <param name="on">How it is according to Windows.</param>
    public void Report(bool? on)
    {
        if (_chosen is { } chosen && on == !chosen && _now() < _until) return;
        (On, _chosen) = (on, null);
    }

    /// <summary>It didn't work, so the next report counts again.</summary>
    public void GiveUp() => _chosen = null;
}
