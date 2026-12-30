using System.IO;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>Every test uses its own temporary folder, never the real settings of the person running them.</summary>
public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "NotchWin.Tests", Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, json);
    }

    [Fact]
    public void First_start_uses_defaults_and_creates_the_file()
    {
        var s = Settings.Load(FilePath);

        Assert.True(s.AutoStart);
        Assert.True(s.AutoHide);
        Assert.Equal("", s.City);
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Only_the_very_first_start_is_the_first()
    {
        Assert.True(Settings.Load(FilePath).FirstRun);
        Assert.False(Settings.Load(FilePath).FirstRun);
        Assert.DoesNotContain("FirstRun", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Saved_settings_are_read_back()
    {
        new Settings { AutoStart = false, AutoHide = false, Banners = false, Messages = false, TimerMinutes = 40, AwakeMinutes = 120, MusicInPill = false, Fahrenheit = true, City = "Čačak", LastPlayer = "Chrome", SaverLevel = 30, Theme = "Light", Tabs = new[] { "Files", "Music" }, HiddenTabs = new[] { "System" }, ClosedNotch = new[] { "Clock", "Date" } }.Save(FilePath);

        var s = Settings.Load(FilePath);

        Assert.False(s.AutoStart);
        Assert.False(s.AutoHide);
        Assert.False(s.Banners);
        Assert.False(s.Messages);
        Assert.Equal((40, 120), (s.TimerMinutes, s.AwakeMinutes));
        Assert.False(s.MusicInPill);
        Assert.True(s.Fahrenheit);
        Assert.Equal("Čačak", s.City);
        Assert.Equal("Chrome", s.LastPlayer);
        Assert.Equal(30u, s.SaverLevel);
        Assert.Equal("Light", s.Theme);
        Assert.Equal(new[] { "Files", "Music" }, s.Tabs);
        Assert.Equal(new[] { "System" }, s.HiddenTabs);
        Assert.Equal(new[] { "Clock", "Date" }, s.ClosedNotch);
    }

    [Fact]
    public void Saving_leaves_only_the_settings_behind()
    {
        new Settings { City = "Maribor" }.Save(FilePath);
        new Settings { City = "Graz" }.Save(FilePath);

        Assert.Equal(new[] { FilePath }, Directory.GetFiles(_dir));
    }

    [Fact]
    public void A_save_that_fails_keeps_what_was_there()
    {
        new Settings { City = "Maribor" }.Save(FilePath);
        var log = new List<string>();

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            new Settings { City = "Graz" }.Save(FilePath, log.Add);

        Assert.Single(log);
        Assert.Equal("Maribor", Settings.Load(FilePath).City);
    }

    [Fact]
    public void Missing_values_keep_their_defaults_and_unknown_ones_are_ignored()
    {
        Write("""{ "City": "Ljubljana", "FromANewerVersion": 1 }""");

        var s = Settings.Load(FilePath);

        Assert.Equal("Ljubljana", s.City);
        Assert.True(s.AutoStart);
        Assert.True(s.AutoHide);
        Assert.True(s.Banners);
        Assert.True(s.MusicInPill);
        Assert.Null(s.Fahrenheit); // goes by the country
        Assert.Equal("", s.LastPlayer);
        Assert.Null(s.SaverLevel);
        Assert.Equal("Black", s.Theme);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "City": "Maribor" """)]
    public void An_unreadable_file_falls_back_to_defaults(string content)
    {
        Write(content);

        var s = Settings.Load(FilePath);

        Assert.True(s.AutoStart);
        Assert.Equal("", s.City);
        Assert.Equal(content, File.ReadAllText(FilePath));
    }

    [Fact]
    public void A_typo_survives_the_next_save_as_a_copy()
    {
        const string typo = """{ "AutoHide": false, "City": "Maribor }""";
        Write(typo);
        var log = new List<string>();

        var s = Settings.Load(FilePath, log.Add);
        s.AutoHide = false;
        s.Save(FilePath);

        Assert.Equal(typo, File.ReadAllText(Settings.InvalidCopyPath(FilePath)));
        Assert.False(Settings.Load(FilePath).AutoHide);
        Assert.Single(log);
    }

    [Fact]
    public void A_change_keeps_edits_made_by_hand_while_running()
    {
        var s = Settings.Load(FilePath);
        Write("""{ "AutoStart": false, "Banners": false, "MusicInPill": false, "Fahrenheit": true, "City": "Maribor", "LastPlayer": "Chrome", "SaverLevel": 20, "Theme": "Cover", "Tabs": ["Files"], "HiddenTabs": ["Music"], "ClosedNotch": [] }""");

        s.Change(FilePath, x => x.AutoHide = false);

        foreach (var result in new[] { s, Settings.Load(FilePath) })
        {
            Assert.False(result.AutoStart);
            Assert.False(result.AutoHide);
            Assert.False(result.Banners);
            Assert.False(result.MusicInPill);
            Assert.True(result.Fahrenheit);
            Assert.Equal("Maribor", result.City);
            Assert.Equal("Chrome", result.LastPlayer);
            Assert.Equal(20u, result.SaverLevel);
            Assert.Equal("Cover", result.Theme);
            Assert.Equal(new[] { "Files" }, result.Tabs);
            Assert.Equal(new[] { "Music" }, result.HiddenTabs);
            Assert.Empty(result.ClosedNotch!); // people can choose to see nothing
        }
    }

    [Fact]
    public void A_change_over_a_typo_keeps_the_running_settings_and_a_copy()
    {
        const string typo = """{ "City": "Graz """;
        var s = new Settings { City = "Maribor" };
        Write(typo);

        s.Change(FilePath, x => x.AutoHide = false);

        Assert.Equal("Maribor", Settings.Load(FilePath).City);
        Assert.Equal(typo, File.ReadAllText(Settings.InvalidCopyPath(FilePath)));
    }

    [Fact]
    public void A_change_creates_a_missing_file()
    {
        new Settings().Change(FilePath, x => x.City = "Beč");

        Assert.Equal("Beč", Settings.Load(FilePath).City);
    }

    [Fact]
    public void A_locked_file_is_left_alone()
    {
        const string json = """{ "City": "Maribor" }""";
        Write(json);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal("", Settings.Load(FilePath).City);

        Assert.Equal(json, File.ReadAllText(FilePath));
        Assert.False(File.Exists(Settings.InvalidCopyPath(FilePath)));
    }

    [Fact]
    public void An_error_that_keeps_coming_is_logged_once()
    {
        string what = "Test " + Guid.NewGuid();
        Assert.True(Log.IsNew(what, "offline"));
        Assert.False(Log.IsNew(what, "offline"));
        Assert.True(Log.IsNew(what, "timeout"));
        Assert.True(Log.IsNew(what, "offline"));
    }

    [Fact]
    public void Starting_at_sign_in_is_told_apart_from_starting_it_by_hand()
    {
        Assert.True(AutoStart.StartedThis(new[] { "--autostart" }));
        Assert.False(AutoStart.StartedThis(Array.Empty<string>()));
    }

    [Fact]
    public void A_valid_file_leaves_no_copy()
    {
        Write("""{ "City": "Maribor" }""");

        Assert.Equal("Maribor", Settings.Load(FilePath).City);

        Assert.False(File.Exists(Settings.InvalidCopyPath(FilePath)));
    }
}
