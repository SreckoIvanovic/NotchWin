namespace NotchWin.Services;

/// <summary>The sound that Windows has for alarms, over and over until it is stopped.</summary>
internal static class Alarm
{
    // By its name in the sound scheme and not by its file, so people hear the one that they have chosen
    private const string Sound = "Notification.Looping.Alarm";

    public static void Start()
    {
        if (!NativeMethods.PlaySound(Sound, IntPtr.Zero, NativeMethods.SND_ALIAS | NativeMethods.SND_ASYNC | NativeMethods.SND_LOOP | NativeMethods.SND_NODEFAULT))
            Log.Write("Windows didn't play the alarm");
    }

    public static void Stop() => NativeMethods.PlaySound(null, IntPtr.Zero, 0);
}
