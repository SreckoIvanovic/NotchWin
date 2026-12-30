using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class MusicView : UserControl
{
    private static readonly Geometry PlayShape = Shape("M5.6,3.8 L16,10 L5.6,16.2 Z"), PauseShape = Shape("M5.4,4 H7 V16 H5.4 Z M13,4 H14.6 V16 H13 Z");

    private TimeSpan _position, _length;
    private bool _idle = true;

    public event Action? PlayPause, Next, Previous, Shuffle, Repeat;
    public event Action<TimeSpan>? Seek;

    public MusicView()
    {
        InitializeComponent();
        Position.Moved += part => PositionText.Text = Formatting.Duration(_length * part);
        Position.Released += part => Seek?.Invoke(_length * part);
    }

    private static Geometry Shape(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    /// <param name="playOpens">Whether Play opens the player that was used last.</param>
    public void Show(NowPlaying track, Brush accent, bool playOpens)
    {
        // Everything keeps its place while there is no music, so nothing jumps when it starts
        _idle = !track.HasTrack && !track.Playing;
        TitleText.Text = _idle ? "Not playing" : track.Title.Length == 0 && (track.HasTrack || track.Unnamed) ? "Unknown title" : track.Title;
        Palette.Paint(TitleText, TextBlock.ForegroundProperty, _idle ? Tone.Ash : Tone.Ink);
        ArtistText.Text = track.Artist;

        PlayIcon.Data = track.Playing ? PauseShape : PlayShape;
        PlayButton.IsEnabled = playOpens || !_idle || track.App.Length > 0;
        PlayButton.ToolTip = playOpens ? "Open the last player" : null;
        AutomationProperties.SetName(PlayButton, playOpens ? "Open the last player" : track.Playing ? "Pause" : "Play");
        PreviousButton.IsEnabled = NextButton.IsEnabled = !_idle;

        void Toggle(Button button, UIElement dot, bool on, bool possible)
        {
            if (on) button.Foreground = accent;
            else Palette.Paint(button, ForegroundProperty, Tone.Ash);
            ((System.Windows.Shapes.Ellipse)dot).Fill = accent;
            dot.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            button.IsEnabled = possible;
        }
        Toggle(ShuffleButton, ShuffleDot, track.Shuffle, track.CanShuffle);
        Toggle(RepeatButton, RepeatDot, track.Repeat != RepeatMode.Off, track.CanRepeat);
        RepeatIcon.Text = track.Repeat == RepeatMode.One ? "\uE8ED" : "\uE8EE";
        Position.IsEnabled = track.CanSeek;
        Times.Opacity = _idle ? 0.6 : 1;
        ShowTime(_position, _length);
    }

    /// <param name="length">Zero when it isn't known, e.g. for a live stream.</param>
    public void ShowTime(TimeSpan position, TimeSpan length)
    {
        (_position, _length) = (position, length);
        if (Position.Dragging) return;
        bool known = length > TimeSpan.Zero;
        Position.Value = known && !_idle ? position / length : 0;
        PositionText.Text = _idle ? "--:--" : Formatting.Duration(position);
        LengthText.Text = _idle ? "--:--" : known ? Formatting.Duration(length) : "Live";
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => PlayPause?.Invoke();
    private void Next_Click(object sender, RoutedEventArgs e) => Next?.Invoke();
    private void Previous_Click(object sender, RoutedEventArgs e) => Previous?.Invoke();
    private void Shuffle_Click(object sender, RoutedEventArgs e) => Shuffle?.Invoke();
    private void Repeat_Click(object sender, RoutedEventArgs e) => Repeat?.Invoke();
}
