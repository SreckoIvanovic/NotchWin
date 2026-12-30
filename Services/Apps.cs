using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace NotchWin.Services;

/// <summary>Finds and opens programs by the names that Windows has for them (AppUserModelIDs).</summary>
internal static class Apps
{
    private const string StartMenu = @"shell:AppsFolder\";

    /// <summary>What it takes to open a program again later: its name in the Start menu, or else where its file is.</summary>
    /// <returns>Null when it can't be opened from here.</returns>
    public static Task<string?> FindAsync(string id) => StaTask.Run(() => Find(id));

    internal static string? Find(string id)
    {
        if (id.Length == 0) return null;
        if (IsStoreApp(id) || IsInStartMenu(id)) return id;
        // Some programs, like Spotify, only say what their file is called. While one runs, Windows knows where that is
        return id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? RunningFile(Path.GetFileNameWithoutExtension(id)) : null;
    }

    /// <param name="app">From <see cref="FindAsync"/>.</param>
    /// <returns>False when it isn't there any more.</returns>
    public static Task<bool> OpenAsync(string app)
    {
        AllowSetForegroundWindow(-1); // it comes to the front in response to a click
        return StaTask.Run(() =>
        {
            try { return Open(app); }
            catch (Exception ex)
            {
                Log.Error("A program could not be opened", ex);
                return false;
            }
        });
    }

    /// <param name="arguments">Only a Store app takes them.</param>
    internal static bool Open(string app, string arguments = "")
    {
        if (Path.IsPathFullyQualified(app))
        {
            if (!File.Exists(app)) return false;
            using var _ = Process.Start(new ProcessStartInfo(app) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app) });
            return true;
        }
        if (IsStoreApp(app) && OpenStoreApp(app, arguments)) return true;
        if (!IsInStartMenu(app)) return false; // Explorer opens some folder when it is given a name it doesn't know
        using var explorer = Process.Start(new ProcessStartInfo("explorer.exe", StartMenu + app) { UseShellExecute = true });
        return true;
    }

    private static bool IsStoreApp(string id) => id.Contains('!');

    private static bool IsInStartMenu(string id)
    {
        if (id.Length == 0 || SHCreateItemFromParsingName(StartMenu + id, IntPtr.Zero, new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), out var item) < 0) return false;
        Marshal.Release(item);
        return true;
    }

    private static string? RunningFile(string name)
    {
        string? file = null;
        foreach (var process in Process.GetProcessesByName(name))
            using (process)
                try { file ??= process.MainModule?.FileName; }
                catch (Exception ex) { Log.Error("A player can't be asked where it is", ex); }
        return file;
    }

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                                [MarshalAs(UnmanagedType.LPWStr)] string? arguments, int options, out uint processId);
    }

    private static bool OpenStoreApp(string id, string arguments)
    {
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"));
            if (type == null || Activator.CreateInstance(type) is not IApplicationActivationManager mgr) return false;
            int hr = mgr.ActivateApplication(id, arguments.Length > 0 ? arguments : null, 0, out _);
            Marshal.ReleaseComObject(mgr);
            return hr >= 0;
        }
        catch (Exception ex)
        {
            Log.Error("A Store app could not be opened", ex);
            return false;
        }
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, in Guid iid, out IntPtr item);
}
