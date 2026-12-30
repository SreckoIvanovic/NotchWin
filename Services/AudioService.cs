using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace NotchWin.Services;

/// <summary>What the sound comes out of.</summary>
/// <param name="Container">The device that it is a part of. Bluetooth headphones have the same one in every list of Windows.</param>
public sealed record SoundOutput(string Id, bool Headphones, Guid Container);

public sealed class AudioService : IDisposable
{
    private const uint Headphones = 3, Headset = 5; // of Windows' EndpointFormFactor
    private static readonly PropertyKey FormFactor = new(new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0);
    private static readonly PropertyKey ContainerId = new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);

    private readonly MMDeviceEnumerator _devices = new();
    private readonly OutputWatcher _watcher;
    private MMDevice? _output;
    private volatile bool _outputChanged = true;

    public AudioService()
    {
        _watcher = new OutputWatcher(() => _outputChanged = true, () => OutputChanged?.Invoke());
        _devices.RegisterEndpointNotificationCallback(_watcher);
    }

    /// <summary>
    /// The level and whether it is muted, whoever changed it. It comes on another thread, and only for the output that
    /// was asked for last.
    /// </summary>
    public event Action<double, bool>? VolumeChanged;

    /// <summary>Windows plays the sound somewhere else. It comes on another thread.</summary>
    public event Action? OutputChanged;

    /// <summary>Null without a sound output.</summary>
    public SoundOutput? CurrentOutput => Read(d => new SoundOutput(d.ID,
        d.Properties.Contains(FormFactor) && d.Properties[FormFactor].Value is Headphones or Headset, ContainerOf(d)));

    /// <summary>See <see cref="SoundOutput"/>.</summary>
    internal static Guid ContainerOf(MMDevice d) => d.Properties.Contains(ContainerId) && d.Properties[ContainerId].Value is Guid id ? id : default;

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
        if (_output != null) _output.AudioEndpointVolume.OnVolumeNotification += v => VolumeChanged?.Invoke(v.MasterVolume, v.Muted);
        return _output;
    }

    public void Dispose()
    {
        _devices.UnregisterEndpointNotificationCallback(_watcher);
        _output?.Dispose();
        _devices.Dispose();
    }

    private sealed class OutputWatcher(Action changed, Action chosen) : IMMNotificationClient
    {
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            changed();
            if (flow == DataFlow.Render && role == Role.Multimedia) chosen(); // the other roles follow with a call of their own
        }

        public void OnDeviceStateChanged(string deviceId, DeviceState newState) => changed();
        public void OnDeviceAdded(string pwstrDeviceId) => changed();
        public void OnDeviceRemoved(string deviceId) => changed();
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}
