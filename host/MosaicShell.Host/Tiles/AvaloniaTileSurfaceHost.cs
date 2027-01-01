using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Kde;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Theming;
using MosaicShell.Host.Tiles.Slate;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tiles
{
    public sealed class AvaloniaTileSurfaceHost(
        HostServices services,
        IHostUiBridge hostUi,
        Action<string>? onClosedByUser = null) : ITileSurfaceHost
    {
        private readonly Dictionary<string, TileOverlayWindow> _windows = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly Dictionary<string, ScreenTileWindow> _covers = [with(StringComparer.OrdinalIgnoreCase)];

        /// <summary>Closed only to open again, which nobody has to hear about.</summary>
        private readonly HashSet<Window> _reopening = [];
        private readonly TilePlaces _places = new();

        /// <summary>The overlays to have ready, each with the window that waits for its turn. A window is shown once.</summary>
        private readonly Dictionary<string, TileOverlayWindow?> _ready = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly HostServices _services = services;
        private readonly IHostUiBridge _hostUi = hostUi;
        private readonly Action<string>? _onClosedByUser = onClosedByUser;
        private bool _leaving;
        private readonly SlateOverlay _slate = new(services, () => onClosedByUser?.Invoke(ModuleIds.Slate));

        public bool Show(string moduleId, out string? error)
        {
            return Show(moduleId, _places.Find(moduleId), out error);
        }

        public bool Show(string moduleId, TileSessionState? restore, out string? error)
        {
            try
            {
                if (IsSlate(moduleId))
                {
                    _slate.Show();
                    error = null;
                    return true;
                }

                if (_windows.ContainsKey(moduleId) || _covers.ContainsKey(moduleId))
                {
                    Focus(moduleId);
                    error = null;
                    return true;
                }

                if (!ModuleCatalog.TryGet(moduleId, out ModuleInfo? info) || info is null)
                {
                    // Still allow overlays for installed folders even if discovery failed earlier.
                    if (!ModuleCatalog.IsInstalled(moduleId))
                    {
                        error = $"Unknown module '{moduleId}'.";
                        return false;
                    }

                    info = new ModuleInfo(
                        moduleId,
                        moduleId,
                        "Installed module.",
                        ModuleKind.Capability);
                }

                TileOverlayWindow? ready = TakeReady(moduleId);
                Control surface = ready?.Surface ?? TileSurfaceFactory.Create(info, _services);
                if (surface is IScreenTile covering)
                {
                    covering.LookChanged += (_, _) => Dispatcher.UIThread.Post(() => Refresh(moduleId));
                    if (covering.Look is { } look)
                    {
                        Cover(info, surface, look);
                        error = null;
                        return true;
                    }
                }

                TileOverlayWindow window = ready ?? new(info, surface, _hostUi, _services.TransparencyEffects);
                window.Closing += (_, e) =>
                {
                    Remember(window);
                    // Sign-out and shutdown close every window, in any order, before the Host tears down.
                    if (e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown)
                    {
                        SaveForNextStart();
                    }
                };
                window.Closed += (_, _) =>
                {
                    // Before saving: a window that is gone says it is at 0,0 on X11.
                    if (_windows.TryGetValue(moduleId, out TileOverlayWindow? current) && current == window)
                    {
                        _ = _windows.Remove(moduleId);
                    }

                    PersistAll();
                    TellClosed(moduleId, window);
                    MakeReady(moduleId);
                };
                window.PropertyChanged += (_, e) =>
                {
                    if (e.Property == Window.WindowStateProperty
                        || e.Property == Layoutable.WidthProperty
                        || e.Property == Layoutable.HeightProperty)
                    {
                        PersistAll();
                    }
                };
                window.LockToggled += (_, _) => PersistAll();

                if (restore is not null)
                {
                    if (!window.FitsItsContent)
                    {
                        window.Width = Math.Max(window.MinWidth, restore.Width);
                        window.Height = Math.Max(window.MinHeight, restore.Height);
                    }

                    window.PutBack(restore);
                }
                else
                {
                    int offset = _windows.Count * 28;
                    window.Position = new PixelPoint(80 + offset, 80 + offset);
                }

                window.Show();
                _windows[moduleId] = window;
                PersistAll();
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>From now on, makes the overlay's next window as soon as there is time, or stops doing so.</summary>
        public void KeepReady(string moduleId, bool ready)
        {
            if (ready)
            {
                _ = _ready.TryAdd(moduleId, null);
                MakeReady(moduleId);
            }
            else if (_ready.Remove(moduleId, out TileOverlayWindow? unused))
            {
                unused?.Close();
            }
        }

        private void MakeReady(string moduleId)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_leaving && _ready.TryGetValue(moduleId, out TileOverlayWindow? made) && made is null
                    && !_windows.ContainsKey(moduleId) && ModuleCatalog.TryGet(moduleId, out ModuleInfo? info) && info is not null)
                {
                    TileOverlayWindow window = new(info, TileSurfaceFactory.Create(info, _services), _hostUi, _services.TransparencyEffects);
                    // Lays it out, which is most of the work of opening it.
                    window.Measure(Size.Infinity);
                    _ready[moduleId] = window;
                }
            }, DispatcherPriority.ApplicationIdle);
        }

        private TileOverlayWindow? TakeReady(string moduleId)
        {
            if (!_ready.TryGetValue(moduleId, out TileOverlayWindow? window) || window is null)
            {
                return null;
            }

            _ready[moduleId] = null;
            window.CatchUp();
            return window;
        }

        private void Cover(ModuleInfo info, Control surface, ScreenLook look)
        {
            ScreenTileWindow window = new(info, surface, look, _hostUi, ReducedMotion.IsOn);
            window.Closed += (_, _) =>
            {
                if (_covers.TryGetValue(info.Id, out ScreenTileWindow? current) && current == window)
                {
                    _ = _covers.Remove(info.Id);
                }

                TellClosed(info.Id, window);
            };
            _covers[info.Id] = window;
            window.Appear();
        }

        private void TellClosed(string moduleId, Window window)
        {
            // It can be open again before the last one has gone.
            bool isOpen = _windows.ContainsKey(moduleId) || _covers.ContainsKey(moduleId);
            if (!_reopening.Remove(window) && !isOpen)
            {
                _onClosedByUser?.Invoke(moduleId);
            }
        }

        /// <summary>Slate covers every screen, so it has windows of its own and no place to remember.</summary>
        private static bool IsSlate(string moduleId)
        {
            return moduleId.Equals(ModuleIds.Slate, StringComparison.OrdinalIgnoreCase);
        }

        public void Focus(string moduleId)
        {
            if (IsSlate(moduleId))
            {
                _slate.Focus();
                return;
            }

            if (_covers.TryGetValue(moduleId, out ScreenTileWindow? cover))
            {
                cover.Activate();
                return;
            }

            if (!_windows.TryGetValue(moduleId, out TileOverlayWindow? window))
            {
                return;
            }

            if (!window.IsVisible)
            {
                window.Show();
            }

            if (window.IsDesktopWidget)
            {
                window.SendToDesktop();
            }
            else
            {
                window.BringToFront();
                window.Activate();
            }
        }

        public void Close(string moduleId)
        {
            if (IsSlate(moduleId))
            {
                _slate.Close(fade: false);
                return;
            }

            if (_covers.Remove(moduleId, out ScreenTileWindow? cover))
            {
                if (_reopening.Contains(cover))
                {
                    cover.Close();
                }
                else
                {
                    cover.Leave();
                }

                return;
            }

            if (!_windows.TryGetValue(moduleId, out TileOverlayWindow? window))
            {
                return;
            }

            _ = _windows.Remove(moduleId);
            window.Close();
            PersistAll();
        }

        public void Refresh(string moduleId)
        {
            TileSessionState? state = null;
            if (_windows.TryGetValue(moduleId, out TileOverlayWindow? window))
            {
                state = window.CurrentPlace;
                _ = _reopening.Add(window);
            }
            else if (_covers.TryGetValue(moduleId, out ScreenTileWindow? cover))
            {
                _ = _reopening.Add(cover);
            }
            else
            {
                return;
            }

            Close(moduleId);
            _ = Show(moduleId, state, out _);
        }

        /// <summary>
        /// Saves the open widgets as MosaicShell goes away, and saves no more: each widget that closes on the way out
        /// would otherwise be taken off the list the next start opens.
        /// </summary>
        public void SaveForNextStart()
        {
            PersistAll();
            _leaving = true;
        }

        public void PersistAll()
        {
            if (_leaving)
            {
                return;
            }

            // An overlay goes when it is left, so only one that is pinned is there again at the next start.
            SessionStore.Save(_windows.Values.Where(w => w.IsDesktopWidget || ModuleOverlaySettings.IsPinned(w.ModuleId)).Select(w => w.State));
            foreach (TileOverlayWindow window in _windows.Values)
            {
                Remember(window);
            }
        }

        private void Remember(TileOverlayWindow window)
        {
            if (!_leaving)
            {
                _places.Remember(window.ModuleId, window.CurrentPlace);
            }
        }
    }

    /// <summary>
    /// Borderless desktop/capability frame. Content fills the shell (no nested title chrome).
    /// Desktop-widget chrome: drag whole surface; manage via right-click Ctx (align / Z / configure / close).
    /// </summary>
    public sealed class TileOverlayWindow : Window
    {
        /// <summary>How far a press moves before it is a drag.</summary>
        private const double DragDistance = 4;

        public string ModuleId { get; }
        public bool IsDesktopWidget { get; }

        /// <summary>True when the window takes the size its content asks for (<see cref="IFramelessTile"/>).</summary>
        public bool FitsItsContent { get; }

        /// <summary>Whether the user locked it in place: it cannot be dragged, resized or aligned.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>The user locked or unlocked it.</summary>
        public event EventHandler? LockToggled;

        /// <summary>The tile in it.</summary>
        public Control Surface { get; }

        /// <summary>What is behind the content now; see <see cref="WidgetBackgroundPolicy"/>.</summary>
        public WidgetBackdrop Backdrop { get; private set; }

        private readonly IHostUiBridge _hostUi;
        private readonly ITransparencyEffects _transparency;
        private readonly Panel _backdropLayers = new() { IsHitTestVisible = false };
        private readonly Border _content;
        private readonly Border _frame;
        private CornerRadius _corners;
        private TileZLayer _layer;
        private TileEdge _edge;
        private TileEdge _dragged;
        private PointerPressedEventArgs? _pressed;
        private bool _isSavingSize;

        /// <summary>Where the tile was last put.</summary>
        private AlignPreset? _place;
        private bool _movedByHand;

        /// <summary>Where it was put back, until it is moved: its size, and so what fits the screen, comes later.</summary>
        private PixelPoint? _putBackAt;
        private bool _isGone;
        private readonly ContextMenu _menu;
        private readonly MenuItem _align = new() { Header = "Align" };
        private readonly MenuItem _lock = new() { Header = "Lock in place", ToggleType = MenuItemToggleType.CheckBox };
        private readonly Stopwatch _hubAsked = new();
        private readonly OverlayDismissal? _dismissal;
        private readonly DispatcherTimer _dragPaused = new() { Interval = TimeSpan.FromMilliseconds(400) };
        private readonly DispatcherTimer _sizeSettled = new() { Interval = TimeSpan.FromMilliseconds(120) };
        private int _sizeChecks;

        public TileOverlayWindow(ModuleInfo info, Control surface, IHostUiBridge hostUi, ITransparencyEffects transparency)
        {
            _transparency = transparency;
            ModuleId = info.Id;
            _hostUi = hostUi;
            Surface = surface;
            IsDesktopWidget = info.Kind == ModuleKind.Widget;
            _layer = TileZLayerPolicy.InitialLayer(info.Kind, info.Id);

            Title = $"MosaicShell: {info.DisplayName}";
            FitsItsContent = surface is IFramelessTile;
            if (FitsItsContent)
            {
                SizeToContent = SizeToContent.WidthAndHeight;
                _dragPaused.Tick += (_, _) => SaveDraggedSize();
                Closing += (_, _) => SaveDraggedSize();
                _sizeSettled.Tick += (_, _) => CheckSize();
                Closed += (_, _) =>
                {
                    _dragPaused.Stop();
                    _sizeSettled.Stop();
                };
            }
            else
            {
                ApplyDefaultSize(info);
            }

            ModuleSettingsStore.Saved += OnSettingsSaved;
            NativeTranslucencyPlatform.Changed += OnBlurFound;
            Closed += (_, _) =>
            {
                ModuleSettingsStore.Saved -= OnSettingsSaved;
                NativeTranslucencyPlatform.Changed -= OnBlurFound;
            };
            if (surface is IFramelessTile drawing)
            {
                drawing.PresenceChanged += (_, _) => FollowPresence(drawing.Presence);
            }

            if (surface is ICardTile card)
            {
                card.CornerChanged += (_, _) => FollowCorner();
            }

            if (surface is IConfigurableTile configurable)
            {
                configurable.ConfigureRequested += (_, _) => Configure();
            }

            (surface as IBridgedTile)?.Connect(hostUi);
            ScalingChanged += (_, _) => ShapeBlur();
            // A drawing may be a slim one; the rest need room for their controls.
            MinWidth = FitsItsContent ? 48 : 160;
            MinHeight = FitsItsContent ? 48 : 100;
            CanResize = true;
            WindowDecorations = WindowDecorations.None;
            Topmost = TileZLayerPolicy.IsTopmost(_layer);
            ShowInTaskbar = false;
            // Turning a widget on in the Hub must not take the focus from the Hub.
            ShowActivated = !TileZLayerPolicy.IsBelow(_layer);
            Win32WindowChrome.GuardZOrder(this, toBottom => TileZLayerPolicy.MayRestack(_layer, toBottom));
            X11WindowState.ReassertOnShow(this);
            PropertyChanged += (_, e) =>
            {
                // The window manager clears BELOW when the window is hidden, as it does ABOVE; ask again once mapped.
                if (!OperatingSystem.IsWindows()
                    && e.Property == IsVisibleProperty && e.NewValue is true && TileZLayerPolicy.IsBelow(_layer))
                {
                    Dispatcher.UIThread.Post(() => ApplyLayer(_layer), DispatcherPriority.Background);
                }
            };
            Background = Brushes.Transparent;
            // docs: OS may suppress transparency (battery saver / RDP)
            TransparencyBackgroundFallback = ThemeTokens.Brush(ThemeTokens.CardFill);

            _content = new Border
            {
                Padding = new Thickness(surface is ICardTile ? 0 : IsDesktopWidget ? 12 : 14),
                Child = surface,
            };
            // Content is the frame: no title strip.
            _corners = Corners;
            _frame = new Border
            {
                CornerRadius = _corners,
                BorderThickness = new Thickness(surface is ICardTile ? 0 : 1),
                BorderBrush = Brushes.Transparent,
                ClipToBounds = true,
                Child = _content,
            };
            Panel shell = new() { Background = Brushes.Transparent, Children = { _backdropLayers, _frame } };
            // With nothing behind it a quiet widget would be hard to find and move, so the pointer brings out an outline.
            shell.PointerEntered += (_, _) =>
                _frame.BorderBrush = Backdrop == WidgetBackdrop.None ? ThemeTokens.Brush(ThemeTokens.ControlStroke) : Brushes.Transparent;
            shell.PointerExited += (_, _) => _frame.BorderBrush = Brushes.Transparent;
            ApplyBackdrop();

            // Ahead of the content, which would otherwise take the press or leave its own pointer shape.
            AddHandler(PointerMovedEvent, OnPointerMovedOverEdges, RoutingStrategies.Tunnel);
            AddHandler(PointerPressedEvent, OnEdgePointerPressed, RoutingStrategies.Tunnel);
            shell.PointerPressed += OnSurfacePointerPressed;
            shell.PointerMoved += OnSurfacePointerMoved;
            AddHandler(PointerReleasedEvent, (_, _) => _pressed = null, RoutingStrategies.Tunnel);
            shell.PointerCaptureLost += (_, _) => _pressed = null;
            _menu = BuildContextMenu();
            shell.ContextMenu = _menu;
            Content = shell;
            if (!IsDesktopWidget)
            {
                _dismissal = new OverlayDismissal(this, ModuleId, IsInUse);
            }

            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && !IsDesktopWidget
                    && ModuleOverlaySettings.CloseOnEscape(ModuleId))
                {
                    e.Handled = true;
                    Close();
                }
            };
        }

        /// <summary>Follows what changed while the window waited to be shown.</summary>
        public void CatchUp()
        {
            ApplyBackdrop();
            (Surface as IReadyTile)?.CatchUp();
        }

        /// <summary>How round the window is: as the theme's cards, or as its card asks.</summary>
        private CornerRadius Corners => Surface is ICardTile card ? new CornerRadius(card.Corner) : ThemeTokens.OverlayRadius();

        private void FollowCorner()
        {
            if (_corners != Corners)
            {
                _corners = Corners;
                _frame.CornerRadius = _corners;
                ApplyBackdrop();
            }
        }

        private void ApplyBackdrop()
        {
            CornerRadius corners = _corners;
            NativeTranslucencyBackend backend = Win32HostCompositionPolicy.NativeTranslucencyRenderingAvailable
                ? NativeTranslucencyPlatform.Backend
                : NativeTranslucencyBackend.None;
            Backdrop = _isGone
                ? WidgetBackdrop.None
                : WidgetBackgroundPolicy.Resolve(WidgetBackgroundPolicy.ChoiceFor(ModuleId), backend, _transparency.Enabled);
            bool frosted = Backdrop is WidgetBackdrop.Frost or WidgetBackdrop.FrostOverBlur;

            _backdropLayers.Children.Clear();
            if (Backdrop == WidgetBackdrop.Solid)
            {
                Border card = GlassFinish.Layer(corners, ThemeTokens.Brush(ThemeTokens.CardFill, 0.9));
                card.BorderBrush = ThemeTokens.Brush(ThemeTokens.ControlStroke);
                card.BorderThickness = new Thickness(1);
                _backdropLayers.Children.Add(card);
            }
            else if (Backdrop != WidgetBackdrop.None)
            {
                if (Backdrop == WidgetBackdrop.Frost)
                {
                    TesseraFlyoutMaterial frost = TesseraFlyoutMaterialFactory.Create(useAcrylic: true);
                    _backdropLayers.Children.Add(GlassFinish.Layer(corners, new SolidColorBrush(Color.FromArgb(
                        TesseraFlyoutMaterialFactory.GlassBaseAlpha(frost, lighterFrost: false),
                        NativeTranslucencyAcrylicSpec.TintR,
                        NativeTranslucencyAcrylicSpec.TintG,
                        NativeTranslucencyAcrylicSpec.TintB))));
                }

                _backdropLayers.Children.AddRange(GlassFinish.Layers(corners, frosted, backend));
            }

            // A drawing brings its own shadow, if any: this one would be blurred again for every frame of it.
            _content.Effect = Backdrop == WidgetBackdrop.Solid || (FitsItsContent && Surface is not ICardTile) ? null : GlassFinish.ContentShadow(frosted);
            TransparencyLevelHint = HasBlur && backend == NativeTranslucencyBackend.WindowsAcrylic
                ? [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Transparent]
                : [WindowTransparencyLevel.Transparent];
            ShapeBlur();
        }

        /// <summary>The background fades with the drawing. The system's blur cannot fade, so it goes at the end.</summary>
        private void FollowPresence(double presence)
        {
            _backdropLayers.Opacity = presence;
            if (_isGone != (presence <= 0))
            {
                _isGone = presence <= 0;
                ApplyBackdrop();
            }
        }

        private bool HasBlur => Backdrop is WidgetBackdrop.FrostOverBlur or WidgetBackdrop.PlainOverBlur;

        /// <summary>The system blurs a rectangle; this rounds it off like the card.</summary>
        private void ShapeBlur()
        {
            if (!HasBlur)
            {
                X11BlurBehind.Clear(this);
                Win32WindowChrome.ClearWindowRegion(this);
                return;
            }

            PixelSize size = PixelSize.FromSize(ClientSize, RenderScaling);
            int radius = (int)Math.Round(_corners.TopLeft * RenderScaling);
            X11BlurBehind.SetRegion(this, KWinBlurRegion.FromRoundedRect(size.Width, size.Height, radius));
            Win32WindowChrome.ApplyRoundRectRegion(this, size.Width, size.Height, radius);
        }

        /// <summary>On Linux the system's blur is found shortly after start, when widgets may already be open.</summary>
        private void OnBlurFound(object? sender, EventArgs e)
        {
            Dispatcher.UIThread.Post(ApplyBackdrop);
        }

        private void ApplyDefaultSize(ModuleInfo info)
        {
            if (info.Kind == ModuleKind.Widget)
            {
                Width = 340;
                Height = 300;
                return;
            }

            Width = 420;
            Height = 360;
        }

        public void SendToDesktop()
        {
            ApplyLayer(TileZLayer.Desktop);
        }

        public void BringToFront()
        {
            ApplyLayer(TileZLayer.AlwaysOnTop);
            Activate();
        }

        public void SetNormalZ()
        {
            ApplyLayer(TileZLayer.Normal);
        }

        /// <summary>Puts the window on <paramref name="layer"/> (see <see cref="TileZLayerPolicy"/>).</summary>
        private void ApplyLayer(TileZLayer layer)
        {
            _layer = layer;
            bool topmost = TileZLayerPolicy.IsTopmost(layer);
            bool below = TileZLayerPolicy.IsBelow(layer);
            if (OperatingSystem.IsWindows())
            {
                Topmost = topmost;
                // Avalonia Topmost cannot place HWND below other windows; SetWindowPos required.
                Win32WindowChrome.SetZOrder(this, below
                    ? Win32WindowChrome.HwndBottom
                    : topmost ? Win32WindowChrome.HwndTopmost : Win32WindowChrome.HwndNoTopmost);
                return;
            }

            // A window cannot be both above and below: drop BELOW before Topmost asks for ABOVE, add it after.
            bool canPlaceBelow = TileZLayerPolicy.CanPlaceBelow(isWindows: false, X11WindowLayer.HasDisplay());
            if (canPlaceBelow && !below && IsVisible)
            {
                _ = X11WindowLayer.SetBelow(this, below: false);
            }

            Topmost = topmost;
            if (canPlaceBelow && below && IsVisible)
            {
                _ = X11WindowLayer.SetBelow(this, below: true);
            }
        }

        public void AlignTo(AlignPreset preset)
        {
            AlignTo(preset, Screens?.ScreenFromWindow(this) ?? Screens?.Primary);
        }

        private void AlignTo(AlignPreset preset, Screen? screen)
        {
            if (screen is null)
            {
                return;
            }

            PixelRect wa = screen.WorkingArea;
            double scale = screen.Scaling > 0.1 ? screen.Scaling : 1.0;
            int w = (int)Math.Round(Bounds.Width * scale);
            int h = (int)Math.Round(Bounds.Height * scale);
            int x = preset switch
            {
                AlignPreset.TopLeft or AlignPreset.BottomLeft => wa.X + 16,
                AlignPreset.TopRight or AlignPreset.BottomRight => wa.X + wa.Width - w - 16,
                AlignPreset.Center or AlignPreset.HorizontalCenter or AlignPreset.VerticalCenter
                    or AlignPreset.TopCenter or AlignPreset.UpperCenter or AlignPreset.BottomCenter =>
                    wa.X + ((wa.Width - w) / 2),
                _ => Position.X
            };
            int y = preset switch
            {
                AlignPreset.TopLeft or AlignPreset.TopRight or AlignPreset.TopCenter => wa.Y + 16,
                AlignPreset.UpperCenter => wa.Y + (int)(wa.Height * 0.16),
                AlignPreset.BottomLeft or AlignPreset.BottomRight or AlignPreset.BottomCenter =>
                    wa.Y + wa.Height - h - 16,
                AlignPreset.Center or AlignPreset.HorizontalCenter or AlignPreset.VerticalCenter =>
                    wa.Y + ((wa.Height - h) / 2),
                _ => Position.Y
            };
            if (preset == AlignPreset.HorizontalCenter)
            {
                y = Position.Y;
            }

            if (preset == AlignPreset.VerticalCenter)
            {
                x = Position.X;
            }

            Position = new PixelPoint(x, y);
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            Win32WindowChrome.StandAlone(this);
            ShapeBlur();
            if (FitsItsContent && (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen)
            {
                MaxWidth = screen.WorkingArea.Width / screen.Scaling;
                MaxHeight = screen.WorkingArea.Height / screen.Scaling;
            }

            if (_movedByHand)
            {
                KeepOnScreen();
            }
            else
            {
                PutInPlace();
            }

            if (!TileZLayerPolicy.IsBelow(_layer))
            {
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                ApplyLayer(_layer);
            }
            else
            {
                // After the map has reached the window manager: EWMH applies a state message to a mapped window only.
                Dispatcher.UIThread.Post(() => ApplyLayer(_layer), DispatcherPriority.Background);
            }
        }

        /// <summary>Where and how big it is now.</summary>
        public TileSessionState State => new(ModuleId, Position.X, Position.Y, ClientSize.Width, ClientSize.Height) { IsLocked = IsLocked };

        /// <summary>What to come back to: null for a tile that is where it always opens.</summary>
        public TileSessionState? CurrentPlace => Surface is not IPlacedTile
            ? State
            : _movedByHand ? State with { MovedFrom = _place.ToString() } : null;

        /// <summary>Puts it where it was, unless its tile now opens somewhere else than it was moved from.</summary>
        public void PutBack(TileSessionState place)
        {
            SetLocked(IsDesktopWidget && place.IsLocked);
            if (Surface is IPlacedTile placed)
            {
                if (place.MovedFrom != placed.Place.ToString())
                {
                    return;
                }

                (_place, _movedByHand) = (placed.Place, true);
            }

            _putBackAt = new PixelPoint(place.X, place.Y);
            Position = _putBackAt.Value;
        }

        /// <summary>Moves an overlay that would reach past its screen, or was left on one that is gone, back onto it.</summary>
        private void KeepOnScreen()
        {
            if (IsDesktopWidget || (Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen)
            {
                return;
            }

            PixelPoint at = _putBackAt ?? Position;
            PixelRect free = screen.WorkingArea;
            PixelSize size = PixelSize.FromSize(ClientSize, screen.Scaling);
            Position = new PixelPoint(
                Math.Clamp(at.X, free.X, Math.Max(free.X, free.Right - size.Width)),
                Math.Clamp(at.Y, free.Y, Math.Max(free.Y, free.Bottom - size.Height)));
        }

        /// <summary>Puts the window where its tile opens (<see cref="IPlacedTile"/>).</summary>
        private void PutInPlace()
        {
            if (Surface is IPlacedTile placed)
            {
                (_place, _movedByHand) = (placed.Place, false);
                AlignTo(placed.Place, OpeningScreen());
            }
        }

        /// <summary>The main screen where the tile wants that, else the one in use: under the pointer, or where the window manager put the window.</summary>
        private Screen? OpeningScreen()
        {
            return Surface is IScreenChoice { OnMainScreen: true } ? Screens.Primary
                : Surface is IScreenChoice && Win32WindowChrome.PointerPosition() is { } pointer ? Screens.ScreenFromPoint(pointer) ?? Screens.Primary
                : Screens.ScreenFromWindow(this) ?? Screens.Primary;
        }

        private void SetLocked(bool locked)
        {
            IsLocked = locked;
            _lock.IsChecked = locked;
            _align.IsEnabled = !locked;
        }

        private void Configure()
        {
            _hubAsked.Restart();
            _hostUi.OpenModuleConfig(ModuleId);
        }

        /// <summary>
        /// Whether an overlay without the focus is still being used: through its menu, or its page in the Hub, which can
        /// take a moment to come up.
        /// </summary>
        private bool IsInUse()
        {
            return _menu.IsOpen || _hostUi.IsHubActive || (_hubAsked.IsRunning && _hubAsked.Elapsed < TimeSpan.FromSeconds(2));
        }

        private ContextMenu BuildContextMenu()
        {
            ContextMenu menu = new();

            MenuItem configure = new() { Header = "Configure in Hub" };
            configure.Click += (_, _) => Configure();
            _ = menu.Items.Add(configure);

            _ = _align.Items.Add(AlignItem("Center", AlignPreset.Center));
            _ = _align.Items.Add(AlignItem("Horizontally centered", AlignPreset.HorizontalCenter));
            _ = _align.Items.Add(AlignItem("Vertically centered", AlignPreset.VerticalCenter));
            _ = _align.Items.Add(new Separator());
            _ = _align.Items.Add(AlignItem("Top left", AlignPreset.TopLeft));
            _ = _align.Items.Add(AlignItem("Top center", AlignPreset.TopCenter));
            _ = _align.Items.Add(AlignItem("Top right", AlignPreset.TopRight));
            _ = _align.Items.Add(AlignItem("Bottom left", AlignPreset.BottomLeft));
            _ = _align.Items.Add(AlignItem("Bottom center", AlignPreset.BottomCenter));
            _ = _align.Items.Add(AlignItem("Bottom right", AlignPreset.BottomRight));
            _ = menu.Items.Add(_align);

            if (IsDesktopWidget)
            {
                _lock.Click += (_, _) =>
                {
                    SetLocked(!IsLocked);
                    LockToggled?.Invoke(this, EventArgs.Empty);
                };
                _ = menu.Items.Add(_lock);
            }

            MenuItem z = new() { Header = "Change Z layer" };
            MenuItem desk = new() { Header = "Desktop (behind windows)" };
            desk.Click += (_, _) => SendToDesktop();
            MenuItem normal = new() { Header = "Normal" };
            normal.Click += (_, _) => SetNormalZ();
            MenuItem top = new() { Header = "Always on top" };
            top.Click += (_, _) => BringToFront();
            _ = z.Items.Add(desk);
            _ = z.Items.Add(normal);
            _ = z.Items.Add(top);
            _ = menu.Items.Add(z);

            _ = menu.Items.Add(new Separator());

            MenuItem refresh = new() { Header = "Refresh" };
            refresh.Click += (_, _) => _hostUi.RefreshOverlay(ModuleId);
            _ = menu.Items.Add(refresh);

            MenuItem close = new() { Header = "Unload" };
            close.Click += (_, _) => Close();
            _ = menu.Items.Add(close);

            return menu;
        }

        private MenuItem AlignItem(string header, AlignPreset preset)
        {
            MenuItem item = new() { Header = header };
            item.Click += (_, _) =>
            {
                (_movedByHand, _putBackAt) = (true, null);
                AlignTo(preset);
            };
            return item;
        }

        /// <summary>The edge that can be dragged at <paramref name="at"/>; a locked widget has none.</summary>
        private TileEdge EdgeAt(Point at)
        {
            return IsLocked ? TileEdge.None : TileResizeEdges.At(at.X, at.Y, ClientSize.Width, ClientSize.Height, _corners.TopLeft);
        }

        private void OnPointerMovedOverEdges(object? sender, PointerEventArgs e)
        {
            PointerPoint point = e.GetCurrentPoint(this);
            if (point.Properties.IsLeftButtonPressed || point.Properties.IsRightButtonPressed)
            {
                return;
            }

            SettleResize();
            TileEdge edge = EdgeAt(point.Position);
            if (edge != _edge)
            {
                _edge = edge;
                Cursor = CursorFor(edge) is { } shape ? new Cursor(shape) : null;
            }
        }

        private void OnEdgePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            PointerPoint point = e.GetCurrentPoint(this);
            TileEdge grabbed = EdgeAt(point.Position);
            if (!point.Properties.IsLeftButtonPressed || EdgeOf(grabbed) is not { } edge)
            {
                return;
            }

            e.Handled = true;
            _dragged = grabbed;
            BeginResizeDrag(edge, e);
        }

        /// <summary>
        /// After a resize, by an edge or by the window manager, a window that fits its content has a fixed size. The
        /// content takes that size over and the window goes back to fitting it. The pointer moving with no button down
        /// is the sign that the drag is over: during it the window manager keeps the pointer to itself.
        /// </summary>
        /// <remarks>
        /// A window manager also shrinks a window that is too big for the screen. That is no choice of the user's, so the
        /// content keeps its size, and the window stays as it is: asking again would only have it shrunk again.
        /// </remarks>
        private void SettleResize()
        {
            if (Surface is IFramelessTile tile
                && SizeToContent != SizeToContent.WidthAndHeight
                && (_dragged != TileEdge.None || (Surface is not IGrowingTile && FitsTheScreen(tile.FullSize))))
            {
                SaveSize(tile);
                _dragged = TileEdge.None;
                FitContentAgain();
            }
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == SizeToContentProperty && SizeToContent != SizeToContent.WidthAndHeight
                && Surface is IGrowingTile and IFramelessTile && _dragged == TileEdge.None)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_dragged == TileEdge.None && FitsTheScreen(((IFramelessTile)Surface).FullSize))
                    {
                        FitContentAgain();
                    }
                });
            }

            if (change.Property == ClientSizeProperty && Surface is IGrowingTile)
            {
                _sizeChecks = 6;
                _sizeSettled.Stop();
                _sizeSettled.Start();
            }

            if (change.Property == ClientSizeProperty && HasBlur)
            {
                ShapeBlur();
            }

            if (change.Property == BoundsProperty && _place is not null && _dragged == TileEdge.None)
            {
                if (_movedByHand)
                {
                    KeepOnScreen();
                }
                else
                {
                    PutInPlace();
                }
            }

            if (change.Property == ClientSizeProperty && _dragged != TileEdge.None)
            {
                _dragPaused.Stop();
                _dragPaused.Start();
            }
        }

        /// <summary>
        /// The pointer may never come back to the widget after a drag, so its size is saved once it stops changing. The
        /// window is left alone: the button may still be down.
        /// </summary>
        private void SaveDraggedSize()
        {
            _dragPaused.Stop();
            if (_dragged != TileEdge.None && SizeToContent != SizeToContent.WidthAndHeight && Surface is IFramelessTile tile)
            {
                SaveSize(tile);
            }
        }

        /// <summary>Dragging one side sets the size by that side alone; the other follows, as far as the screen allows.</summary>
        private void SaveSize(IFramelessTile tile)
        {
            Size room = Surface.Bounds.Size;
            Size frame = ClientSize - room;
            _isSavingSize = true;
            tile.FitTo(_dragged switch
            {
                TileEdge.Left or TileEdge.Right => room.WithHeight(MaxHeight - frame.Height),
                TileEdge.Top or TileEdge.Bottom => room.WithWidth(MaxWidth - frame.Width),
                _ => room,
            });
            _isSavingSize = false;
        }

        /// <summary>
        /// The window must really have the size its content wants. Asked a few times after each change, because an older size
        /// can still arrive late.
        /// </summary>
        private void CheckSize()
        {
            if (!IsVisible || _dragged != TileEdge.None || --_sizeChecks <= 0)
            {
                _sizeSettled.Stop();
                return;
            }

            if (Math.Abs(ClientSize.Height - DesiredSize.Height) > 1 && FitsTheScreen(((IFramelessTile)Surface).FullSize))
            {
                InvalidateMeasure();
                FitContentAgain();
            }
            else
            {
                X11WindowLayer.AskAgainForSize(this, PixelSize.FromSize(ClientSize, RenderScaling));
            }
        }

        private bool FitsTheScreen(Size content)
        {
            Size frame = ClientSize - Surface.Bounds.Size;
            return content.Width + frame.Width <= MaxWidth && content.Height + frame.Height <= MaxHeight;
        }

        private void FitContentAgain()
        {
            Width = double.NaN;
            Height = double.NaN;
            SizeToContent = SizeToContent.WidthAndHeight;
        }

        /// <summary>A window the window manager has shrunk has a fixed size, and would not follow the content's new one.</summary>
        private void OnSettingsSaved(string moduleId)
        {
            if (moduleId == ModuleId && !_isSavingSize)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ApplyBackdrop();
                    _dismissal?.Follow();
                    _dragged = TileEdge.None;
                    if (Surface is IPlacedTile placed && placed.Place != _place)
                    {
                        PutInPlace();
                    }

                    if (FitsItsContent && SizeToContent != SizeToContent.WidthAndHeight)
                    {
                        FitContentAgain();
                    }
                });
            }
        }

        private static WindowEdge? EdgeOf(TileEdge edge)
        {
            return edge switch
            {
                TileEdge.Left => WindowEdge.West,
                TileEdge.Right => WindowEdge.East,
                TileEdge.Top => WindowEdge.North,
                TileEdge.Bottom => WindowEdge.South,
                TileEdge.TopLeft => WindowEdge.NorthWest,
                TileEdge.TopRight => WindowEdge.NorthEast,
                TileEdge.BottomLeft => WindowEdge.SouthWest,
                TileEdge.BottomRight => WindowEdge.SouthEast,
                _ => null,
            };
        }

        private static StandardCursorType? CursorFor(TileEdge edge)
        {
            return edge switch
            {
                TileEdge.Left => StandardCursorType.LeftSide,
                TileEdge.Right => StandardCursorType.RightSide,
                TileEdge.Top => StandardCursorType.TopSide,
                TileEdge.Bottom => StandardCursorType.BottomSide,
                TileEdge.TopLeft => StandardCursorType.TopLeftCorner,
                TileEdge.TopRight => StandardCursorType.TopRightCorner,
                TileEdge.BottomLeft => StandardCursorType.BottomLeftCorner,
                TileEdge.BottomRight => StandardCursorType.BottomRightCorner,
                _ => null,
            };
        }

        private void OnSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            // Drag from empty chrome / non-interactive padding; don't steal button/slider drags.
            if (IsLocked || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (e.Source is Button or Slider or TextBox or ComboBox)
            {
                return;
            }

            if (e.Source is Control c && (c is TextBox || AncestorsContainInteractive(c)))
            {
                return;
            }

            _pressed = e;
        }

        /// <summary>
        /// Dragging starts once the pointer has moved, not at the press: the window manager then takes the pointer, and a
        /// part that can be clicked would never see it released.
        /// </summary>
        private void OnSurfacePointerMoved(object? sender, PointerEventArgs e)
        {
            if (_pressed is { } press && Point.Distance(press.GetPosition(this), e.GetPosition(this)) > DragDistance)
            {
                _pressed = null;
                (_movedByHand, _putBackAt) = (true, null);
                BeginMoveDrag(press);
            }
        }

        private static bool AncestorsContainInteractive(Control control)
        {
            for (StyledElement? p = control.Parent; p is not null; p = p.Parent)
            {
                if (p is Button or Slider or TextBox or ComboBox or ScrollViewer)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public enum AlignPreset
    {
        Center,
        HorizontalCenter,
        VerticalCenter,
        TopLeft,
        TopCenter,

        /// <summary>Some way down from the top, where what grows downwards has room.</summary>
        UpperCenter,
        TopRight,
        BottomLeft,
        BottomCenter,
        BottomRight
    }
}
