using System.Runtime.InteropServices;
using Notch.Interop;

namespace Notch.Services;

/// <summary>
/// The system volume of the default speakers or headphones: its level, whether it is
/// muted, and a notification whenever either changes.
/// </summary>
/// <remarks>
/// Events are raised on background threads. All audio calls are made from background
/// threads too, which is what the audio API expects.
/// </remarks>
public sealed class VolumeService
{
    const int RenderDevices = 0;   // playback, as opposed to recording
    const int ConsoleRole = 0;     // the device system sounds and the volume keys use
    const int AllContexts = 23;

    readonly object _gate = new();
    readonly Listener _listener;
    readonly DeviceWatcher _deviceWatcher;
    IMMDeviceEnumerator? _watchedEnumerator;
    IAudioEndpointVolume? _endpoint;
    string? _deviceId;
    Timer? _rebind;

    public VolumeService()
    {
        _listener = new Listener(OnNotified);
        _deviceWatcher = new DeviceWatcher(() => Task.Run(Bind));
    }

    /// <summary>0 to 1.</summary>
    public double Level { get; private set; }
    public bool IsMuted { get; private set; }

    /// <summary>The level or mute state is now known or has changed.</summary>
    public event Action? Changed;

    /// <summary>Somebody changed the volume: the volume keys, an app, the notch itself.</summary>
    public event Action? Adjusted;

    public void Start()
    {
        // The default device changes when headphones are plugged in or a Bluetooth
        // speaker connects. Windows says when; the slow timer is a fallback for when there
        // was no device yet or the audio service restarted.
        _rebind = new Timer(_ =>
        {
            WatchDevices();
            Bind();
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(30));
    }

    double? _pendingLevel;
    bool _applyingLevel;

    /// <summary>Sets the volume, 0 to 1, and unmutes. Rapid calls (a drag) are coalesced.</summary>
    public void SetLevel(double level)
    {
        level = Math.Clamp(level, 0, 1);
        lock (_gate)
        {
            _pendingLevel = level;
            if (_applyingLevel) return;
            _applyingLevel = true;
        }

        Task.Run(() =>
        {
            while (true)
            {
                IAudioEndpointVolume? endpoint;
                double next;
                bool unmute;
                lock (_gate)
                {
                    if (_pendingLevel is not { } pending)
                    {
                        _applyingLevel = false;
                        return;
                    }
                    next = pending;
                    _pendingLevel = null;
                    endpoint = _endpoint;
                    unmute = IsMuted;
                }

                try
                {
                    var context = Guid.Empty;
                    endpoint?.SetMasterVolumeLevelScalar((float)next, ref context);
                    if (unmute) endpoint?.SetMute(false, ref context);
                }
                catch
                {
                }
            }
        });
    }

    public void ToggleMute()
    {
        Task.Run(() =>
        {
            IAudioEndpointVolume? endpoint;
            bool mute;
            lock (_gate)
            {
                endpoint = _endpoint;
                mute = !IsMuted;
            }

            try
            {
                var context = Guid.Empty;
                endpoint?.SetMute(mute, ref context);
            }
            catch
            {
                // The device went away.
            }
        });
    }

    /// <summary>Attaches to the current default playback device, if it isn't the one already followed.</summary>
    void Bind()
    {
        bool bound = false;

        lock (_gate)
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                if (enumerator.GetDefaultAudioEndpoint(RenderDevices, ConsoleRole, out var device) != 0 || device == null)
                    return;

                device.GetId(out string? id);
                if (id == _deviceId && _endpoint != null) return;

                var interfaceId = typeof(IAudioEndpointVolume).GUID;
                if (device.Activate(ref interfaceId, AllContexts, IntPtr.Zero, out object? instance) != 0
                    || instance is not IAudioEndpointVolume endpoint)
                    return;

                try
                {
                    _endpoint?.UnregisterControlChangeNotify(_listener);
                }
                catch
                {
                    // The old device is already gone.
                }

                endpoint.RegisterControlChangeNotify(_listener);
                endpoint.GetMasterVolumeLevelScalar(out float level);
                endpoint.GetMute(out bool muted);

                _endpoint = endpoint;
                _deviceId = id;
                Level = level;
                IsMuted = muted;
                bound = true;
            }
            catch
            {
                // No audio device, or the audio service is restarting. Tried again shortly.
            }
        }

        if (bound) Changed?.Invoke();
    }

    void OnNotified(float level, bool muted)
    {
        lock (_gate)
        {
            // Windows also reports changes that leave the level where it was.
            if (Math.Abs(level - Level) < 0.004 && muted == IsMuted) return;
            Level = level;
            IsMuted = muted;
        }

        Changed?.Invoke();
        Adjusted?.Invoke();
    }

    void WatchDevices()
    {
        if (_watchedEnumerator != null) return;
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (enumerator.RegisterEndpointNotificationCallback(_deviceWatcher) == 0)
                _watchedEnumerator = enumerator;
        }
        catch
        {
        }
    }

    sealed class DeviceWatcher : IMMNotificationClient
    {
        readonly Action _changed;

        public DeviceWatcher(Action changed) => _changed = changed;

        public int OnDefaultDeviceChanged(int dataFlow, int role, string? id)
        {
            if (dataFlow == RenderDevices && role == ConsoleRole) _changed();
            return 0;
        }

        public int OnDeviceStateChanged(string? id, int newState) => 0;
        public int OnDeviceAdded(string? id) => 0;
        public int OnDeviceRemoved(string? id) => 0;
        public int OnPropertyValueChanged(string? id, PropertyKey key) => 0;
    }

    /// <summary>The object Windows calls back into.</summary>
    sealed class Listener : IAudioEndpointVolumeCallback
    {
        readonly Action<float, bool> _notified;

        public Listener(Action<float, bool> notified) => _notified = notified;

        public int OnNotify(IntPtr data)
        {
            if (data != IntPtr.Zero)
            {
                // The data starts with a 16-byte id, then the mute flag, then the level.
                bool muted = Marshal.ReadInt32(data, 16) != 0;
                float level = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(data, 20));
                _notified(level, muted);
            }
            return 0;
        }
    }
}
