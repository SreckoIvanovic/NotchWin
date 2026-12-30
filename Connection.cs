using NotchWin.Services;

namespace NotchWin;

/// <summary>The lists behind the switches.</summary>
internal enum ConnectionList { Wifi, Bluetooth }

/// <summary>A network or a device in one of the lists.</summary>
/// <param name="Id">The same as long as it is the same one.</param>
/// <param name="Icon">A letter of the icon font.</param>
internal sealed record Connection(string Id, string Name, string Icon)
{
    /// <summary>It is connected right now.</summary>
    public bool On { get; init; }

    /// <summary>How it is doing, where that isn't plain to see.</summary>
    public string State { get; init; } = "";

    /// <summary>What a click does. Empty when it does nothing.</summary>
    public string Action { get; init; } = "";

    /// <summary>It asks for a password.</summary>
    public bool Locked { get; init; }

    /// <summary>How full its battery is. Null when it doesn't say.</summary>
    public int? Percent { get; init; }

    /// <summary>What a screen reader says.</summary>
    public string Spoken => string.Join(", ", new[] { Name, State.Length > 0 ? State : On ? "Connected" : "", Percent is { } p ? p + "%" : "", Locked ? "Needs a password" : "" }.Where(s => s.Length > 0));

    /// <remarks>NotchWin never takes the keyboard, so nobody could type a password. Windows asks for it in a list of its own.</remarks>
    public static Connection Of(WifiNetwork n) => new(n.Name, n.Name, n.Bars switch { 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" })
    {
        On = n.Connected,
        State = n.Connected ? "Connected" : "",
        Action = n.Connected ? "" : n.Profile.Length > 0 ? "Connect" : "Connect in Windows",
        Locked = n.Locked && n.Profile.Length == 0,
    };

    public static Connection Of(PairedDevice d) => new(d.Id, d.Name, IconOf(d.Kind))
    {
        On = d.Connected,
        State = d.Connected && d.Percent == null ? "Connected" : "",
        Action = !d.Connected && BluetoothDevices.CanConnect(d.Kind) ? "Connect" : "",
        Percent = d.Percent,
    };

    private static string IconOf(DeviceKind kind) => kind switch
    {
        DeviceKind.Headphones => "\uE7F6",
        DeviceKind.Speaker => "\uE7F5",
        DeviceKind.Phone => "\uE8EA",
        DeviceKind.Computer => "\uE7F8",
        DeviceKind.Mouse => "\uE962",
        DeviceKind.Keyboard => "\uE765",
        DeviceKind.Gamepad => "\uE7FC",
        DeviceKind.Pen => "\uE76D",
        DeviceKind.Watch => "\uE916",
        DeviceKind.Display => "\uE7F4",
        _ => "\uE702",
    };
}

/// <summary>
/// Connecting takes Windows a few seconds, and it doesn't tell when nothing comes of it. So people see that it is trying, and
/// after a while that it hasn't worked.
/// </summary>
internal sealed class Attempt(Func<DateTime>? clock = null)
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(12);

    private readonly Func<DateTime> _now = clock ?? (() => DateTime.UtcNow);
    private string? _id;
    private DateTime _until;

    /// <param name="id">What people want to connect to. Only the last one counts.</param>
    public void Start(string id) => (_id, _until) = (id, _now() + Patience);

    /// <summary>It is over, however it went.</summary>
    public void Forget() => _id = null;

    /// <summary>That it hasn't worked is only news until people look somewhere else.</summary>
    public void ForgetFailure()
    {
        if (_now() >= _until) Forget();
    }

    /// <returns>The same with what has come of it so far.</returns>
    public Connection Show(Connection c)
    {
        if (c.Id != _id) return c;
        if (!c.On) return _now() < _until ? c with { State = "Connecting…", Action = "" } : c with { State = "Couldn't connect" };
        Forget();
        return c;
    }
}
