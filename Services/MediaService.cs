using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace NotchWin.Services;

public enum RepeatMode { Off, All, One }

/// <summary>What is playing. It is replaced as a whole and never changed, so it is consistent on every thread.</summary>
public sealed record NowPlaying
{
    public static readonly NowPlaying Nothing = new();

    /// <summary>What Windows calls the program it plays in (its AppUserModelID); empty when there is none.</summary>
    public string App { get; init; } = "";

    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";

    /// <summary>The player has had time to say what it plays, and didn't.</summary>
    public bool Unnamed { get; init; }

    public BitmapSource? Cover { get; init; }

    /// <summary>The color that stands out on the cover; null without a cover or when it has none.</summary>
    public Color? Accent { get; init; }

    public bool Playing { get; init; }
    public double Speed { get; init; } = 1;
    public bool Shuffle { get; init; }
    public RepeatMode Repeat { get; init; }
    public bool CanShuffle { get; init; }
    public bool CanRepeat { get; init; }
    public bool CanSeek { get; init; }

    public bool HasTrack => Title.Length > 0 || Artist.Length > 0;

    /// <summary>
    /// Whether Play is better off opening the player that was used last. Windows can report one that has nothing to go on
    /// with: the Store is there after every clip on one of its pages.
    /// </summary>
    /// <param name="last">From <see cref="Apps.FindAsync"/>, or empty.</param>
    public bool PlayOpens(string last) =>
        !HasTrack && !Playing && last.Length > 0 && (App.Length == 0 || !last.EndsWith(App, StringComparison.OrdinalIgnoreCase));
}

public sealed class MediaService
{
    private readonly object _gate = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private volatile Session? _session;
    private volatile Jump? _jump;
    private int _trackRequest;

    /// <summary>Where people have moved the song to, and when.</summary>
    private sealed record Jump(TimeSpan Position, DateTimeOffset At);

    private static readonly TimeSpan JumpPatience = TimeSpan.FromSeconds(10);

    /// <summary>Between two songs, and right after the first one starts, players can have nothing to say for a moment.</summary>
    internal TimeSpan NamePatience { get; init; } = TimeSpan.FromSeconds(1.5);

    /// <summary>Raised on any thread.</summary>
    public event Action? Changed;

    public NowPlaying Current { get; private set; } = NowPlaying.Nothing;

    public async Task InitAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (m, _) => Follow(m.GetCurrentSession());
            Follow(_manager.GetCurrentSession());
        }
        catch (Exception ex) { Log.Error("Windows doesn't report what is playing", ex); }
    }

    private void Follow(Session? session)
    {
        lock (_gate)
        {
            if (_session is { } old)
            {
                old.MediaPropertiesChanged -= OnTrackChanged;
                old.PlaybackInfoChanged -= OnPlaybackChanged;
            }
            _session = session;
            _jump = null;
            if (session != null)
            {
                session.MediaPropertiesChanged += OnTrackChanged;
                session.PlaybackInfoChanged += OnPlaybackChanged;
            }
        }

        ReadPlayback();
        ReadTrack(newPlayer: true);
    }

    // A player can still report something after people have moved on to another one. What counts is the one followed now
    private void OnTrackChanged(Session s, MediaPropertiesChangedEventArgs e) => ReadTrack();
    private void OnPlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => ReadPlayback();

    private void ReadTrack(bool newPlayer = false)
    {
        if (_session is not { } s)
        {
            Interlocked.Increment(ref _trackRequest); // a cover that is still loading comes too late
            Update(_ => NowPlaying.Nothing);
            return;
        }
        _ = ShowTrackAsync(async () =>
        {
            var p = await s.TryGetMediaPropertiesAsync();
            return new(s.SourceAppUserModelId ?? "", p.Title ?? "", p.Artist ?? "", () => ImageUtil.LoadAsync(p.Thumbnail, maxPixels: 400));
        }, newPlayer);
    }

    /// <summary>What a player says about its song. The cover is only loaded when it is needed.</summary>
    internal sealed record Report(string App, string Title, string Artist, Func<Task<BitmapImage?>> LoadCover);

    /// <summary>
    /// Players report several changes in a row, and a cover can take a while to load. Only the latest request counts, so
    /// skipping quickly never ends with one song's title next to another one's cover.
    /// </summary>
    /// <param name="newPlayer">Whether what is known so far is from another one.</param>
    internal async Task ShowTrackAsync(Func<Task<Report>> read, bool newPlayer = false)
    {
        int request = Interlocked.Increment(ref _trackRequest);
        bool Outdated() => request != Volatile.Read(ref _trackRequest);
        try
        {
            var (app, title, artist, loadCover) = await read();
            bool unnamed = title.Length + artist.Length == 0;
            if (unnamed)
            {
                if (newPlayer && !Outdated()) Update(c => c with { App = app, Title = "", Artist = "", Unnamed = false, Cover = null, Accent = null });
                await Task.Delay(NamePatience);
            }
            if (Outdated()) return;
            if (Current.Title != title || Current.Artist != artist) _jump = null; // it was in the last song
            Update(c => c with { App = app, Title = title, Artist = artist, Unnamed = unnamed });

            var cover = await loadCover();
            if (Outdated()) return;
            var accent = cover == null ? null : CoverColor.From(cover);
            Update(c => c with { Cover = cover, Accent = accent });
        }
        catch (Exception ex) { Log.Error("The track could not be read", ex); }
    }

    private void ReadPlayback()
    {
        if (_session is not { } s) return;
        try
        {
            var i = s.GetPlaybackInfo();
            Update(c => _session != s ? c : c with
            {
                App = c.HasTrack ? c.App : s.SourceAppUserModelId ?? "", // it changes together with the song
                Playing = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Speed = i.PlaybackRate is > 0 and var rate ? rate : 1,
                Shuffle = i.IsShuffleActive ?? false,
                Repeat = i.AutoRepeatMode switch
                {
                    MediaPlaybackAutoRepeatMode.List => RepeatMode.All,
                    MediaPlaybackAutoRepeatMode.Track => RepeatMode.One,
                    _ => RepeatMode.Off,
                },
                CanShuffle = i.Controls.IsShuffleEnabled,
                CanRepeat = i.Controls.IsRepeatEnabled,
                CanSeek = i.Controls.IsPlaybackPositionEnabled,
            });
        }
        catch (Exception ex) { Log.Error("The playback state could not be read", ex); }
    }

    private void Update(Func<NowPlaying, NowPlaying> change)
    {
        lock (_gate)
        {
            var next = change(Current);
            if (next == Current) return;
            Current = next;
        }
        Changed?.Invoke();
    }

    /// <summary>Zero length when the player doesn't report one, e.g. for a live stream.</summary>
    public (TimeSpan Position, TimeSpan Length) Timeline()
    {
        try
        {
            if (_session?.GetTimelineProperties() is not { } t) return default;
            var length = t.EndTime - t.StartTime;
            var now = DateTimeOffset.Now;
            double speed = Current is { Playing: true } track ? track.Speed : 0;
            var position = _jump is { } jump && IsJumping(jump.At, t.LastUpdatedTime, now)
                ? PositionNow(jump.Position, length, jump.At, now, speed)
                : PositionNow(t.Position - t.StartTime, length, t.LastUpdatedTime, now, speed);
            return (position, length);
        }
        catch (Exception ex)
        {
            Log.Error("The position could not be read", ex);
            return default;
        }
    }

    /// <summary>
    /// Some players take six seconds to say that they have jumped, and what others say right after can still be the old
    /// position. The bar would go back to it, so for a while it stays where people have put it.
    /// </summary>
    internal static bool IsJumping(DateTimeOffset jumpedAt, DateTimeOffset reportedAt, DateTimeOffset now) =>
        reportedAt < jumpedAt + TimeSpan.FromSeconds(1) && now < jumpedAt + JumpPatience;

    /// <summary>Players report the position only now and then; in between it moves on at the playback speed.</summary>
    internal static TimeSpan PositionNow(TimeSpan reported, TimeSpan length, DateTimeOffset reportedAt, DateTimeOffset now, double speed)
    {
        // Some players never say when they reported it (the time stays in 1601), so it can't be carried on
        var sinceThen = reportedAt.Year > 2000 && now > reportedAt ? now - reportedAt : TimeSpan.Zero;
        var position = reported + sinceThen * speed;
        return position > length ? length : position < TimeSpan.Zero ? TimeSpan.Zero : position;
    }

    public void ToggleShuffle() => Try(s => _ = s.TryChangeShuffleActiveAsync(!Current.Shuffle));

    public void CycleRepeat() => Try(s => _ = s.TryChangeAutoRepeatModeAsync(Current.Repeat switch
    {
        RepeatMode.Off => MediaPlaybackAutoRepeatMode.List,
        RepeatMode.All => MediaPlaybackAutoRepeatMode.Track,
        _ => MediaPlaybackAutoRepeatMode.None,
    }));

    public void Seek(TimeSpan position)
    {
        _jump = new Jump(position, DateTimeOffset.Now);
        Try(s => _ = s.TryChangePlaybackPositionAsync((s.GetTimelineProperties().StartTime + position).Ticks));
    }

    public void PlayPause() => Try(s => _ = s.TryTogglePlayPauseAsync());
    public void Next() => Try(s => _ = s.TrySkipNextAsync());
    public void Previous() => Try(s => _ = s.TrySkipPreviousAsync());

    private void Try(Action<Session> command)
    {
        if (_session is not { } s) return;
        try { command(s); }
        catch (Exception ex) { Log.Error("The player didn't accept a command", ex); }
    }
}
