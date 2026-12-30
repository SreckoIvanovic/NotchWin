using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class MusicView : UserControl
{
    private static readonly Geometry PlayShape = Shape("M5.6,3.8 L16,10 L5.6,16.2 Z"), PauseShape = Shape("M5.4,4 H7 V16 H5.4 Z M13,4 H14.6 V16 H13 Z");

    private TimeSpan _length;

    public event Action? PlayPause, Next, Previous, Shuffle, Repeat;
    public event Action<TimeSpan>? Seek;

    public MusicView()
    {
        InitializeComponent();
        PlayIcon.Data = PlayShape;
        Position.Moved += part => PositionText.Text = Formatting.Duration(_length * part);
        Position.Released += part => Seek?.Invoke(_length * part);
    }

    private static Geometry Shape(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    public void Show(NowPlaying track, Brush accent)
    {
        Player.IsHitTestVisible = track.HasTrack;
        AutomationProperties.SetName(this, track.HasTrack ? "" : "Nothing playing"); // for screen readers; everyone else sees it
        if (!track.HasTrack) return; // it leaves with the last song still on it

        TitleText.Text = track.Title;
        ArtistText.Text = track.Artist;
        PlayIcon.Data = track.Playing ? PauseShape : PlayShape;
        AutomationProperties.SetName(PlayButton, track.Playing ? "Pause" : "Play");

        void Toggle(Button button, UIElement dot, bool on, bool possible)
        {
            button.Foreground = on ? accent : (Brush)FindResource("Ash");
            ((System.Windows.Shapes.Ellipse)dot).Fill = accent;
            dot.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            button.IsEnabled = possible;
        }
        Toggle(ShuffleButton, ShuffleDot, track.Shuffle, track.CanShuffle);
        Toggle(RepeatButton, RepeatDot, track.Repeat != RepeatMode.Off, track.CanRepeat);
        RepeatIcon.Text = track.Repeat == RepeatMode.One ? "\uE8ED" : "\uE8EE";
        Position.IsEnabled = track.CanSeek;
    }

    /// <summary>The player comes in once the cover has left the middle of the notch.</summary>
    /// <param name="visible">0 to 1.</param>
    public void Appear(double visible)
    {
        Player.Opacity = visible;
        Player.Visibility = visible < 0.01 ? Visibility.Hidden : Visibility.Visible;
    }

    /// <param name="length">Zero when it isn't known, e.g. for a live stream.</param>
    public void ShowTime(TimeSpan position, TimeSpan length)
    {
        _length = length;
        if (Position.Dragging) return;
        Position.Value = length > TimeSpan.Zero ? position / length : 0;
        PositionText.Text = Formatting.Duration(position);
        LengthText.Text = length > TimeSpan.Zero ? Formatting.Duration(length) : "Live";
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => PlayPause?.Invoke();
    private void Next_Click(object sender, RoutedEventArgs e) => Next?.Invoke();
    private void Previous_Click(object sender, RoutedEventArgs e) => Previous?.Invoke();
    private void Shuffle_Click(object sender, RoutedEventArgs e) => Shuffle?.Invoke();
    private void Repeat_Click(object sender, RoutedEventArgs e) => Repeat?.Invoke();
}
