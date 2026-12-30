using System.Windows.Controls;
using NotchWin.Controls;

namespace NotchWin.Views;

/// <param name="On">Null when there is nothing to switch.</param>
/// <param name="Text">What the switch says under its name.</param>
internal readonly record struct SwitchState(bool? On, string Text)
{
    /// <param name="missing">Why there is nothing to switch.</param>
    public static SwitchState Of(bool? on, string missing = "Not available") => new(on, on switch { null => missing, true => "On", false => "Off" });

    /// <param name="connected">The names of what a radio is connected to.</param>
    public static SwitchState Of(bool? on, IReadOnlyList<string> connected) => on != true ? Of(on) : new(on, connected.Count switch
    {
        0 => "Not connected",
        1 => connected[0],
        var n => n + " devices",
    });
}

/// <summary>Switches for what people turn on and off all the time.</summary>
internal sealed partial class ControlsView : UserControl
{
    /// <summary>Someone wants to have it on or off.</summary>
    public event Action<bool>? WifiSwitched, BluetoothSwitched, KeepAwakeSwitched, BatterySaverSwitched;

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
        Wifi.Show(wifi.On, wifi.Text);
        Bluetooth.Show(bluetooth.On, bluetooth.Text);
        KeepAwake.Show(keepAwake.On, keepAwake.Text);
        BatterySaver.Show(batterySaver.On, batterySaver.Text);
    }
}
