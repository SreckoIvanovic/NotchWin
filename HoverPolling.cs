using System.Windows;

namespace NotchWin;

/// <summary>
/// The collapsed pill lets the mouse through, so Windows doesn't report when the pointer is over it and the position has
/// to be polled. Polling quickly is only worth it when the pointer is close enough to reach the pill.
/// </summary>
internal static class HoverPolling
{
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(30);
    public static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(100);

    private const double NearDistance = 200;

    public static TimeSpan IntervalFor(Point pointer, Rect pill)
    {
        pill.Inflate(NearDistance, NearDistance);
        return pill.Contains(pointer) ? Fast : Slow;
    }
}
