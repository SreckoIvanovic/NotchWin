using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace NotchWin.Services;

/// <summary>Wi-Fi and Bluetooth: whether they are on, what they are connected to, and switching them.</summary>
public sealed class RadioService
{
    private const string Paired = "System.Devices.Aep.IsPaired";

    private readonly Switch _wifi = new(), _bluetooth = new();
    private readonly SemaphoreSlim _turn = new(1);
    private bool _allowed, _reading;

    /// <summary>Null when the PC doesn't have it.</summary>
    public bool? Wifi => _wifi.On;
    public bool? Bluetooth => _bluetooth.On;

    /// <summary>The names of the networks and devices they are connected to.</summary>
    public IReadOnlyList<string> Networks { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> Devices { get; private set; } = Array.Empty<string>();

    /// <summary>Takes about 30 ms, most of it for the list of devices, so it is only done while someone is looking.</summary>
    public async Task RefreshAsync()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var (wifi, bluetooth, networks, devices) = await Task.Run(ReadAsync);
            (Networks, Devices) = (networks, devices);
            if (_turn.CurrentCount == 0) return; // while something is being switched, this can be from before the last click
            _wifi.Report(wifi);
            _bluetooth.Report(bluetooth);
        }
        catch (Exception ex) { Log.Error("Wi-Fi and Bluetooth could not be read", ex); }
        finally { _reading = false; }
    }

    private static async Task<(bool? Wifi, bool? Bluetooth, string[] Networks, string[] Devices)> ReadAsync()
    {
        var radios = await Radio.GetRadiosAsync();
        bool? IsOn(RadioKind kind)
        {
            var some = radios.Where(r => r.Kind == kind).ToList();
            return some.Count == 0 ? null : some.Any(r => r.State == RadioState.On);
        }
        var (wifi, bluetooth) = (IsOn(RadioKind.WiFi), IsOn(RadioKind.Bluetooth));
        // Windows still lists what was connected when Bluetooth was switched off
        return (wifi, bluetooth, wifi == true ? await NetworksAsync() : Array.Empty<string>(), bluetooth == true ? await DevicesAsync() : Array.Empty<string>());
    }

    private static async Task<string[]> NetworksAsync()
    {
        var found = await NetworkInformation.FindConnectionProfilesAsync(new ConnectionProfileFilter { IsConnected = true, IsWlanConnectionProfile = true });
        return Names(found.Select(p => p.ProfileName is { Length: > 0 } name ? name : "Connected"));
    }

    private static async Task<string[]> DevicesAsync()
    {
        var found = new List<string>();
        foreach (var selector in new[]
                 {
                     BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                     BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                 })
            foreach (var d in await DeviceInformation.FindAllAsync(selector, new[] { Paired }))
                if (d.Properties.TryGetValue(Paired, out var paired) && paired is true) found.Add(d.Name);
        return Names(found);
    }

    /// <summary>Headphones that speak both kinds of Bluetooth are in both lists.</summary>
    private static string[] Names(IEnumerable<string> found) => found.Where(n => n.Length > 0).Distinct().ToArray();

    /// <summary>Windows may ask people whether NotchWin is allowed to do this, so it has to be called on the UI thread.</summary>
    /// <returns>False when it isn't allowed to.</returns>
    public async Task<bool> SwitchAsync(RadioKind kind, bool on)
    {
        var radio = kind == RadioKind.WiFi ? _wifi : _bluetooth;
        radio.Choose(on);
        await _turn.WaitAsync(); // one after the other, so that the last click counts
        try
        {
            _allowed = _allowed || await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed;
            foreach (var r in _allowed ? await Radio.GetRadiosAsync() : Array.Empty<Radio>())
                if (r.Kind == kind && await r.SetStateAsync(radio.On == true ? RadioState.On : RadioState.Off).AsTask().WaitAsync(Switch.Patience) != RadioAccessStatus.Allowed) _allowed = false;
            if (!_allowed) radio.GiveUp();
        }
        catch (Exception ex)
        {
            Log.Error($"{kind} could not be switched", ex);
            radio.GiveUp();
        }
        finally { _turn.Release(); }
        await RefreshAsync();
        return _allowed;
    }
}
