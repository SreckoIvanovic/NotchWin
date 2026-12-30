using System.Windows;

namespace NotchWin;

/// <summary>
/// The collapsed pill lets the mouse through, so Windows doesn't report when the pointer is over it and the position has
/// to be polled. Polling quickly is only worth it when the pointer is close enough to reach the pill, and most of the time
/// it doesn't move at all.
/// </summary>
internal static class HoverPolling
{
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(30);
    public static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(100);

    /// <summary>Long, but shorter than it takes to move the mouse up to the pill and rest it there.</summary>
    public static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(2);

    private const double NearDistance = 200;

    /// <param name="still">For how long the pointer hasn't moved.</param>
    public static TimeSpan IntervalFor(Point pointer, Rect pill, TimeSpan still)
    {
        pill.Inflate(NearDistance, NearDistance);
        bool near = pill.Contains(pointer);
        if (still >= IdleAfter) return near ? Slow : Idle;
        return near ? Fast : Slow;
    }
}
