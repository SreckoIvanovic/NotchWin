namespace NotchWin;

/// <summary>
/// A timer like the one in the kitchen. It goes by the clock and doesn't count itself, so a PC that was asleep doesn't make it
/// late.
/// </summary>
/// <param name="clock">What time it is in UTC.</param>
internal sealed class Countdown(Func<DateTime>? clock = null)
{
    /// <summary>There is no room for more.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromHours(10);

    private readonly Func<DateTime> _clock = clock ?? (() => DateTime.UtcNow);
    private DateTime _end;
    private TimeSpan? _paused; // what was left then
    private TimeSpan _chosen;

    /// <summary>With everything that was added to it. Zero when there is no timer.</summary>
    public TimeSpan Length { get; private set; }

    public bool On => Length > TimeSpan.Zero;
    public bool Paused => _paused != null;

    /// <summary>It stays like that until people have seen it.</summary>
    public bool Over => On && Left == TimeSpan.Zero;

    public bool Running => On && !Paused && !Over;

    public TimeSpan Left
    {
        get
        {
            if (!On) return TimeSpan.Zero;
            var left = _paused ?? _end - _clock();
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>How much of it is left, from 1 to 0.</summary>
    public double Part => On ? Left / Length : 0;

    /// <summary>When it is over or was, by the clock on the wall.</summary>
    public DateTime End => (_paused is { } left ? _clock() + left : _end).ToLocalTime();

    /// <summary>What is left. It begins with the whole length, and at 0:00 it is over.</summary>
    public string Text => Formatting.Duration(TimeSpan.FromSeconds(Seconds));

    public int Seconds => (int)Math.Ceiling(Left.TotalSeconds);

    public void Start(TimeSpan length)
    {
        _chosen = length;
        Begin(length);
    }

    /// <summary>Once more what it was started with.</summary>
    public void Again() => Begin(_chosen);

    private void Begin(TimeSpan length) => (Length, _paused, _end) = (length, null, _clock() + length);

    public void Pause()
    {
        if (Running) _paused = Left;
    }

    public void Resume()
    {
        if (_paused is { } left) (_end, _paused) = (_clock() + left, null);
    }

    /// <summary>When it is over already, it goes on for as long.</summary>
    public void Add(TimeSpan more)
    {
        if (Over) Begin(more);
        else if (On && Left + more < Longest)
        {
            Length += more;
            if (Paused) _paused += more;
            else _end += more;
        }
    }

    public void Stop() => (Length, _paused) = (TimeSpan.Zero, null);
}
