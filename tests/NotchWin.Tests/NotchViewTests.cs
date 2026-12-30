using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Views;

namespace NotchWin.Tests;

/// <summary>The real notch, stepped by hand and without a window.</summary>
[Collection(WpfThread.Name)]
public class NotchViewTests(WpfThread wpf)
{
    [Fact]
    public void A_touchpad_does_not_race_through_the_months() => wpf.Run(() =>
    {
        var calendar = new CalendarView();
        calendar.Show(new DateTime(2026, 12, 30, 9, 41, 0));
        string Scroll(int delta)
        {
            calendar.Days.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.MouseWheelEvent });
            return calendar.MonthText.Text;
        }

        Assert.Equal("December 2026", Scroll(-30));
        Assert.Equal("December 2026", Scroll(-60));
        Assert.Equal("January 2027", Scroll(-30));
        Assert.Equal("November 2026", Scroll(240));
        calendar.BackToToday();
        Assert.Equal("December 2026", calendar.MonthText.Text);
    });

    [Theory]
    [InlineData("Photo.jpg", "Photo.jpg")]
    [InlineData("A really long name of a document.docx", ".docx")]
    [InlineData("WWWWWWWWWWWWWWWWWWWWWWWW", "W")]
    [InlineData("archive.with-a-very-long-extension-for-some-reason", "reason")]
    public void Long_file_names_keep_their_end(string name, string end)
    {
        var s = ShelfItem.Shorten(name, 71);

        Assert.EndsWith(end, s);
        Assert.StartsWith(name[..1], s);
        Assert.True(s == name || s.Contains('…'));
        var text = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ink.Regular, 11, Brushes.White, 1);
        Assert.True(text.Width <= 80, $"{s}: {text.Width}");
    }

    [Theory]
    [InlineData(@"C:\Users\Me\Photo.jpg", "Photo.jpg")]
    [InlineData(@"C:\Users\Me\Folder\", "Folder")]
    [InlineData(@"D:\", @"D:\")]
    public void Drives_and_folders_have_a_name_on_the_shelf(string path, string expected) => Assert.Equal(expected, new ShelfItem(path).Name);

    [Fact]
    public void The_same_file_is_kept_only_once() => wpf.Run(() =>
    {
        var files = new FilesView();
        files.Add(new[] { @"C:\Missing\a.txt", @"c:\missing\A.TXT", @"C:\Missing\b.txt" });

        Assert.Equal(2, files.Items.Count);
    });

    [Theory]
    [InlineData(true, true, 50, null, "Charging")]
    [InlineData(true, false, 80, null, "Plugged in")]
    [InlineData(true, false, 100, null, "Fully charged")]
    [InlineData(false, false, 50, 320, "5 h 20 min left")]
    [InlineData(false, false, 10, 9, "9 min left")]
    [InlineData(false, false, 50, null, "On battery")]
    public void The_battery_says_how_it_is_doing(bool pluggedIn, bool charging, int percent, int? minutes, string expected) =>
        Assert.Equal(expected, SystemView.Describe(pluggedIn, charging, percent, minutes is { } m ? TimeSpan.FromMinutes(m) : null));

    [Theory]
    [InlineData(0, "low")]
    [InlineData(2.4, "low")]
    [InlineData(2.6, "moderate")] // shown as 3
    [InlineData(7.6, "very high")]
    [InlineData(12, "extreme")]
    public void The_uv_level_goes_with_the_number_that_is_shown(double uv, string expected) => Assert.Equal(expected, WeatherView.UvLevel(uv));

    [Theory]
    [InlineData(-40)]
    [InlineData(-15)]
    [InlineData(7.5)]
    [InlineData(50)]
    public void Every_temperature_has_a_color(double celsius) => Assert.NotEqual(default, TemperatureCurve.ColorOf(celsius));
}
