using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using NotchWin.Controls;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class SystemView : UserControl
{
    /// <summary>0 to 1.</summary>
    public event Action<double>? VolumeChanged, BrightnessChanged;
    public event Action? MuteToggled;

    public SystemView()
    {
        InitializeComponent();
        Volume.Moved += v => { Volume.Off = false; ShowVolumeIcon(); VolumeChanged?.Invoke(v); };
        Volume.IconClicked += () => MuteToggled?.Invoke();
        Brightness.Moved += v => BrightnessChanged?.Invoke(v);
        ShowVolumeIcon();
    }

    /// <param name="saver">Whether Windows is saving the battery.</param>
    public void Show(SystemStats s, bool saver = false)
    {
        CpuText.Text = s.CpuPercent + "%";
        CpuLine.Show(s.CpuHistory, SystemStats.HistorySeconds);

        MemoryText.Text = s.RamPercent + "%";
        MemoryMeter.Show(s.RamPercent / 100.0, Tone.Iris);
        MemoryDetail.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} of {1:0} GB", s.MemUsedGB, s.MemTotalGB);

        bool battery = s.BatteryPercent >= 0;
        Battery.Visibility = battery ? Visibility.Visible : Visibility.Collapsed;
        BatteryGap.Width = new GridLength(battery ? 30 : 0);
        BatteryColumn.Width = battery ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (!battery) return;
        BatteryText.Text = s.BatteryPercent + "%";
        bool low = !s.Charging && s.BatteryPercent <= BatteryIcon.LowPercent;
        BatteryMeter.Show(s.BatteryPercent / 100.0, saver ? Tone.Yellow : low ? Tone.Alert : Tone.Green);
        BatteryDetail.Text = Describe(s.PluggedIn, s.Charging, s.BatteryPercent, s.TimeLeft);
    }

    internal static string Describe(bool pluggedIn, bool charging, int percent, TimeSpan? timeLeft)
    {
        if (pluggedIn) return charging ? "Charging" : percent >= 99 ? "Fully charged" : "Plugged in";
        if (timeLeft is not { TotalMinutes: >= 1 and var minutes }) return "On battery";
        // Hours ahead nobody knows it to the minute, and a number that never stands still is hard to read
        int m = minutes < 60 ? (int)minutes : (int)Math.Round(minutes / 5) * 5;
        return m < 60 ? $"{m} min left" : m % 60 == 0 ? $"{m / 60} h left" : $"{m / 60} h {m % 60} min left";
    }

    /// <param name="level">0 to 1.</param>
    public void ShowVolume(double level, bool muted)
    {
        if (Volume.Dragging) return;
        Volume.Value = level;
        Volume.Off = muted;
        ShowVolumeIcon();
    }

    private void ShowVolumeIcon() => Volume.Icon = VolumeIcon(Volume.Value, Volume.Off);

    /// <param name="level">0 to 1.</param>
    internal static string VolumeIcon(double level, bool muted) =>
        muted ? "\uE74F" : level switch { <= 0 => "\uE992", < 0.34 => "\uE993", < 0.67 => "\uE994", _ => "\uE995" };

    /// <param name="percent">Null hides it, for displays whose brightness can't be changed from here.</param>
    public void ShowBrightness(int? percent)
    {
        Brightness.Visibility = percent == null ? Visibility.Collapsed : Visibility.Visible;
        BrightnessGap.Width = new GridLength(percent == null ? 0 : 12);
        BrightnessColumn.Width = percent == null ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        if (percent is { } p && !Brightness.Dragging) Brightness.Value = p / 100.0;
    }
}
