using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace NotchWin.Services;

public sealed class Settings
{
    public bool AutoStart { get; set; } = true;

    public bool AutoHide { get; set; } = true;

    /// <summary>Notifications drop out of the notch when they arrive.</summary>
    public bool Banners { get; set; } = true;

    /// <summary>The closed notch says something short now and then, see <see cref="NotchWin.Message"/>.</summary>
    public bool Messages { get; set; } = true;

    /// <summary>The pill shows the cover and an equalizer while something is playing.</summary>
    public bool MusicInPill { get; set; } = true;

    /// <summary>What the notch looks like, by the name of a <see cref="NotchWin.Theme"/>.</summary>
    public string Theme { get; set; } = nameof(NotchWin.Theme.Black);

    /// <summary>The tabs from left to right. One that isn't here comes after them, so nobody misses a new one.</summary>
    public string[]? Tabs { get; set; }

    public string[]? HiddenTabs { get; set; }

    /// <summary>What the closed notch shows. Null until people choose, because it depends on whether the PC has a battery.</summary>
    public string[]? ClosedNotch { get; set; }

    /// <summary>How long the last timer was. The next one is suggested to be the same.</summary>
    public int TimerMinutes { get; set; } = 25;

    /// <summary>For how many minutes Keep awake stays on. 0 is until people switch it off.</summary>
    public int AwakeMinutes { get; set; }

    public string City { get; set; } = "";

    /// <summary>
    /// °F and miles per hour instead of °C and km/h. Null goes by the country the weather is for. The region set in Windows
    /// would not do: plenty of people outside the US keep the American one.
    /// </summary>
    public bool? Fahrenheit { get; set; }

    /// <summary>What people listened with last. Play opens it when nothing is playing.</summary>
    public string LastPlayer { get; set; } = "";

    /// <summary>
    /// The battery level that people have set in Windows for the saver, but only while it is on or off because they chose so
    /// in the notch. If NotchWin ends without putting that right, it does so at the next start.
    /// </summary>
    public uint? SaverLevel { get; set; }

    /// <summary>True right after the first start ever.</summary>
    [JsonIgnore] public bool FirstRun { get; private init; }

    /// <summary>Where the settings and the log are. Tests use a folder of their own.</summary>
    // The Store (MSIX) build keeps its files in the package's own LocalState folder, a real path that people can
    // open. Writes to %APPDATA% would be redirected by the package, so the file would not be where it seems to be.
    public static string Dir { get; internal set; } = NativeMethods.IsPackaged()
        ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NotchWin");
    public static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load() => Load(FilePath, Log.Write);

    internal static Settings Load(string path, Action<string>? log = null)
    {
        if (!File.Exists(path))
        {
            var s = new Settings { FirstRun = true };
            s.Save(path, log);
            return s;
        }

        return TryRead(path, log) ?? new Settings();
    }

    /// <summary>Makes one change and saves it, on top of what the file holds now: it may have been edited by hand meanwhile.</summary>
    public void Change(Action<Settings> change) => Change(FilePath, change, Log.Write);

    internal void Change(string path, Action<Settings> change, Action<string>? log = null)
    {
        if (File.Exists(path) && TryRead(path, log) is { } current)
            foreach (var p in InTheFile) p.SetValue(this, p.GetValue(current));
        change(this);
        Save(path, log);
    }

    private static readonly PropertyInfo[] InTheFile = typeof(Settings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => !p.IsDefined(typeof(JsonIgnoreAttribute))).ToArray();

    /// <summary>
    /// Null when the file can't be used. A typo must not cost people their settings, so an invalid file is left as it is
    /// and kept as a copy too, because the next change saves over it.
    /// </summary>
    private static Settings? TryRead(string path, Action<string>? log)
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path));
        }
        catch (JsonException ex)
        {
            log?.Invoke("settings.json is not valid: " + ex.Message);
            try { File.Copy(path, InvalidCopyPath(path), overwrite: true); }
            catch (Exception copyEx) { log?.Invoke("Could not keep a copy of settings.json: " + copyEx.Message); }
        }
        catch (Exception ex) { log?.Invoke("settings.json could not be read: " + ex.Message); }
        return null;
    }

    internal static string InvalidCopyPath(string path) => Path.ChangeExtension(path, ".invalid.json");

    internal void Save(string path, Action<string>? log = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Written next to it and then swapped in, so a crash or a power cut can't leave half a file behind
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) { log?.Invoke("settings.json could not be saved: " + ex.Message); }
    }
}

public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "NotchWin";
    private const string StartupTaskId = "NotchWinStartup"; // must match the TaskId in store/AppxManifest.xml

    /// <summary>Tells a start at sign-in apart from one by hand.</summary>
    private const string Argument = "--autostart";

    /// <summary>
    /// At sign-in a second copy is normal: the Run entry and the task both start one, so that one of them surely works.
    /// Someone who starts NotchWin a second time by hand is looking for it.
    /// </summary>
    public static bool StartedThis(string[] args)
    {
        if (args.Contains(Argument)) return true;
        try
        {
            return NativeMethods.IsPackaged() && Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind
                == Windows.ApplicationModel.Activation.ActivationKind.StartupTask;
        }
        catch (Exception ex)
        {
            Log.Error("Windows didn't say how NotchWin was started", ex);
            return false;
        }
    }

    public static void Apply(bool enabled)
    {
        if (NativeMethods.IsPackaged())
        {
            _ = ApplyPackagedAsync(enabled);
            return;
        }

        var exe = Environment.ProcessPath;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (enabled && exe != null) key.SetValue(Name, $"\"{exe}\" {Argument}");
            else key.DeleteValue(Name, false);
            Log.Write($"Run entry {(enabled ? "set to " + exe : "removed")}; now: {key.GetValue(Name)}");
        }
        catch (Exception ex) { Log.Write("Run entry failed: " + ex.Message); }

        Task.Run(() =>
        {
            try
            {
                if (enabled && exe != null) CreateLogonTask(exe);
                else RunSchtasks($"/Delete /TN \"{Name}\" /F");
            }
            catch (Exception ex) { Log.Write("Logon task failed: " + ex.Message); }
        });
    }

    // Store (MSIX) build: a packaged app can't use the Run key or Task Scheduler (its exe lives in
    // WindowsApps), so it uses the startup task declared in the package manifest instead.
    private static async Task ApplyPackagedAsync(bool enabled)
    {
        try
        {
            var task = await Windows.ApplicationModel.StartupTask.GetAsync(StartupTaskId);
            if (enabled)
            {
                var state = await task.RequestEnableAsync();
                Log.Write($"Startup task: {state}");
            }
            else
            {
                task.Disable();
                Log.Write("Startup task disabled");
            }
        }
        catch (Exception ex) { Log.Write("Startup task failed: " + ex.Message); }
    }

    private static void CreateLogonTask(string exe)
    {
        string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Starts NotchWin when you sign in.</Description></RegistrationInfo>
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{Esc(user)}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="Author"><UserId>{Esc(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>true</StartWhenAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>"{Esc(exe)}"</Command><Arguments>{Argument}</Arguments></Exec></Actions>
            </Task>
            """;
        var file = Path.Combine(Path.GetTempPath(), "NotchWin", "logon-task.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, xml, System.Text.Encoding.Unicode);
        RunSchtasks($"/Create /XML \"{file}\" /TN \"{Name}\" /F");
        Log.Write("Logon task registered");
    }

    private static string Esc(string s) => System.Security.SecurityElement.Escape(s) ?? s;

    private static void RunSchtasks(string args)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("schtasks.exe", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        p?.WaitForExit(15000);
    }
}

public static class Log
{
    private static string FilePath => Path.Combine(Settings.Dir, "log.txt");
    private static readonly object Gate = new();
    private static readonly Dictionary<string, string> LastErrors = new();

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 200_000) File.Delete(FilePath);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {msg}{Environment.NewLine}");
            }
        }
        catch { } // nowhere left to report it
    }

    /// <summary>
    /// For errors the notch can live with. Many of them would come back every few seconds, so each one is written only
    /// when it changes.
    /// </summary>
    public static void Error(string what, Exception ex)
    {
        if (IsNew(what, $"{ex.GetType().Name}: {ex.Message}")) Write($"{what}: {ex.GetType().Name}: {ex.Message}");
    }

    internal static bool IsNew(string what, string details)
    {
        lock (LastErrors)
        {
            if (LastErrors.TryGetValue(what, out var last) && last == details) return false;
            LastErrors[what] = details;
            return true;
        }
    }
}
