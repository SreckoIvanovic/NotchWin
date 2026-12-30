using System.Windows;
using System.Windows.Controls;

namespace NotchWin.Views;

internal sealed partial class MessageView : UserControl
{
    private const double BarWidth = 118, TwoDigits = 16;

    public MessageView() => InitializeComponent();

    /// <summary>How full the bar or the ring is right now, 0 to 1.</summary>
    public double Level
    {
        set
        {
            Ring.Part = value;
            Filled.Width = Math.Clamp(value, 0, 1) * Bar.Width;
        }
    }

    public void Show(Message m)
    {
        Battery.Visibility = Seen(m.Battery != null);
        if (m.Battery is { } percent) Battery.Show(percent, pluggedIn: true, saver: false);
        IconText.Visibility = Seen(m.Icon.Length > 0);
        IconText.Text = m.Icon;
        Palette.Paint(IconText, TextBlock.ForegroundProperty, m.IconTone);
        TitleText.Text = m.Title;

        ValueText.Text = m.Value;
        ValueText.MinWidth = m.Bar == null ? 0 : TwoDigits;
        Palette.Paint(ValueText, TextBlock.ForegroundProperty, m.ValueTone);
        Bar.Visibility = Seen(m.Bar != null);
        ValueText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Bar.Width = BarWidth - Math.Max(0, ValueText.DesiredSize.Width - TwoDigits);
        Palette.Paint(Filled, Border.BackgroundProperty, m.LevelTone);
        Ring.Visibility = Seen(m.Ring != null);
        Ring.Color = m.LevelTone;
    }

    private static Visibility Seen(bool seen) => seen ? Visibility.Visible : Visibility.Collapsed;
}
