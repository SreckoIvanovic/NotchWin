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
}
