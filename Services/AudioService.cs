using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace NotchWin.Services;

public sealed class AudioService : IDisposable
{
    private readonly MMDeviceEnumerator _devices = new();
    private readonly OutputWatcher _watcher;
    private MMDevice? _output;
    private volatile bool _outputChanged = true;

    public AudioService()
    {
        _watcher = new OutputWatcher(() => _outputChanged = true);
        _devices.RegisterEndpointNotificationCallback(_watcher);
    }

    /// <summary>0 to 1; 0 as well when there is no sound output.</summary>
    public double Volume
    {
        get => Read(d => d.AudioEndpointVolume.MasterVolumeLevelScalar);
        set => Change(d => d.AudioEndpointVolume.MasterVolumeLevelScalar = (float)Math.Clamp(value, 0, 1));
    }

    public bool Muted
    {
        get => Read(d => d.AudioEndpointVolume.Mute);
        set => Change(d => d.AudioEndpointVolume.Mute = value);
    }

    /// <summary>How loud the sound is right now, 0 to 1. Only the level is read, never the sound itself.</summary>
    public double Peak => Read(d => d.AudioMeterInformation.MasterPeakValue);

    private T? Read<T>(Func<MMDevice, T> read)
    {
        try { return Output() is { } d ? read(d) : default; }
        catch (Exception ex) { Lost(ex); return default; }
    }

    private void Change(Action<MMDevice> change)
    {
        try { if (Output() is { } d) change(d); }
        catch (Exception ex) { Lost(ex); }
    }

    private void Lost(Exception ex)
    {
        Log.Error("The sound output could not be used", ex);
        _outputChanged = true;
    }

    /// <summary>Asking Windows for the output takes milliseconds, so it is kept until another one is chosen.</summary>
    private MMDevice? Output()
    {
        if (!_outputChanged) return _output;
        _outputChanged = false;
        _output?.Dispose();
        _output = _devices.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            ? _devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) : null;
        return _output;
    }

    public void Dispose()
    {
        _devices.UnregisterEndpointNotificationCallback(_watcher);
        _output?.Dispose();
        _devices.Dispose();
    }

    private sealed class OutputWatcher(Action changed) : IMMNotificationClient
    {
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) => changed();
        public void OnDeviceStateChanged(string deviceId, DeviceState newState) => changed();
        public void OnDeviceAdded(string pwstrDeviceId) => changed();
        public void OnDeviceRemoved(string deviceId) => changed();
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}
