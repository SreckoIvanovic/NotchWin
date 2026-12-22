using System.Globalization;

namespace NotchWin;

internal static class Formatting
{
    public static string Degrees(double t) =>
        ((int)Math.Round(t, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + "°";

    public static string Duration(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    /// <summary>Empty cells before the given day in a calendar row that starts on Monday.</summary>
    public static int MondayOffset(DateTime day) => ((int)day.DayOfWeek + 6) % 7;
}
