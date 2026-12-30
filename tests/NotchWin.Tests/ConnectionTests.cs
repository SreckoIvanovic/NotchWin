using System.Text;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>The networks and devices behind the switches, without asking Windows for them.</summary>
public class ConnectionTests
{
    private static WifiNetwork Network(string name, int bars = 3, bool locked = true, bool connected = false, bool known = false) =>
        new(name, bars, locked, connected, known || connected ? name : "");

    [Fact]
    public void The_connected_network_comes_first_and_then_those_that_Windows_knows()
    {
        var sorted = WifiNetworks.Sort(new[]
        {
            Network("weak", 1), Network("strong", 4), Network("known", 2, known: true), Network("Zoo", 3), Network("ape", 3), Network("mine", 2, connected: true), Network("well known", 4, known: true), Network(""),
        });
        Assert.Equal(new[] { "mine", "well known", "known", "strong", "ape", "Zoo", "weak" }, sorted.Select(n => n.Name));
    }

    [Fact]
    public void A_network_is_there_once()
    {
        // Once for every adapter and every profile
        var sorted = WifiNetworks.Sort(new[] { Network("a", 4), Network("a", 2, connected: true), Network("a", 3, known: true), Network("b", 1), Network("b", 4) });
        Assert.Equal(new[] { Network("a", 2, connected: true), Network("b", 4) }, sorted);
    }

    [Theory]
    [InlineData("Home 5G", "Home 5G")]
    [InlineData("Kafić Đorđe ☕", "Kafić Đorđe ☕")]
    [InlineData("two\r\nlines", "two  lines")]
    [InlineData("  spaces ", "spaces")]
    [InlineData("", "")]
    public void A_name_is_readable(string sent, string expected) => Assert.Equal(expected, WifiNetworks.NameOf(Encoding.UTF8.GetBytes(sent)));

    [Fact]
    public void Old_routers_have_a_name_too() => Assert.Equal("Café", WifiNetworks.NameOf(new byte[] { 0x43, 0x61, 0x66, 0xE9 }));

    [Theory]
    [InlineData(100, 4)]
    [InlineData(70, 4)]
    [InlineData(69, 3)]
    [InlineData(50, 3)]
    [InlineData(30, 2)]
    [InlineData(29, 1)]
    [InlineData(0, 1)]
    public void Reception_has_four_steps(uint quality, int bars) => Assert.Equal(bars, WifiNetworks.Bars(quality));

    [Theory]
    [InlineData(true, true, true, "Connected", "", false)]
    [InlineData(false, true, true, "", "Connect", false)] // Windows has the password
    [InlineData(false, false, true, "", "Connect in Windows", true)]
    [InlineData(false, false, false, "", "Connect in Windows", false)]
    public void A_network_says_what_a_click_does(bool connected, bool known, bool locked, string state, string action, bool showsLock)
    {
        var c = Connection.Of(Network("x", locked: locked, connected: connected, known: known));
        Assert.Equal((connected, state, action, showsLock, null), (c.On, c.State, c.Action, c.Locked, c.Percent));
    }

    [Theory]
    [InlineData(1, 3, 0, DeviceKind.Computer)]
    [InlineData(2, 3, 0, DeviceKind.Phone)]
    [InlineData(4, 1, 0, DeviceKind.Headphones)]
    [InlineData(4, 6, 0, DeviceKind.Headphones)]
    [InlineData(4, 5, 0, DeviceKind.Speaker)]
    [InlineData(4, 15, 0, DeviceKind.Display)]
    [InlineData(5, 0x10, 0, DeviceKind.Keyboard)]
    [InlineData(5, 0x20, 0, DeviceKind.Mouse)]
    [InlineData(5, 0x30, 0, DeviceKind.Keyboard)]
    [InlineData(5, 2, 0, DeviceKind.Gamepad)]
    [InlineData(7, 1, 0, DeviceKind.Watch)]
    [InlineData(0, 0, 0x03C1, DeviceKind.Keyboard)]
    [InlineData(0, 0, 0x03C2, DeviceKind.Mouse)]
    [InlineData(0, 0, 0x03C4, DeviceKind.Gamepad)]
    [InlineData(0, 0, 0x0941, DeviceKind.Headphones)]
    [InlineData(0, 0, 0x0841, DeviceKind.Speaker)]
    [InlineData(0, 0, 0x00C0, DeviceKind.Watch)]
    [InlineData(0, 0, 0, DeviceKind.Other)]
    [InlineData(6, 32, 0, DeviceKind.Other)]
    public void Bluetooth_says_what_a_device_is(int major, int minor, int appearance, object expected) => Assert.Equal(expected, BluetoothDevices.KindOf(major, minor, appearance));

    [Fact]
    public void A_device_with_both_kinds_of_Bluetooth_is_there_once()
    {
        var sorted = BluetoothDevices.Sort(new PairedDevice[]
        {
            new("1", "Phone", DeviceKind.Phone, false, null), new("2", "Buds", DeviceKind.Headphones, false, null), new("3", "Mouse", DeviceKind.Mouse, true, null),
            new("2", "LE Buds", DeviceKind.Other, true, 80), new("4", "", DeviceKind.Other, false, null),
        });
        Assert.Equal(new PairedDevice[]
        {
            new("2", "LE Buds", DeviceKind.Headphones, true, 80), new("3", "Mouse", DeviceKind.Mouse, true, null), new("1", "Phone", DeviceKind.Phone, false, null),
        }, sorted);
    }

    [Fact]
    public void Only_what_plays_sound_can_be_connected_from_here()
    {
        static (string State, string Action, int? Percent) Of(DeviceKind kind, bool connected, int? percent = null) =>
            Connection.Of(new PairedDevice("1", "x", kind, connected, percent)) is var c ? (c.State, c.Action, c.Percent) : default;
        Assert.Equal(("", "Connect", null), Of(DeviceKind.Headphones, false));
        Assert.Equal(("", "Connect", null), Of(DeviceKind.Speaker, false));
        Assert.Equal(("", "", null), Of(DeviceKind.Mouse, false)); // it comes by itself when it is on
        Assert.Equal(("Connected", "", null), Of(DeviceKind.Mouse, true));
        Assert.Equal(("", "", 80), Of(DeviceKind.Headphones, true, 80)); // the ring says it
    }

    [Fact]
    public void A_screen_reader_says_everything()
    {
        Assert.Equal("Buds, Connected, 80%", Connection.Of(new PairedDevice("1", "Buds", DeviceKind.Headphones, true, 80)).Spoken);
        Assert.Equal("Home, Connected", Connection.Of(Network("Home", connected: true)).Spoken);
        Assert.Equal("Upstairs, Needs a password", Connection.Of(Network("Upstairs")).Spoken);
        Assert.Equal("Phone", Connection.Of(new PairedDevice("1", "Phone", DeviceKind.Phone, false, null)).Spoken);
    }

    [Fact]
    public void People_see_what_comes_of_connecting()
    {
        var now = new DateTime(2026, 12, 30, 9, 41, 0, DateTimeKind.Utc);
        var attempt = new Attempt(() => now);
        var (home, studio) = (Connection.Of(Network("Home", known: true)), Connection.Of(Network("Studio", known: true)));
        (string, string) How(Connection c) => attempt.Show(c) is var s ? (s.State, s.Action) : default;
        Assert.Equal(("", "Connect"), How(home));

        attempt.Start("Home");
        Assert.Equal(("Connecting…", ""), How(home));
        Assert.Equal(("", "Connect"), How(studio));
        now += Attempt.Patience;
        Assert.Equal(("Couldn't connect", "Connect"), How(home)); // another click is another chance

        attempt.Start("Studio"); // only the last one counts
        Assert.Equal(("", "Connect"), How(home));
        Assert.Equal(("Connecting…", ""), How(studio));
        Assert.Equal(("Connected", ""), How(studio with { On = true, State = "Connected", Action = "" }));
        Assert.Equal(("", "Connect"), How(studio)); // it was connected, and later not any more

        attempt.Start("Home");
        attempt.Forget();
        Assert.Equal(("", "Connect"), How(home));

        // People leave the list and come back
        attempt.Start("Home");
        attempt.ForgetFailure();
        Assert.Equal(("Connecting…", ""), How(home));
        now += Attempt.Patience;
        attempt.ForgetFailure();
        Assert.Equal(("", "Connect"), How(home));
    }
}
