using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NotchWin.Controls;

namespace NotchWin.Views;

/// <param name="On">Null when there is nothing to switch.</param>
/// <param name="Text">What the switch says under its name.</param>
internal readonly record struct SwitchState(bool? On, string Text)
{
    public const string NoEnd = "∞";

    /// <summary>For how long it is on, if people can choose that.</summary>
    public string Length { get; init; } = "";

    /// <param name="missing">Why there is nothing to switch.</param>
    public static SwitchState Of(bool? on, string missing = "Not available") => new(on, on switch { null => missing, true => "On", false => "Off" });

    /// <param name="connected">The names of what a radio is connected to.</param>
    public static SwitchState Of(bool? on, IReadOnlyList<string> connected) => on != true ? Of(on) : new(on, connected.Count switch
    {
        0 => "Not connected",
        1 => connected[0],
        var n => n + " devices",
    });

    /// <param name="until">When it goes off by itself.</param>
    /// <param name="minutes">What people have chosen: 0 has no end.</param>
    public static SwitchState KeepAwake(bool on, DateTime? until, int minutes) => !on ? Of(false)
        : new(true, until is { } end ? "Until " + Formatting.Clock(end, CultureInfo.CurrentCulture) : "On") { Length = minutes > 0 ? Formatting.Minutes(minutes) : NoEnd };
}

/// <summary>Switches for what people turn on and off all the time.</summary>
internal sealed partial class ControlsView : UserControl
{
    /// <summary>Someone wants to have it on or off.</summary>
    public event Action<bool>? WifiSwitched, BluetoothSwitched, KeepAwakeSwitched, BatterySaverSwitched;

    /// <summary>Someone wants Keep awake to be on for longer or shorter.</summary>
    public event Action? AwakeLengthClicked;

    /// <summary>Someone wants to see what there is to connect to.</summary>
    public event Action<ConnectionList>? ListClicked;

    public ControlsView()
    {
        InitializeComponent();
        Tiles = new[] { Wifi, Bluetooth, KeepAwake, BatterySaver };
        Wifi.Switched += on => WifiSwitched?.Invoke(on);
        Bluetooth.Switched += on => BluetoothSwitched?.Invoke(on);
        KeepAwake.Switched += on => KeepAwakeSwitched?.Invoke(on);
        BatterySaver.Switched += on => BatterySaverSwitched?.Invoke(on);
    }

    public IReadOnlyList<SwitchTile> Tiles { get; }

    public void Show(SwitchState wifi, SwitchState bluetooth, SwitchState keepAwake, SwitchState batterySaver)
    {
        foreach (var (tile, list, state) in new[] { (Wifi, WifiList, wifi), (Bluetooth, BluetoothList, bluetooth) })
        {
            tile.Show(state.On, state.Text);
            bool on = state.On == true; // or there is nothing to see
            list.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            tile.End = on ? 50 : 16;
        }
        KeepAwake.Show(keepAwake.On, keepAwake.Text);
        AwakeLengthText.Text = keepAwake.Length;
        bool endless = keepAwake.Length == SwitchState.NoEnd; // a small letter that stands lower than the others
        AwakeLengthText.FontSize = endless ? 17 : 12.5;
        AwakeLengthText.Margin = new Thickness(0, endless ? -4 : 0, 0, 0);
        AutomationProperties.SetName(AwakeLength, "How long it stays awake: " + keepAwake.Length);
        bool choice = keepAwake.Length.Length > 0;
        AwakeLength.Visibility = choice ? Visibility.Visible : Visibility.Collapsed;
        KeepAwake.End = choice ? 84 : 16;
        BatterySaver.Show(batterySaver.On, batterySaver.Text);
    }

    private void AwakeLength_Click(object sender, RoutedEventArgs e) => AwakeLengthClicked?.Invoke();
    private void WifiList_Click(object sender, RoutedEventArgs e) => ListClicked?.Invoke(ConnectionList.Wifi);
    private void BluetoothList_Click(object sender, RoutedEventArgs e) => ListClicked?.Invoke(ConnectionList.Bluetooth);
}
