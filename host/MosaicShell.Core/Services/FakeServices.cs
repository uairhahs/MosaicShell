namespace MosaicShell.Core.Services
{
    /// <summary>Every change to it counts as one from outside.</summary>
    public sealed class FakeAudioService : IAudioService
    {
        public event EventHandler? Adjusted { add { } remove { } }

        public double MasterVolume
        {
            get;
            set
            {
                field = value;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        } = 0.5;

        public bool IsMuted
        {
            get;
            set
            {
                field = value;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler? Changed;
        public void Dispose() { }
    }

    public sealed class FakeAppAudioService : IAppAudioService
    {
        public List<AppAudioSession> Sessions { get; } = [];
        public event EventHandler? SessionsChanged;
        public IReadOnlyList<AppAudioSession> GetSessions()
        {
            return Sessions;
        }

        public void SetVolume(string sessionId, double volume)
        {
            int i = Sessions.FindIndex(s => s.Id == sessionId);
            if (i < 0)
            {
                return;
            }

            Sessions[i] = Sessions[i] with { Volume = volume };
            SessionsChanged?.Invoke(this, EventArgs.Empty);
        }
        public void SetMuted(string sessionId, bool muted)
        {
            int i = Sessions.FindIndex(s => s.Id == sessionId);
            if (i < 0)
            {
                return;
            }

            Sessions[i] = Sessions[i] with { IsMuted = muted };
            SessionsChanged?.Invoke(this, EventArgs.Empty);
        }
        public void Dispose() { }
    }

    public sealed class FakeMediaSessionService : IMediaSessionService
    {
        public MediaSessionInfo? Current
        {
            get;
            set
            {
                field = value;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler? Changed;
        public event EventHandler? ProgressChanged;
        public void PumpTimeline()
        {
            if (Current is { IsPlaying: true, DurationSeconds: > 0 })
            {
                Current = Current with
                {
                    PositionSeconds = Math.Min(Current.DurationSeconds, Current.PositionSeconds + 0.2)
                };
                ProgressChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public Task PlayPauseAsync()
        {
            if (Current is not null)
            {
                Current = Current with { IsPlaying = !Current.IsPlaying };
            }

            return Task.CompletedTask;
        }
        public Task NextAsync()
        {
            return Task.CompletedTask;
        }

        public Task PreviousAsync()
        {
            return Task.CompletedTask;
        }

        public Task SeekAsync(double positionSeconds)
        {
            return Task.CompletedTask;
        }

        public Task ToggleShuffleAsync()
        {
            return Task.CompletedTask;
        }

        public Task ToggleRepeatAsync()
        {
            return Task.CompletedTask;
        }

        /// <summary>How often the playing app was asked to come to the front.</summary>
        public int OpenAppCalls { get; private set; }

        public Task OpenAppAsync()
        {
            OpenAppCalls++;
            return Task.CompletedTask;
        }

        /// <summary>The last like asked for: true to like, false to remove it.</summary>
        public bool? LikeAsked { get; private set; }

        public Task ToggleLikeAsync(bool wantLiked)
        {
            LikeAsked = wantLiked;
            return Task.CompletedTask;
        }

        /// <summary>The last dislike asked for: true to dislike, false to remove it.</summary>
        public bool? DislikeAsked { get; private set; }

        public Task ToggleDislikeAsync(bool wantDisliked)
        {
            DislikeAsked = wantDisliked;
            return Task.CompletedTask;
        }

        public void Dispose() { }
    }

    public sealed class FakeSystemMetricsService : ISystemMetricsService
    {
        public SystemMetricsSnapshot Sample()
        {
            return new(
            10, 40, 6, 16, [new DiskMetric("C:", 100, 500)], Environment.MachineName);
        }

        public void Dispose() { }
    }

    public sealed class FakeAudioLevelService : IAudioLevelService
    {
        public int SampleRate => 48000;

        /// <summary>A steady 1 kHz tone at half volume.</summary>
        public void CopyLatest(Span<float> mono)
        {
            for (int i = 0; i < mono.Length; i++)
            {
                mono[i] = 0.5f * MathF.Sin(2 * MathF.PI * 1000 * i / SampleRate);
            }
        }

        public void Start() { }
        public void Stop() { }
        public void Dispose() { }
    }

    public sealed class FakeBrightnessService : IBrightnessService
    {
        public bool IsSupported => true;
        public double Brightness { get; set; } = 0.5;
    }

    public sealed class FakeHotkeyService : IHotkeyService
    {
        private readonly Dictionary<string, Action> _callbacks = [with(StringComparer.OrdinalIgnoreCase)];

        /// <summary>When true, every registration fails, as when another app holds the gesture.</summary>
        public bool FailRegistrations { get; set; }

        public IReadOnlyList<string> TakesFromSystem { get; init; } = [];

        public bool Register(string id, ModifierKeys modifiers, int virtualKey, Action callback)
        {
            if (FailRegistrations)
            {
                return false;
            }

            _callbacks[id] = callback;
            return true;
        }

        public void Unregister(string id)
        {
            _ = _callbacks.Remove(id);
        }

        public bool TryInvoke(string id)
        {
            if (!_callbacks.TryGetValue(id, out Action? cb))
            {
                return false;
            }

            cb();
            return true;
        }

        public void Dispose()
        {
            _callbacks.Clear();
        }
    }

    public sealed class FakeIdleService : IIdleService
    {
        public TimeSpan IdleTime { get; set; }
        public TimeSpan Threshold { get; set; } = TimeSpan.FromMinutes(5);
        public event EventHandler? IdleThresholdReached;
        public bool IsStarted { get; private set; }

        public void Start()
        {
            IsStarted = true;
        }

        public void Stop()
        {
            IsStarted = false;
        }

        public void RaiseIdle()
        {
            IdleThresholdReached?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            Stop();
        }
    }

    public sealed class FakeFullscreenProbe : IFullscreenProbe
    {
        public bool IsForegroundFullscreen { get; set; }
    }

    public sealed class FakeAutostartService : IAutostartService
    {
        public bool IsEnabled { get; private set; }
        public bool InTray { get; private set; }
        public void SetEnabled(bool enabled, bool inTray)
        {
            IsEnabled = enabled;
            InTray = inTray;
        }
    }

    /// <summary>Test double for the desktop's transparency switch.</summary>
    public sealed class FakeTransparencyEffects : ITransparencyEffects
    {
        public bool Enabled { get; set; } = true;
    }

    /// <summary>Test double for the desktop's accent colour.</summary>
    public sealed class FakeSystemAccent : ISystemAccent
    {
        public (byte A, byte R, byte G, byte B) Current { get; set; } = DefaultSystemAccent.Blue;
    }

    /// <summary>Has the windows of the apps in <see cref="Open"/>, and writes down which it was asked to show.</summary>
    public sealed class FakeRunningApps : IRunningApps
    {
        public HashSet<string> Open { get; } = [];
        public List<string> Shown { get; } = [];
        public bool CanShow { get; init; } = true;

        public bool TryShow(string launchTarget)
        {
            if (!Open.Contains(launchTarget))
            {
                return false;
            }

            Shown.Add(launchTarget);
            return true;
        }
    }

    public static class HostServicesFakes
    {
        /// <param name="features">What the pretend desktop can do; every feature when omitted.</param>
        /// <param name="transparencyEffects">The desktop's transparency switch; on when omitted.</param>
        /// <param name="accent">The desktop's accent colour; the default blue when omitted.</param>
        /// <param name="media">The media session; an empty pretend one when omitted.</param>
        /// <param name="systemCommands">Locking, restarting and the like; none when omitted.</param>
        /// <param name="runningApps">The open windows of the apps; none when omitted.</param>
        /// <param name="audio">The main volume; a pretend one when omitted.</param>
        /// <param name="brightnessChanges">Tells when the brightness changes; never when omitted.</param>
        public static HostServices Create(HostPlatform.DesktopFeatures? features = null, bool transparencyEffects = true, ISystemAccent? accent = null, IMediaSessionService? media = null, ISystemCommands? systemCommands = null, IRunningApps? runningApps = null, IAudioService? audio = null, IBrightnessChangeSource? brightnessChanges = null)
        {
            return new()
            {
                RunningApps = runningApps ?? new NoRunningApps(),
                Features = features ?? HostPlatform.DesktopFeatures.All,
                TransparencyEffects = new FakeTransparencyEffects { Enabled = transparencyEffects },
                Accent = accent ?? new FakeSystemAccent(),
                Audio = audio ?? new FakeAudioService(),
                AppAudio = new FakeAppAudioService(),
                Brightness = new FakeBrightnessService(),
                Media = media ?? new FakeMediaSessionService(),
                Hotkeys = new FakeHotkeyService(),
                Metrics = new FakeSystemMetricsService(),
                AudioLevels = new FakeAudioLevelService(),
                Autostart = new FakeAutostartService(),
                BrightnessChanges = brightnessChanges ?? new NullBrightnessChangeSource(),
                OsdSuppressor = new NullNativeOsdSuppressor(),
                LegacyVolumeKeys = new NullLegacyMediaKeyHook(),
                Idle = new FakeIdleService(),
                Fullscreen = new FakeFullscreenProbe(),
                LockKeys = new NullLockKeysService(),
                Airplane = new NullAirplaneModeService(),
                AudioDevices = new NullAudioDeviceService(),
                ShellFlyoutTriggers = new NullShellFlyoutTriggerSource(),
                SystemCommands = systemCommands ?? new NoSystemCommands(),
            };
        }
    }

    /// <summary>Test double: raise Triggered manually.</summary>
    public sealed class FakeShellFlyoutTriggerSource : IShellFlyoutTriggerSource
    {
        public bool IsActive { get; private set; }
        public event EventHandler<ShellFlyoutKind>? Triggered;
        public void Start()
        {
            IsActive = true;
        }

        public void Stop()
        {
            IsActive = false;
        }

        public void Dispose()
        {
            Stop();
        }

        public void Raise(ShellFlyoutKind kind)
        {
            Triggered?.Invoke(this, kind);
        }
    }
}
