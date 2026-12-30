using NotchWin.Services;

namespace NotchWin;

/// <summary>
/// What people chose in the settings. The file has it by name, so it can be read and changed by hand, and a name that this
/// version doesn't know is skipped instead of making the file useless.
/// </summary>
internal static class Choices
{
    public static Theme ThemeOf(Settings settings) => Known<Theme>([settings.Theme]).FirstOrDefault(Theme.Black);

    private static IEnumerable<T> Known<T>(IEnumerable<string?>? names) where T : struct, Enum =>
        from name in names ?? []
        from value in Enum.GetValues<T>()
        where value.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)
        select value;
}
