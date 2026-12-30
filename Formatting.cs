using System.Globalization;

namespace NotchWin;

internal static class Formatting
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    /// <param name="celsius">All temperatures are kept in °C and converted only when they are shown.</param>
    public static string Degrees(double celsius, bool fahrenheit = false) =>
        Whole(fahrenheit ? celsius * 9 / 5 + 32 : celsius) + "°";

    public static string Wind(double kmh, bool miles = false) => miles ? Whole(kmh / 1.609344) + " mph" : Whole(kmh) + " km/h";

    private static string Whole(double x) =>
        ((int)Math.Round(x, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

    public static string Duration(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    /// <summary>25 min, 1 h or 1 h 15 min.</summary>
    public static string Minutes(int minutes) =>
        minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";

    /// <summary>The time the way Windows is set to show it, 12 or 24 hours, but without AM and PM.</summary>
    public static string Clock(DateTime t, CultureInfo culture)
    {
        // A pattern of one letter would be read as a standard format, so the space around "tt" goes, but never more
        var pattern = culture.DateTimeFormat.ShortTimePattern.Replace("tt", "").Replace("t", "").Trim(' ', '\u00A0', '\u202F');
        return t.ToString(pattern.Length > 1 ? pattern : "H:mm", culture);
    }

    /// <summary>A full hour in little room: 14, or 2 PM where people count to twelve.</summary>
    public static string Hour(DateTime t, CultureInfo culture) =>
        culture.DateTimeFormat.ShortTimePattern.Contains('H') ? t.ToString("HH", En) : t.ToString("h tt", En);

    /// <summary>When something happened: a time says nothing on its own once the day is over.</summary>
    public static string When(DateTime then, DateTime now, CultureInfo culture)
    {
        int days = (now.Date - then.Date).Days;
        return days switch
        {
            <= 0 => Clock(then, culture),
            1 => "Yesterday",
            < 7 => then.ToString("dddd", En),
            _ => then.ToString("MMM d", En),
        };
    }

    /// <summary>Empty cells before the given day in a calendar row that starts on <paramref name="firstDay"/>.</summary>
    public static int WeekOffset(DateTime day, DayOfWeek firstDay) => ((int)day.DayOfWeek - (int)firstDay + 7) % 7;
}
