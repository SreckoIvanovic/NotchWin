using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace NotchWin.Services;

public static class NotificationActivator
{
    private static readonly string DbDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications");
    private static readonly string CopyDir = Path.Combine(Path.GetTempPath(), "NotchWin", "wpn");

    private static readonly object Gate = new();

    static NotificationActivator()
    {
        try { SQLitePCL.Batteries_V2.Init(); }
        catch (Exception ex) { Log.Error("SQLite is not available", ex); }
    }

    /// <summary>Reading the database can take almost half a second, so this doesn't run on the UI thread.</summary>
    /// <returns>False when nothing could be opened.</returns>
    public static Task<bool> ActivateAsync(NotifItem item)
    {
        AllowSetForegroundWindow(-1); // the app comes to the front in response to this click
        return StaTask.Run(() => { lock (Gate) return Activate(item); });
    }

    private static bool Activate(NotifItem item)
    {
        // The database isn't documented. If it changes, a click still opens the app, just not the exact message
        var t = ReadToast(item.Id) ?? new ToastInfo(item.AppId, "", "foreground");
        if (t.Aumid.Length == 0) return false;

        try
        {
            if (t.ActivationType == "protocol" && t.Launch.Length > 0)
            {
                Process.Start(new ProcessStartInfo(t.Launch) { UseShellExecute = true });
                return true;
            }

            if (TryComActivator(t.Aumid, t.Launch)) return true;

            if (t.Aumid.Contains('!') && TryActivateStoreApp(t.Aumid, t.Launch)) return true;

            Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{t.Aumid}") { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("A notification could not be opened", ex);
            return false;
        }
    }

    private record ToastInfo(string Aumid, string Launch, string ActivationType);

    private static ToastInfo? ReadToast(uint id)
    {
        try
        {
            DeleteCopy(); // a file left over from a crash must not be mixed with new ones
            Directory.CreateDirectory(CopyDir);
            foreach (var ext in new[] { "", "-wal", "-shm" })
            {
                var src = Path.Combine(DbDir, "wpndatabase.db" + ext);
                if (File.Exists(src)) File.Copy(src, Path.Combine(CopyDir, "wpndatabase.db" + ext));
            }

            using var con = new SqliteConnection($"Data Source={Path.Combine(CopyDir, "wpndatabase.db")};Pooling=False");
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT n.Payload, h.PrimaryId FROM Notification n " +
                              "JOIN NotificationHandler h ON h.RecordId = n.HandlerId WHERE n.Id = $id";
            cmd.Parameters.AddWithValue("$id", (long)id);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            string payload = r.GetValue(0) switch
            {
                byte[] b => Encoding.UTF8.GetString(b),
                string s => s,
                _ => "",
            };
            string aumid = r.GetString(1);

            var toast = XDocument.Parse(payload).Root;
            string launch = toast?.Attribute("launch")?.Value ?? "";
            string type = toast?.Attribute("activationType")?.Value ?? "foreground";
            return new ToastInfo(aumid, launch, type);
        }
        catch (Exception ex)
        {
            Log.Error("The notification database could not be read", ex);
            return null;
        }
        finally { DeleteCopy(); }
    }

    /// <summary>It holds the text of every notification, so it doesn't stay around.</summary>
    private static void DeleteCopy()
    {
        try { if (Directory.Exists(CopyDir)) Directory.Delete(CopyDir, recursive: true); }
        catch (Exception ex) { Log.Error("The copy of the notification database could not be deleted", ex); }
    }

    [ComImport, Guid("53E31837-6600-4A81-9395-75CFFE746F94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INotificationActivationCallback
    {
        void Activate([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                      [MarshalAs(UnmanagedType.LPWStr)] string invokedArgs,
                      IntPtr data, uint count);
    }

    private static bool TryComActivator(string aumid, string args)
    {
        try
        {
            string? clsid = null;
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var k = root.OpenSubKey($@"Software\Classes\AppUserModelId\{aumid}");
                clsid = k?.GetValue("CustomActivator") as string;
                if (clsid != null) break;
            }
            if (clsid == null) return false;

            var type = Type.GetTypeFromCLSID(new Guid(clsid));
            if (type == null || Activator.CreateInstance(type) is not INotificationActivationCallback cb) return false;
            cb.Activate(aumid, args, IntPtr.Zero, 0);
            Marshal.ReleaseComObject(cb);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("An app didn't take its notification", ex);
            return false;
        }
    }

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                                [MarshalAs(UnmanagedType.LPWStr)] string? arguments, int options, out uint processId);
    }

    private static bool TryActivateStoreApp(string aumid, string args)
    {
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"));
            if (type == null || Activator.CreateInstance(type) is not IApplicationActivationManager mgr) return false;
            int hr = mgr.ActivateApplication(aumid, args.Length > 0 ? args : null, 0, out _);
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
}
