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
    public void Saved_settings_are_read_back()
    {
        new Settings { AutoStart = false, AutoHide = false, City = "Čačak" }.Save(FilePath);

        var s = Settings.Load(FilePath);

        Assert.False(s.AutoStart);
        Assert.False(s.AutoHide);
        Assert.Equal("Čačak", s.City);
    }

    [Fact]
    public void Missing_values_keep_their_defaults_and_unknown_ones_are_ignored()
    {
        Write("""{ "City": "Ljubljana", "FromANewerVersion": 1 }""");

        var s = Settings.Load(FilePath);

        Assert.Equal("Ljubljana", s.City);
        Assert.True(s.AutoStart);
        Assert.True(s.AutoHide);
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
    }
}
