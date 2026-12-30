using Microsoft.Win32.SafeHandles;
using NAudio.CoreAudioApi;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32;

namespace MosaicShell.Core.Services
{
    public sealed class WindowsAudioService : IAudioService
    {
        private readonly MMDeviceEnumerator _enum = new();
        private readonly MMDeviceNotificationClient _deviceEvents;
        private readonly DefaultEndpointBinding<MMDevice> _endpoint;
        private bool _disposed;

        public WindowsAudioService()
        {
            // The default device is not fixed for the process: at log-on it may not exist yet, and it can change later
            _endpoint = new DefaultEndpointBinding<MMDevice>(ResolveDefault, OnBound, OnUnbound);
            _deviceEvents = _enum.CreateNotificationClient(useSynchronizationContext: false);
            _deviceEvents.DefaultDeviceChanged += (_, _) => Rebind();
            _deviceEvents.DeviceAdded += (_, _) => Rebind();
            _deviceEvents.DeviceRemoved += (_, _) => Rebind();
            _deviceEvents.DeviceStateChanged += (_, _) => Rebind();
            _ = _endpoint.Run(_ => 0, 0);
        }

        public double MasterVolume
        {
            get => _endpoint.Run(d => (double)d.AudioEndpointVolume.MasterVolumeLevelScalar, 0d);
            set
            {
                float v = (float)VolumePercent.Quantize(value);
                bool set = _endpoint.Run(d =>
                {
                    float cur = d.AudioEndpointVolume.MasterVolumeLevelScalar;
                    if (Math.Abs(cur - v) < 0.004f) // <0.5% - already there
                    {
                        return false;
                    }
                    // Pre-arm filter so our own write's notification doesn't look like an external change
                    _lastVol = v;
                    d.AudioEndpointVolume.MasterVolumeLevelScalar = v;
                    return true;
                }, false);
                if (set)
                {
                    Adjusted?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public bool IsMuted
        {
            get => _endpoint.Run(d => d.AudioEndpointVolume.Mute, false);
            set => _ = _endpoint.Run(d =>
            {
                d.AudioEndpointVolume.Mute = value;
                return 0;
            }, 0);
        }

        private MMDevice? ResolveDefault()
        {
            return _enum.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }

        private void OnBound(MMDevice device)
        {
            _lastVol = device.AudioEndpointVolume.MasterVolumeLevelScalar;
            _lastMute = device.AudioEndpointVolume.Mute;
            device.AudioEndpointVolume.OnVolumeNotification += OnVol;
        }

        private void OnUnbound(MMDevice device)
        {
            try { device.AudioEndpointVolume.OnVolumeNotification -= OnVol; } catch { /* ignore */ }
            device.Dispose();
        }

        // Runs on the Windows audio worker thread, which must not call back into the audio stack: flag, then rebind off-thread
        private void Rebind()
        {
            if (_disposed)
            {
                return;
            }

            _endpoint.MarkStale();
            _ = Task.Run(() => _endpoint.Run(_ => 0, 0));
        }

        public event EventHandler? Changed;

        public event EventHandler? Adjusted;

        private float _lastVol = float.NaN;
        private bool _lastMute;

        private void OnVol(AudioVolumeNotificationData data)
        {
            // Ignore no-op notifications some drivers emit without a real change
            float vol = data.MasterVolume;
            bool mute = data.Muted;
            if (!float.IsNaN(_lastVol)
                && Math.Abs(vol - _lastVol) < 0.004f // ignore sub-percent endpoint noise
                && mute == _lastMute)
            {
                return;
            }

            _lastVol = vol;
            _lastMute = mute;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _deviceEvents.Dispose();
            _endpoint.Dispose();
            _enum.Dispose();
        }
    }

    public sealed class WindowsAppAudioService : IAppAudioService
    {
        private readonly MMDeviceEnumerator _enum = new();
        private readonly MMDeviceNotificationClient _deviceEvents;
        private readonly DefaultEndpointBinding<MMDevice> _endpoint;

        public WindowsAppAudioService()
        {
            _endpoint = new DefaultEndpointBinding<MMDevice>(
                () => _enum.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia),
                null,
                device => device.Dispose());
            _deviceEvents = _enum.CreateNotificationClient(useSynchronizationContext: false);
            _deviceEvents.DefaultDeviceChanged += (_, _) => _endpoint.MarkStale();
            _deviceEvents.DeviceAdded += (_, _) => _endpoint.MarkStale();
            _deviceEvents.DeviceRemoved += (_, _) => _endpoint.MarkStale();
            _deviceEvents.DeviceStateChanged += (_, _) => _endpoint.MarkStale();
        }

        public event EventHandler? SessionsChanged;

        private SessionCollection? Sessions()
        {
            return _endpoint.Run(d => d.AudioSessionManager.Sessions, null);
        }

        public IReadOnlyList<AppAudioSession> GetSessions()
        {
            List<AppAudioSession> list = [];
            SessionCollection? managers = Sessions();
            if (managers is null)
            {
                return list;
            }

            for (int i = 0; i < managers.Count; i++)
            {
                using AudioSessionControl s = managers[i];
                if (s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired)
                {
                    continue;
                }

                (string? description, string? processName, string? iconSource) = ProcessNames(s);
                string name = AppAudioSessionNamePolicy.Resolve(
                    s.DisplayName, s.IsSystemSoundsSession, ResolveIndirectString, description, processName);

                string id = s.GetSessionIdentifier ?? $"{i}";
                list.Add(new AppAudioSession(id, name, s.SimpleAudioVolume.Volume, s.SimpleAudioVolume.Mute, iconSource));
            }

            return list;
        }

        /// <summary>The session process's file description, name and icon source, read once per process (Mixdeck refreshes every 2 s).</summary>
        private (string? Description, string? Name, string? IconSource) ProcessNames(AudioSessionControl session)
        {
            uint pid;
            try
            {
                pid = session.GetProcessID;
            }
            catch (Exception)
            {
                return default;
            }

            if (pid == 0)
            {
                return default;
            }

            lock (_processNames)
            {
                if (_processNames.TryGetValue(pid, out (string?, string?, string?) cached))
                {
                    return cached;
                }
            }

            (string?, string?, string?) names;
            try
            {
                using System.Diagnostics.Process process = System.Diagnostics.Process.GetProcessById((int)pid);
                string? description = null;
                try
                {
                    description = process.MainModule?.FileVersionInfo.FileDescription;
                }
                catch (Exception)
                {
                    // Elevated or protected processes refuse their modules; the process name still reads.
                }

                names = (description, process.ProcessName, IconSourceOf(pid));
            }
            catch (Exception)
            {
                return default;
            }

            lock (_processNames)
            {
                _processNames[pid] = names;
            }

            return names;
        }

        private readonly Dictionary<uint, (string?, string?, string?)> _processNames = [];

        /// <summary>The app as Start knows it for a Store app, whose files carry no icon of their own; else the program's file.</summary>
        private static unsafe string? IconSourceOf(uint pid)
        {
            using SafeFileHandle process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (process.IsInvalid)
            {
                return null;
            }

            char* text = stackalloc char[1024];
            uint length = 1024;
            HANDLE handle = new(process.DangerousGetHandle());
            if (PInvoke.GetApplicationUserModelId(handle, &length, text) == WIN32_ERROR.ERROR_SUCCESS)
            {
                return WindowsAppIcons.AppsFolder + new string(text);
            }

            length = 1024;
            return PInvoke.QueryFullProcessImageName(handle, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, text, &length) ? new string(text, 0, (int)length) : null;
        }

        private static string? ResolveIndirectString(string source)
        {
            System.Text.StringBuilder buffer = new(512);
            return SHLoadIndirectString(source, buffer, buffer.Capacity, IntPtr.Zero) == 0 ? buffer.ToString() : null;
        }

        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SHLoadIndirectString(
            string pszSource, System.Text.StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

        public void SetVolume(string sessionId, double volume)
        {
            foreach (AudioSessionControl s in Enumerate())
            {
                if (!string.Equals(s.GetSessionIdentifier, sessionId, StringComparison.Ordinal))
                {
                    s.Dispose();
                    continue;
                }

                s.SimpleAudioVolume.Volume = Math.Clamp((float)volume, 0f, 1f);
                s.Dispose();
                SessionsChanged?.Invoke(this, EventArgs.Empty);
                return;
            }
        }

        public void SetMuted(string sessionId, bool muted)
        {
            foreach (AudioSessionControl s in Enumerate())
            {
                if (!string.Equals(s.GetSessionIdentifier, sessionId, StringComparison.Ordinal))
                {
                    s.Dispose();
                    continue;
                }

                s.SimpleAudioVolume.Mute = muted;
                s.Dispose();
                SessionsChanged?.Invoke(this, EventArgs.Empty);
                return;
            }
        }

        private IEnumerable<AudioSessionControl> Enumerate()
        {
            SessionCollection? managers = Sessions();
            if (managers is null)
            {
                yield break;
            }

            for (int i = 0; i < managers.Count; i++)
            {
                yield return managers[i];
            }
        }

        public void Dispose()
        {
            _deviceEvents.Dispose();
            _endpoint.Dispose();
            _enum.Dispose();
        }
    }
}
