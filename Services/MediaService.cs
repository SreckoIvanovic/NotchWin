using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace NotchWin.Services;

public sealed class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _mgr;
    private GlobalSystemMediaTransportControlsSession? _session;

    public event Action? Changed;

    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    public bool Playing { get; private set; }
    public double Speed { get; private set; } = 1;
    public bool HasSession => _session != null;
    public BitmapImage? Art { get; private set; }
    public bool Shuffle { get; private set; }
    public Windows.Media.MediaPlaybackAutoRepeatMode Repeat { get; private set; }
    public bool CanShuffle { get; private set; }
    public bool CanRepeat { get; private set; }
    public bool CanSeek { get; private set; }

    public async Task InitAsync()
    {
        try
        {
            _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _mgr.CurrentSessionChanged += (_, _) => Hook();
            Hook();
        }
        catch (Exception ex) { Log.Error("Windows doesn't report what is playing", ex); }
    }

    private void Hook()
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnChanged;
            _session.PlaybackInfoChanged -= OnChanged;
        }
        _session = _mgr?.GetCurrentSession();
        if (_session != null)
        {
            _session.MediaPropertiesChanged += OnChanged;
            _session.PlaybackInfoChanged += OnChanged;
        }
        _ = RefreshAsync();
    }

    private void OnChanged(GlobalSystemMediaTransportControlsSession s, object a) => _ = RefreshAsync();

    private async Task RefreshAsync()
    {
        try
        {
            var s = _session;
            if (s == null)
            {
                Title = Artist = "";
                Playing = false;
                Art = null;
            }
            else
            {
                var props = await s.TryGetMediaPropertiesAsync();
                Title = props.Title ?? "";
                Artist = props.Artist ?? "";
                var info = s.GetPlaybackInfo();
                Playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                Speed = info.PlaybackRate is > 0 and var rate ? rate : 1;
                Shuffle = info.IsShuffleActive ?? false;
                Repeat = info.AutoRepeatMode ?? Windows.Media.MediaPlaybackAutoRepeatMode.None;
                CanShuffle = info.Controls.IsShuffleEnabled;
                CanRepeat = info.Controls.IsRepeatEnabled;
                CanSeek = info.Controls.IsPlaybackPositionEnabled;
                Art = await ImageUtil.LoadAsync(props.Thumbnail, maxPixels: 400);
            }
        }
        catch (Exception ex) { Log.Error("The track could not be read", ex); }
        Changed?.Invoke();
    }

    /// <summary>Zero length when the player doesn't report one, e.g. for a live stream.</summary>
    public (TimeSpan Position, TimeSpan Length) Timeline()
    {
        try
        {
            if (_session?.GetTimelineProperties() is not { } t) return default;
            var length = t.EndTime - t.StartTime;
            return (PositionNow(t.Position - t.StartTime, length, t.LastUpdatedTime, DateTimeOffset.Now, Playing ? Speed : 0), length);
        }
        catch (Exception ex)
        {
            Log.Error("The position could not be read", ex);
            return default;
        }
    }

    /// <summary>Players report the position only now and then; in between it moves on at the playback speed.</summary>
    internal static TimeSpan PositionNow(TimeSpan reported, TimeSpan length, DateTimeOffset reportedAt, DateTimeOffset now, double speed)
    {
        // Some players never say when they reported it (the time stays in 1601), so it can't be carried on
        var sinceThen = reportedAt.Year > 2000 && now > reportedAt ? now - reportedAt : TimeSpan.Zero;
        var position = reported + sinceThen * speed;
        return position > length ? length : position < TimeSpan.Zero ? TimeSpan.Zero : position;
    }

    public void ToggleShuffle() => _ = _session?.TryChangeShuffleActiveAsync(!Shuffle);

    public void CycleRepeat()
    {
        var next = Repeat switch
        {
            Windows.Media.MediaPlaybackAutoRepeatMode.None => Windows.Media.MediaPlaybackAutoRepeatMode.List,
            Windows.Media.MediaPlaybackAutoRepeatMode.List => Windows.Media.MediaPlaybackAutoRepeatMode.Track,
            _ => Windows.Media.MediaPlaybackAutoRepeatMode.None,
        };
        _ = _session?.TryChangeAutoRepeatModeAsync(next);
    }

    public void Seek(TimeSpan position)
    {
        try
        {
            var tl = _session?.GetTimelineProperties();
            if (tl == null) return;
            _ = _session!.TryChangePlaybackPositionAsync((tl.StartTime + position).Ticks);
        }
        catch (Exception ex) { Log.Error("The player didn't accept a command", ex); }
    }

    public void PlayPause() => _ = _session?.TryTogglePlayPauseAsync();
    public void Next() => _ = _session?.TrySkipNextAsync();
    public void Previous() => _ = _session?.TrySkipPreviousAsync();
}
