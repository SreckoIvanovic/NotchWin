using System.Runtime.InteropServices;
using System.Text;

namespace NotchWin.Services;

/// <param name="Bars">How well it is received, 1 to 4.</param>
/// <param name="Locked">It asks for a password.</param>
/// <param name="Profile">Under what name Windows remembers it and its password. Empty when it doesn't know it.</param>
internal sealed record WifiNetwork(string Name, int Bars, bool Locked, bool Connected, string Profile)
{
    public Guid Adapter { get; init; }

    /// <summary>Whether it has a router. Windows wants it back unchanged to connect.</summary>
    public int Kind { get; init; }
}

/// <summary>The Wi-Fi networks in range.</summary>
internal static class WifiNetworks
{
    private const uint AccessDenied = 5;

    /// <summary>How long Windows looks around at most.</summary>
    public static readonly TimeSpan LookTakes = TimeSpan.FromSeconds(4);

    /// <returns>Null when Windows keeps them from NotchWin: they give away where the PC is, so it takes the permission for the location.</returns>
    public static Task<IReadOnlyList<WifiNetwork>?> ReadAsync() => Task.Run(() => Ask(Read, Array.Empty<WifiNetwork>()));

    /// <summary>
    /// Lets Windows look around. As long as nobody asks for it, Windows may know only the network that it is connected to.
    /// </summary>
    public static Task LookAsync() => Task.Run(() => Ask(handle => Adapters(handle).Count(a => WlanScan(handle, ref a, 0, 0, 0) == 0), 0));

    /// <summary>Connects to a network that Windows remembers. That takes a few seconds more.</summary>
    /// <returns>False when Windows doesn't even try.</returns>
    public static Task<bool> ConnectAsync(WifiNetwork network) => Task.Run(() => Ask(handle =>
    {
        var (adapter, how) = (network.Adapter, new WLAN_CONNECTION_PARAMETERS { Profile = network.Profile, BssType = network.Kind });
        uint error = WlanConnect(handle, ref adapter, ref how, 0);
        if (error != 0) Log.Write($"Windows doesn't connect to the network: {error}");
        return error == 0;
    }, false));

    private static T Ask<T>(Func<IntPtr, T> question, T otherwise)
    {
        try
        {
            if (WlanOpenHandle(2, 0, out _, out var handle) != 0) return otherwise;
            try { return question(handle); }
            finally { WlanCloseHandle(handle, 0); }
        }
        catch (Exception ex)
        {
            Log.Error("Windows could not be asked about Wi-Fi", ex);
            return otherwise;
        }
    }

    private static List<Guid> Adapters(IntPtr handle)
    {
        const int size = 16 + 2 * 256 + 4; // its id, its name and how it is doing
        if (WlanEnumInterfaces(handle, 0, out var list) != 0) return new();
        try { return Enumerable.Range(0, Marshal.ReadInt32(list)).Select(i => Marshal.PtrToStructure<Guid>(list + 8 + i * size)).ToList(); }
        finally { WlanFreeMemory(list); }
    }

    private static IReadOnlyList<WifiNetwork>? Read(IntPtr handle)
    {
        var found = new List<WifiNetwork>();
        foreach (var a in Adapters(handle))
        {
            var adapter = a;
            uint error = WlanGetAvailableNetworkList(handle, ref adapter, 0, 0, out var list);
            if (error == AccessDenied) return null;
            if (error != 0) continue;
            try
            {
                for (int i = 0; i < Marshal.ReadInt32(list); i++)
                {
                    var n = Marshal.PtrToStructure<WLAN_AVAILABLE_NETWORK>(list + 8 + i * Marshal.SizeOf<WLAN_AVAILABLE_NETWORK>());
                    bool open = !n.SecurityEnabled || n.AuthAlgorithm == WLAN_AVAILABLE_NETWORK.OnlyEncrypted;
                    found.Add(new(NameOf(n.Ssid.AsSpan(0, (int)Math.Min(n.SsidLength, 32))), Bars(n.SignalQuality), !open, (n.Flags & WLAN_AVAILABLE_NETWORK.Connected) != 0, n.ProfileName)
                        { Adapter = adapter, Kind = n.BssType });
                }
            }
            finally { WlanFreeMemory(list); }
        }
        return Sort(found);
    }

    /// <summary>
    /// The one that is connected, then those that Windows remembers, the strongest first. A network can be there several
    /// times: for every profile and every adapter.
    /// </summary>
    internal static IReadOnlyList<WifiNetwork> Sort(IEnumerable<WifiNetwork> found)
    {
        static IOrderedEnumerable<WifiNetwork> BestFirst(IEnumerable<WifiNetwork> some) =>
            some.OrderByDescending(n => n.Connected).ThenByDescending(n => n.Profile.Length > 0).ThenByDescending(n => n.Bars);
        return BestFirst(found.Where(n => n.Name.Length > 0).GroupBy(n => n.Name).Select(same => BestFirst(same).First()))
            .ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>It can be any bytes. Nearly everybody uses UTF-8, and what isn't is an old router.</summary>
    internal static string NameOf(ReadOnlySpan<byte> ssid)
    {
        string name;
        try { name = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(ssid); }
        catch (DecoderFallbackException) { name = Encoding.Latin1.GetString(ssid); }
        return new string(name.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
    }

    /// <param name="quality">In percent, where 100 is -50 dBm and 0 is -100 dBm.</param>
    internal static int Bars(uint quality) => quality switch { >= 70 => 4, >= 50 => 3, >= 30 => 2, _ => 1 };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_AVAILABLE_NETWORK
    {
        public const uint Connected = 1;
        public const int OnlyEncrypted = 10; // OWE: nobody can listen, but it has no password

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string ProfileName;
        public uint SsidLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Ssid;
        public int BssType;
        public uint BssCount;
        public bool Connectable;
        public uint NotConnectableReason, PhyCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public int[] PhyTypes;
        public bool MorePhyTypes;
        public uint SignalQuality;
        public bool SecurityEnabled;
        public int AuthAlgorithm, CipherAlgorithm;
        public uint Flags, Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_CONNECTION_PARAMETERS
    {
        public int Mode; // 0: with a profile
        [MarshalAs(UnmanagedType.LPWStr)] public string Profile;
        public IntPtr Ssid, BssidList;
        public int BssType;
        public uint Flags;
    }

    [DllImport("wlanapi.dll")] private static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
    [DllImport("wlanapi.dll")] private static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] private static extern uint WlanGetAvailableNetworkList(IntPtr handle, ref Guid adapter, uint flags, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] private static extern uint WlanScan(IntPtr handle, ref Guid adapter, IntPtr ssid, IntPtr data, IntPtr reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanConnect(IntPtr handle, ref Guid adapter, ref WLAN_CONNECTION_PARAMETERS how, IntPtr reserved);
    [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(IntPtr memory);
}
