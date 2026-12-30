using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Capability hotkeys through RegisterHotKey on a message-only window. RegisterHotKey and UnregisterHotKey refuse a
    /// window owned by another thread (ERROR_WINDOW_OF_OTHER_THREAD), so every call runs on the window's own thread
    /// (<see cref="WindowsMessageWindow.Run{T}"/>); the tables are touched only there, where WM_HOTKEY also reads them.
    /// What Windows keeps for itself comes through <see cref="WindowsShortcutHook"/>.
    /// </summary>
    public sealed class WindowsHotkeyService : IHotkeyService
    {
        private const uint WmHotkey = 0x0312;
        private readonly Dictionary<string, int> _ids = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<int, Action> _callbacks = [];
        private int _nextId = 1;
        private readonly WindowsMessageWindow _window;
        private WindowsShortcutHook? _hook;

        /// <summary>Win+Space changes the keyboard language.</summary>
        public IReadOnlyList<string> TakesFromSystem { get; } = ["Win+Space"];

        public WindowsHotkeyService()
        {
            _window = new WindowsMessageWindow("MosaicShell.Hotkeys", (message, wParam, _) =>
            {
                if (message != WmHotkey)
                {
                    return false;
                }

                OnHotkey((int)wParam);
                return true;
            });
        }

        public bool Register(string id, ModifierKeys modifiers, int virtualKey, Action callback)
        {
            return _window.Run(() =>
            {
                UnregisterOnWindowThread(id);
                int hotkeyId = _nextId++;
                bool hooked = TakesFromSystem.Contains(Capabilities.BuiltIn.HotkeyGestureParser.Format(modifiers, virtualKey));
                // MOD_NOREPEAT = 0x4000 avoids key-repeat floods
                uint fsModifiers = (uint)modifiers | 0x4000u;
                if (!RegisterHotKey(_window.Handle, hotkeyId, fsModifiers, (uint)(hooked ? WindowsShortcutHook.StandIn : virtualKey)))
                {
                    return false;
                }

                if (hooked && !(_hook ??= new WindowsShortcutHook()).Add(id, modifiers, virtualKey))
                {
                    _ = UnregisterHotKey(_window.Handle, hotkeyId);
                    return false;
                }

                _ids[id] = hotkeyId;
                _callbacks[hotkeyId] = callback;
                return true;
            }, fallback: false);
        }

        public void Unregister(string id)
        {
            _ = _window.Run(() =>
            {
                UnregisterOnWindowThread(id);
                return true;
            }, fallback: false);
        }

        private void UnregisterOnWindowThread(string id)
        {
            if (!_ids.Remove(id, out int hotkeyId))
            {
                return;
            }

            _hook?.Remove(id);
            _ = UnregisterHotKey(_window.Handle, hotkeyId);
            _ = _callbacks.Remove(hotkeyId);
        }

        private void OnHotkey(int id)
        {
            if (_callbacks.TryGetValue(id, out Action? cb))
            {
                cb();
            }
        }

        public void Dispose()
        {
            _ = _window.Run(() =>
            {
                foreach (int id in _ids.Values)
                {
                    _ = UnregisterHotKey(_window.Handle, id);
                }

                _ids.Clear();
                _callbacks.Clear();
                return true;
            }, fallback: false);
            _hook?.Dispose();
            _window.Dispose();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }

    public sealed class WindowsAudioLevelService : IAudioLevelService
    {
        private WasapiRecorder? _capture;
        private MMDevice? _output;
        private bool _volumeInHardware;
        private float _gain = 1;
        private readonly AudioSampleWindow _window = new();
        private int _channels = 2;

        public int SampleRate { get; private set; } = 48000;

        public void CopyLatest(Span<float> mono)
        {
            _window.CopyTo(mono);
        }

        public void Start()
        {
            if (_capture is not null)
            {
                return;
            }

            try
            {
                using (MMDeviceEnumerator outputs = new())
                {
                    _output = outputs.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                }

                _volumeInHardware = _output.AudioEndpointVolume.HardwareSupport.HasFlag(EEndpointHardwareSupport.Volume);
                _capture = new WasapiRecorderBuilder()
                    .WithDevice(_output)
                    .WithLoopbackCapture()
                    .Build();
                _channels = _capture.WaveFormat.Channels;
                SampleRate = _capture.WaveFormat.SampleRate;
                _capture.DataAvailable += OnData;
                _capture.StartRecording();
            }
            catch
            {
                _capture = null;
                _output?.Dispose();
                _output = null;
            }
        }

        public void Stop()
        {
            if (_capture is null)
            {
                return;
            }

            try
            {
                _capture.DataAvailable -= OnData;
                _capture.StopRecording();
                _capture.Dispose();
            }
            catch { /* ignore */ }
            _capture = null;
            _output?.Dispose();
            _output = null;
        }

        private float Gain()
        {
            try
            {
                if (_output is { } output)
                {
                    _gain = LoopbackGain.For(output.AudioEndpointVolume.MasterVolumeLevel, _volumeInHardware);
                }
            }
            catch
            {
                // The output has just gone; the last volume still fits the sound it left behind.
            }

            return _gain;
        }

        private void OnData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
        {
            _ = devicePosition;
            _ = qpcPosition;

            // A silent buffer's bytes mean nothing; the window falls silent by itself.
            if ((flags & AudioClientBufferFlags.Silent) == 0)
            {
                _window.Append(buffer, _channels, Gain());
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }

    public sealed class WindowsAutostartService : IAutostartService
    {
        private static string ShortcutPath => InStartupFolder("MosaicShell.Host.lnk");

        /// <summary>What earlier releases wrote. A .url cannot pass arguments, so it is replaced on the next change.</summary>
        private static string LegacyShortcutPath => InStartupFolder("MosaicShell.Host.url");

        public bool IsEnabled => File.Exists(ShortcutPath) || File.Exists(LegacyShortcutPath);

        public void SetEnabled(bool enabled, bool inTray)
        {
            if (enabled)
            {
                string exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MosaicShell.Host.exe");
                WriteShortcut(ShortcutPath, exe, inTray);
                File.Delete(LegacyShortcutPath);
            }
            else
            {
                DeleteShortcuts();
            }
        }

        internal static void WriteShortcut(string shortcutPath, string exe, bool inTray)
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath)!);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            dynamic link = shell.CreateShortcut(shortcutPath);
            link.TargetPath = exe;
            link.Arguments = inTray ? Capabilities.Platform.HostLaunchOptions.TrayOnlyFlag : "";
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            link.Save();
        }

        internal static void DeleteShortcuts()
        {
            foreach (string path in new[] { ShortcutPath, LegacyShortcutPath })
            {
                // File.Delete throws when the Startup folder itself is missing.
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        private static string InStartupFolder(string fileName)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), fileName);
        }
    }

    /// <summary>
    /// The packaged (Store) copy starts at sign-in through the startup task its manifest declares: a Startup-folder
    /// shortcut would name the package's versioned folder, gone after the first update. The task's API is async only, so
    /// its state is read once in the background and kept here, and changes apply in the background too; nothing waits.
    /// </summary>
    public sealed class WindowsStartupTaskAutostartService : IAutostartService
    {
        private volatile bool _enabled;

        public WindowsStartupTaskAutostartService()
        {
            _ = RefreshAsync();
        }

        public bool IsEnabled => _enabled;

        /// <summary>
        /// Whether the startup task started this process. It passes no arguments, so the Host asks here and then reads the
        /// saved <see cref="Settings.HubSettings.StartInTray"/>. Only valid in a packaged process.
        /// </summary>
        public static bool StartedThisProcess()
        {
            try
            {
                return Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind
                    == Windows.ApplicationModel.Activation.ActivationKind.StartupTask;
            }
            catch (Exception)
            {
                // Unknown activation: start as from the Start menu, with the Hub showing.
                return false;
            }
        }

        /// <summary><paramref name="inTray"/> is not used: the task cannot carry it (<see cref="StartedThisProcess"/>).</summary>
        public void SetEnabled(bool enabled, bool inTray)
        {
            _enabled = enabled;
            _ = ApplyAsync(enabled);
        }

        private static bool IsOn(Windows.ApplicationModel.StartupTaskState state)
        {
            return state is Windows.ApplicationModel.StartupTaskState.Enabled
                or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
        }

        private async Task RefreshAsync()
        {
            try
            {
                Windows.ApplicationModel.StartupTask task =
                    await Windows.ApplicationModel.StartupTask.GetAsync(HostPlatform.AppPackagePolicy.StartupTaskId);
                _enabled = IsOn(task.State);
            }
            catch (Exception)
            {
                // No such task (a manifest without it): stays off.
            }
        }

        private async Task ApplyAsync(bool enabled)
        {
            try
            {
                // A shortcut written before this rule points into an old versioned package folder.
                WindowsAutostartService.DeleteShortcuts();
                Windows.ApplicationModel.StartupTask task =
                    await Windows.ApplicationModel.StartupTask.GetAsync(HostPlatform.AppPackagePolicy.StartupTaskId);
                if (enabled)
                {
                    // A task the user turned off in Task Manager or Settings (DisabledByUser) stays off: only they can undo it.
                    _enabled = IsOn(await task.RequestEnableAsync());
                }
                else
                {
                    task.Disable();
                    _enabled = false;
                }
            }
            catch (Exception)
            {
                await RefreshAsync();
            }
        }
    }
}