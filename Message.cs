using NotchWin.Controls;
using NotchWin.Views;

namespace NotchWin;

/// <summary>Something short that the closed notch says for a moment, like how loud it is now.</summary>
/// <param name="Icon">A letter of the icon font.</param>
/// <param name="Value">What stands at the other end.</param>
internal sealed record Message(string Icon, string Title, string Value = "")
{
    public Tone IconTone { get; init; } = Tone.Ink;
    public Tone ValueTone { get; init; } = Tone.Ink;

    /// <summary>How full a battery is that is drawn in place of the icon, with the charger plugged in.</summary>
    public int? Battery { get; init; }

    /// <summary>How full a bar in front of the value is, 0 to 1.</summary>
    public double? Bar { get; init; }

    /// <summary>How full a ring behind the value is, 0 to 1.</summary>
    public double? Ring { get; init; }

    /// <summary>The color of the bar or the ring.</summary>
    public Tone LevelTone { get; init; } = Tone.Ink;

    /// <summary>The charger was plugged in.</summary>
    public static Message Power(int percent, bool charging) =>
        new("", SystemView.Describe(pluggedIn: true, charging, percent, timeLeft: null), percent + "%") { Battery = percent, ValueTone = Tone.GreenText };

    /// <param name="percent">How full they are. Null when they don't say.</param>
    public static Message Headphones(string name, int? percent)
    {
        var message = new Message("\uE7F6", name.Length > 0 ? name : "Headphones");
        if (percent is not { } p) return message;
        bool low = p <= BatteryIcon.LowPercent;
        return message with { Value = p + "%", ValueTone = low ? Tone.Alert : Tone.GreenText, Ring = p / 100.0, LevelTone = low ? Tone.Alert : Tone.Green };
    }

    /// <param name="level">0 to 1.</param>
    public static Message Volume(double level, bool muted) =>
        new(SystemView.VolumeIcon(level, muted), "Volume", muted ? "Off" : Math.Round(level * 100).ToString("0")) { Bar = level, LevelTone = muted ? Tone.Muted : Tone.Ink };

    /// <param name="value">Until when, or that it is over.</param>
    public static Message KeepAwake(string value) => new("\uEC32", "Keep awake", value) { IconTone = Tone.Orange, ValueTone = Tone.OrangeText };
}
