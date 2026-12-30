using System.IO;
using NotchWin.Services;

namespace NotchWin.Tests;

public sealed class ShellPictureTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("NotchWin.Tests").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public async Task Files_dropped_together_all_get_their_picture()
    {
        // While one thread waits for an icon, Windows tells the others that it isn't ready
        var files = Enumerable.Range(1, 12).Select(i => Path.Combine(_folder, $"Note {i}.txt")).ToArray();
        foreach (var file in files) File.WriteAllText(file, "A note");

        var pictures = await Task.WhenAll(files.Select(f => ShellPicture.LoadAsync(f, 128)));

        Assert.All(pictures, p => Assert.InRange(p?.PixelWidth ?? 0, 1, 128));
    }

    [Fact]
    public async Task A_file_that_is_gone_has_none() =>
        Assert.Null(await ShellPicture.LoadAsync(Path.Combine(_folder, "Gone.txt"), 128));
}
