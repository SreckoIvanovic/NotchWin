using System.Management;

namespace NotchWin.Services;

/// <summary>Brightness of a laptop's display. WMI is slow, so it is never asked on the UI thread.</summary>
public sealed class BrightnessService
{
    private readonly object _gate = new();
    private int? _pending;
    private bool _writing;
    private int _reading;

    /// <summary>0 to 100. Null when it can't be changed, as on most external displays, or isn't known yet.</summary>
    public int? Level { get; private set; }

    public async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _reading, 1) == 1) return;
        try
        {
            int? level = await Task.Run(Read);
            // While it is being changed, the display still reports the old value
            lock (_gate) if (!_writing) Level = level;
        }
        finally { Volatile.Write(ref _reading, 0); }
    }

    private static int? Read()
    {
        try
        {
            using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            using var found = s.Get();
            foreach (ManagementObject o in found)
                using (o) return Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.NotSupported) { } // no such display: not an error
        catch (Exception ex) { Log.Error("The brightness could not be read", ex); }
        return null;
    }

    public void Set(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        lock (_gate)
        {
            Level = percent;
            _pending = percent;
            if (_writing) return;
            _writing = true;
        }
        Task.Run(WriteLoop);
    }

    private void WriteLoop()
    {
        while (true)
        {
            int value;
            lock (_gate)
            {
                if (_pending is not { } p) { _writing = false; return; }
                value = p;
                _pending = null;
            }
            try
            {
                using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                using var found = s.Get();
                foreach (ManagementObject o in found)
                    using (o) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)value });
            }
            catch (Exception ex) { Log.Error("The brightness could not be changed", ex); }
        }
    }
}
