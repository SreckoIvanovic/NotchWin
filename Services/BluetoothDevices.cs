using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace NotchWin.Services;

/// <param name="Id">Of the thing itself. One that speaks both kinds of Bluetooth has a single one.</param>
/// <param name="Kind">What it is, as Bluetooth divides them.</param>
/// <param name="Percent">How full its battery is. Null when it doesn't say.</param>
internal sealed record PairedDevice(string Id, string Name, DeviceKind Kind, bool Connected, int? Percent);

internal enum DeviceKind { Other, Headphones, Speaker, Phone, Computer, Mouse, Keyboard, Gamepad, Pen, Watch, Display }

/// <summary>The Bluetooth devices that this PC is paired with.</summary>
internal static class BluetoothDevices
{
    private const string Aep = "System.Devices.Aep.", Container = Aep + "ContainerId", IsConnected = Aep + "IsConnected",
        Major = Aep + "Bluetooth.Cod.Major", Minor = Aep + "Bluetooth.Cod.Minor", Appearance = Aep + "Bluetooth.Le.Appearance";

    public static async Task<IReadOnlyList<PairedDevice>> ReadAsync()
    {
        try { return await Task.Run(ReadAllAsync); }
        catch (Exception ex)
        {
            Log.Error("The Bluetooth devices could not be read", ex);
            return Array.Empty<PairedDevice>();
        }
    }

    private static async Task<IReadOnlyList<PairedDevice>> ReadAllAsync()
    {
        var found = new List<PairedDevice>();
        foreach (var selector in new[] { BluetoothDevice.GetDeviceSelectorFromPairingState(true), BluetoothLEDevice.GetDeviceSelectorFromPairingState(true) })
            foreach (var d in await DeviceInformation.FindAllAsync(selector, new[] { Container, IsConnected, Major, Minor, Appearance }))
            {
                int Number(string property) => d.Properties.GetValueOrDefault(property) is { } value ? Convert.ToInt32(value) : 0;
                found.Add(new(d.Properties.GetValueOrDefault(Container) is Guid id ? id.ToString() : d.Id, d.Name, KindOf(Number(Major), Number(Minor), Number(Appearance)),
                    d.Properties.GetValueOrDefault(IsConnected) is true, null));
            }
        var batteries = found.Any(d => d.Connected) ? await Headphones.BatteriesAsync() : new Dictionary<string, int>();
        return Sort(found.Select(d => d.Connected && batteries.TryGetValue(d.Id, out int percent) ? d with { Percent = percent } : d));
    }

    /// <summary>What is connected first. A device that speaks both kinds of Bluetooth has been found twice.</summary>
    internal static IReadOnlyList<PairedDevice> Sort(IEnumerable<PairedDevice> found) => found.Where(d => d.Name.Length > 0).GroupBy(d => d.Id)
        .Select(same => same.OrderByDescending(d => d.Connected).ThenByDescending(d => d.Kind != DeviceKind.Other).First() with { Kind = same.Select(d => d.Kind).FirstOrDefault(k => k != DeviceKind.Other) })
        .OrderByDescending(d => d.Connected).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>From the numbers that Bluetooth has given to everything there is.</summary>
    /// <param name="major">The older kind of Bluetooth has a class of devices,</param>
    /// <param name="minor">and what exactly it is within that.</param>
    /// <param name="appearance">The newer one, Low Energy, has both in one number.</param>
    internal static DeviceKind KindOf(int major, int minor, int appearance) => (major, minor) switch
    {
        (1, _) => DeviceKind.Computer,
        (2, _) => DeviceKind.Phone,
        (4, 5 or 7 or 8 or 10) => DeviceKind.Speaker,
        (4, 9 or >= 11 and <= 15) => DeviceKind.Display,
        (4, _) => DeviceKind.Headphones,
        (5, _) when (minor & 15) is 1 or 2 => DeviceKind.Gamepad,
        (5, _) when (minor & 15) == 7 => DeviceKind.Pen,
        (5, _) when (minor & 0x10) != 0 => DeviceKind.Keyboard, // and what is a keyboard and a mouse in one
        (5, _) when (minor & 0x20) != 0 => DeviceKind.Mouse,
        (7, 1) => DeviceKind.Watch,
        _ => (appearance >> 6, appearance & 63) switch
        {
            (1, _) => DeviceKind.Phone,
            (2, _) => DeviceKind.Computer,
            (3, _) => DeviceKind.Watch,
            (5, _) => DeviceKind.Display,
            (15, 1) => DeviceKind.Keyboard,
            (15, 2) => DeviceKind.Mouse,
            (15, 3 or 4) => DeviceKind.Gamepad,
            (15, 7) => DeviceKind.Pen,
            (33, _) => DeviceKind.Speaker,
            (37, _) => DeviceKind.Headphones,
            _ => DeviceKind.Other,
        },
    };

    /// <summary>Whether Windows can be asked to connect to it. Mice and all the others come by themselves as soon as they are on.</summary>
    public static bool CanConnect(DeviceKind kind) => kind is DeviceKind.Headphones or DeviceKind.Speaker;

    /// <summary>
    /// Asks Windows to connect to headphones or a speaker. It takes a few seconds, and only the list tells whether it has worked:
    /// they can be off or far away.
    /// </summary>
    /// <returns>False when there is nobody to ask.</returns>
    public static Task<bool> ConnectAsync(PairedDevice device) => Task.Run(() =>
    {
        try { return Drivers(Guid.Parse(device.Id)).Count(Reconnect) > 0; }
        catch (Exception ex)
        {
            Log.Error("Windows could not be asked to connect to a Bluetooth device", ex);
            return false;
        }
    });

    /// <summary>Headphones are an output and a microphone, and each can have a driver of its own.</summary>
    private static HashSet<string> Drivers(Guid container)
    {
        var drivers = new HashSet<string>();
        using var devices = new MMDeviceEnumerator();
        foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.All, DeviceState.All))
            using (d)
            {
                try { if (AudioService.ContainerOf(d) == container) drivers.Add(d.DeviceTopology.GetConnector(0).ConnectedToDeviceId); }
                catch (COMException) { } // one that is only left over from an earlier driver
            }
        return drivers;
    }

    private static bool Reconnect(string driver)
    {
        const uint inProcess = 1, get = 1, reconnect = 0;
        var control = typeof(IKsControl).GUID;
        if (((IMMDeviceEnumerator)new MMDeviceEnumeratorComObject()).GetDevice(driver, out var device) != 0 || device.Activate(ref control, inProcess, 0, out var it) != 0) return false;
        var question = new KSPROPERTY { Set = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = reconnect, Flags = get }; // KSPROPSETID_BtAudio
        return ((IKsControl)it).KsProperty(ref question, Marshal.SizeOf<KSPROPERTY>(), 0, 0, out _) == 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KSPROPERTY { public Guid Set; public uint Id, Flags; }

    // Only as much of them as it takes to talk to a driver, which NAudio has no way for
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint();
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object it);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KSPROPERTY property, int size, IntPtr data, int length, out uint returned);
    }
}
