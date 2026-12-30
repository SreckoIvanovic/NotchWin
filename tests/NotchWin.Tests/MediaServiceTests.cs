using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NotchWin.Services;

namespace NotchWin.Tests;

public class MediaServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Theory]
    [InlineData(1.0, 40)]  // reported 10 s ago at 30 s
    [InlineData(1.5, 45)]  // a podcast at one and a half speed
    [InlineData(0.0, 30)]  // paused
    public void The_position_moves_on_between_reports(double speed, double expected) =>
        Assert.Equal(S(expected), MediaService.PositionNow(S(30), S(200), Now - S(10), Now, speed));

    [Fact]
    public void The_position_never_passes_the_end() =>
        Assert.Equal(S(200), MediaService.PositionNow(S(195), S(200), Now - S(60), Now, 1));

    [Fact]
    public void A_player_that_never_says_when_is_taken_at_its_word()
    {
        // The time stays at its zero value in 1601; it used to put every song at its end
        Assert.Equal(S(30), MediaService.PositionNow(S(30), S(200), DateTimeOffset.FromFileTime(0), Now, 1));
        Assert.Equal(S(30), MediaService.PositionNow(S(30), S(200), Now + S(5), Now, 1)); // a clock that is ahead
    }

    [Theory]
    [InlineData(-3, 0.1, true)]  // nothing new since the bar was moved
    [InlineData(-3, 6, true)]    // Windows' own player takes this long
    [InlineData(-3, 11, false)]  // it hasn't moved at all
    [InlineData(0.4, 0.5, true)] // sent while it was still jumping
    [InlineData(2, 2.1, false)]  // a new report counts
    public void The_bar_stays_where_people_put_it_until_the_player_is_there(double reported, double now, bool stays) =>
        Assert.Equal(stays, MediaService.IsJumping(Now, reportedAt: Now + S(reported), now: Now + S(now)));

    private static BitmapImage Picture(Color color)
    {
        var pixels = Enumerable.Range(0, 16).SelectMany(_ => new[] { color.B, color.G, color.R, (byte)255 }).ToArray();
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgra32, null, pixels, 16)) } };
        var stream = new MemoryStream();
        png.Save(stream);
        return ImageUtil.Decode(stream, 400);
    }

    private static Func<Task<MediaService.Report>> Song(string title, Task<BitmapImage?> cover, string artist = "Someone", string app = "Player") =>
        () => Task.FromResult(new MediaService.Report(app, title, artist, () => cover));

    [Fact]
    public async Task Skipping_quickly_does_not_mix_up_the_covers()
    {
        var media = new MediaService();
        var (red, blue) = (Picture(Colors.Red), Picture(Colors.Blue));
        var slow = new TaskCompletionSource<BitmapImage?>();

        var first = media.ShowTrackAsync(Song("First", slow.Task));
        await media.ShowTrackAsync(Song("Second", Task.FromResult<BitmapImage?>(blue)));
        slow.SetResult(red); // the first cover arrives last
        await first;

        Assert.Equal("Second", media.Current.Title);
        Assert.Same(blue, media.Current.Cover);
        Assert.True(media.Current.Accent!.Value.B == 255);
    }

    [Fact]
    public async Task A_track_without_a_cover_does_not_keep_the_last_one()
    {
        var media = new MediaService();
        await media.ShowTrackAsync(Song("With", Task.FromResult<BitmapImage?>(Picture(Colors.Red))));

        await media.ShowTrackAsync(Song("Without", Task.FromResult<BitmapImage?>(null)));

        Assert.Null(media.Current.Cover);
        Assert.Null(media.Current.Accent);
    }

    [Fact]
    public async Task The_title_does_not_wait_for_the_cover()
    {
        var media = new MediaService();
        var changes = new List<string>();
        media.Changed += () => changes.Add(media.Current.Title);

        var loading = media.ShowTrackAsync(Song("Song", new TaskCompletionSource<BitmapImage?>().Task));

        Assert.False(loading.IsCompleted);
        Assert.Equal(new[] { "Song" }, changes);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Between_two_songs_the_first_one_stays()
    {
        var media = new MediaService { NamePatience = TimeSpan.FromMilliseconds(100) };
        await media.ShowTrackAsync(Song("First", Task.FromResult<BitmapImage?>(null)));

        var gap = media.ShowTrackAsync(Song("", Task.FromResult<BitmapImage?>(null), artist: ""));
        Assert.Equal("First", media.Current.Title);
        await media.ShowTrackAsync(Song("Second", Task.FromResult<BitmapImage?>(null)));
        await gap;

        Assert.Equal("Second", media.Current.Title);
    }

    [Fact]
    public async Task A_player_that_has_nothing_to_say_does_not_keep_the_song_of_another_one()
    {
        var media = new MediaService { NamePatience = TimeSpan.FromMilliseconds(100) };
        await media.ShowTrackAsync(Song("Song", Task.FromResult<BitmapImage?>(Picture(Colors.Red))));

        var other = media.ShowTrackAsync(Song("", Task.FromResult<BitmapImage?>(null), artist: "", app: "Other"), newPlayer: true);
        Assert.Equal(new NowPlaying { App = "Other" }, media.Current);
        await other;

        Assert.True(media.Current is { HasTrack: false, Unnamed: true, App: "Other" });
    }

    [Theory]
    [InlineData("", "", false, false)]                                    // there is nothing to open
    [InlineData("", "Chrome", false, true)]
    [InlineData("Store_abc!App", "Chrome", false, true)]                  // it has nothing to go on with
    [InlineData("Store_abc!App", "Chrome", true, false)]                  // but this can be stopped
    [InlineData("Chrome", "Chrome", false, false)]                        // it is open already
    [InlineData("Spotify.exe", @"C:\Programs\spotify.exe", false, false)]
    public void Play_opens_the_last_player_only_when_there_is_nothing_else_to_do(string app, string last, bool playing, bool opens)
    {
        Assert.Equal(opens, new NowPlaying { App = app, Playing = playing }.PlayOpens(last));
        Assert.False(new NowPlaying { App = app, Playing = playing, Title = "Song" }.PlayOpens(last));
    }

    [Fact]
    public async Task The_same_track_again_is_no_change()
    {
        var media = new MediaService();
        var cover = Picture(Colors.Red);
        await media.ShowTrackAsync(Song("Song", Task.FromResult<BitmapImage?>(cover)));
        int changes = 0;
        media.Changed += () => changes++;

        await media.ShowTrackAsync(Song("Song", Task.FromResult<BitmapImage?>(cover)));

        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(1200, 800, 600, 400)] // the shorter side counts, because a cover is cropped to a square
    [InlineData(800, 1200, 400, 600)]
    [InlineData(300, 300, 300, 300)]
    public void Large_covers_are_scaled_down_while_they_load(int width, int height, int expectedWidth, int expectedHeight)
    {
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, new byte[width * height * 3], width * 3)) } };
        using var stream = new MemoryStream();
        png.Save(stream);

        var image = ImageUtil.Decode(stream, maxPixels: 400);

        Assert.Equal((expectedWidth, expectedHeight), (image.PixelWidth, image.PixelHeight));
        Assert.True(image.IsFrozen);
    }
}
