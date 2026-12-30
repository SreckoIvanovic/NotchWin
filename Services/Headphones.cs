using Windows.Devices.Enumeration;

namespace NotchWin.Services;

/// <summary>What Windows knows about Bluetooth headphones.</summary>
internal static class Headphones
{
    private const string Battery = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", Instance = "System.Devices.DeviceInstanceId";

    /// <param name="container">See <see cref="SoundOutput"/>.</param>
    /// <returns>
    /// Null when they aren't connected with Bluetooth. How full they are in percent is only known once they have told Windows,
    /// a moment after they are connected; some never do.
    /// </returns>
    public static async Task<(string Name, int? Percent)?> FindAsync(Guid container)
    {
        if (container == default) return null;
        try
        {
            // Every service that they offer is a device of its own. The first is the one with their name, and another one knows the battery
            var parts = await DeviceInformation.FindAllAsync($"{Instance}:~<\"BTH\" AND System.Devices.ContainerId:=\"{container:B}\"", new[] { Battery, Instance }, DeviceInformationKind.Device);
            if (parts.Count == 0) return null;
            string IdOf(DeviceInformation d) => d.Properties.GetValueOrDefault(Instance) as string ?? "";
            var whole = parts.FirstOrDefault(d => IdOf(d).Contains(@"\DEV_", StringComparison.OrdinalIgnoreCase)) ?? parts[0];
            return (whole.Name, parts.Select(d => d.Properties.GetValueOrDefault(Battery)).OfType<byte>().Where(p => p <= 100).Select(p => (int?)p).FirstOrDefault());
        }
        catch (Exception ex)
        {
            Log.Error("Bluetooth headphones could not be read", ex);
            return null;
        }
    }
}
