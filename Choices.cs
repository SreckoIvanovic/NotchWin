using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin;

/// <summary>
/// What people chose in the settings. The file has it by name, so it can be read and changed by hand, and a name that this
/// version doesn't know is skipped instead of making the file useless.
/// </summary>
internal static class Choices
{
    public static Theme ThemeOf(Settings settings) => Known<Theme>([settings.Theme]).FirstOrDefault(Theme.Black);

    /// <summary>All tabs from left to right, the hidden ones as well.</summary>
    public static List<NotchTab> TabOrder(Settings settings) => Known<NotchTab>(settings.Tabs).Union(Enum.GetValues<NotchTab>()).ToList();

    /// <summary>The tabs that there are. Without any the notch would have nothing to open.</summary>
    public static List<NotchTab> ShownTabs(Settings settings)
    {
        var order = TabOrder(settings);
        var shown = order.Except(Known<NotchTab>(settings.HiddenTabs)).ToList();
        return shown.Count > 0 ? shown : order;
    }

    /// <summary>Null as long as people haven't chosen what the closed notch shows.</summary>
    public static List<PillMark>? PillMarks(Settings settings) => settings.ClosedNotch == null ? null : Known<PillMark>(settings.ClosedNotch).Distinct().ToList();

    public static bool IsInPill(IReadOnlyCollection<PillMark>? chosen, PillMark mark, bool hasBattery) => chosen?.Contains(mark) ?? mark switch
    {
        PillMark.Battery => hasBattery,
        PillMark.Date => !hasBattery,
        PillMark.Clock or PillMark.Weather => true,
        _ => false,
    };

    private static IEnumerable<T> Known<T>(IEnumerable<string?>? names) where T : struct, Enum =>
        from name in names ?? []
        from value in Enum.GetValues<T>()
        where value.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)
        select value;
}
