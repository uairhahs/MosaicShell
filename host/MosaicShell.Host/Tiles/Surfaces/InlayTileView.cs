using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Modules.Inlay;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The last search, for whoever opens the palette again soon.</summary>
    public sealed class InlayMemory
    {
        public string Typed { get; set; } = "";

        public DateTimeOffset ClosedAt { get; set; }
    }

    /// <summary>
    /// Inlay's command palette. Typing always goes to the search field: the arrow keys choose, Enter does the first thing
    /// there is to do with the choice, and Ctrl+K lists the rest.
    /// </summary>
    public sealed class InlayTileView : CardTileView<InlaySettings>, IPlacedTile, IGrowingTile, IScreenChoice, IBridgedTile, IConfigurableTile, IReadyTile, IPaletteHost
    {
        private const double Wide = 692;
        private const double Side = 14;
        private const double Gap = 8;
        private const int InOneRow = 7;

        /// <summary>How many results show before the rest scroll.</summary>
        private const int Rows = 8;
        private const int Recents = 5;
        private const double LevelStep = 0.02;

        private static readonly Lazy<Bitmap> Logo = new(() => new Bitmap(AssetLoader.Open(new Uri("avares://MosaicShell.Host/Assets/logo-256.png"))));

        private readonly HostServices _services;
        private readonly InlayMemory _memory;
        private readonly Func<string, bool> _launch;
        private readonly EventHandler _onLevel;
        private IReadOnlyList<LaunchTarget> _catalog;
        private Palette? _palette;
        private IHostUiBridge _hostUi = NullHostUiBridge.Instance;
        private Window? _window;
        private bool _wasShown;

        // Made again by Draw.
        private CardInk _ink;
        private CardSearch _field;
        private Border _body = new();
        private TextBlock _said = new();
        private StackPanel _hints = new();
        private Control _foot = new Panel();
        private Panel _over = new();

        // Made again by Update.
        private readonly List<Choice> _choices = [];
        private int _tiles;
        private int _chosen = -1;

        /// <summary>The other actions of the chosen result, while they are listed.</summary>
        private List<InlayMenuRow>? _menu;
        private int _menuAt;

        /// <summary>The action that waits for a yes.</summary>
        private (PaletteItem Item, PaletteAction Action)? _asked;
        private string? _message;

        public InlayTileView(HostServices services, InlayMemory memory)
            : this(services, memory, LaunchTargetCatalog.All(), AppLauncher.TryLaunch)
        {
            _ = RenewAsync();
        }

        internal InlayTileView(HostServices services, InlayMemory memory, IReadOnlyList<LaunchTarget> catalog, Func<string, bool> launch)
            : base(ModuleIds.Inlay)
        {
            (_services, _memory, _catalog, _launch) = (services, memory, catalog, launch);
            _ink = CardInk.For(services.Accent, Settings.Light);
            _field = Field(Remembered());
            _onLevel = (_, _) => Dispatcher.UIThread.Post(ShowLevels);
            AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        }

        public event EventHandler? ConfigureRequested;

        public AlignPreset Place => AlignPreset.UpperCenter;

        public bool OnMainScreen => Settings.OnMainScreen;

        private string Typed => (_field.Box.Text ?? "").Trim();

        private PaletteItem? Current => _chosen >= 0 && _chosen < _choices.Count ? _choices[_chosen].Item : null;

        public void CatchUp()
        {
            _field.Box.Text = Remembered();
            Redraw();
            _ = RenewAsync();
        }

        /// <summary>The last search, for as long as it is kept.</summary>
        private string Remembered()
        {
            bool kept = Settings.KeepSearchSeconds > 0 && _services.Clock.GetUtcNow() - _memory.ClosedAt < TimeSpan.FromSeconds(Settings.KeepSearchSeconds);
            return kept ? _memory.Typed : "";
        }

        public void Connect(IHostUiBridge hostUi)
        {
            _hostUi = hostUi;
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _window = TopLevel.GetTopLevel(this) as Window;
            if (_window is not null)
            {
                _window.Opened += OnOpened;
                _window.Activated += OnActivated;
            }

            _services.Audio.Changed += _onLevel;
            _services.Audio.Adjusted += _onLevel;
            _services.BrightnessChanges.Changed += _onLevel;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _services.Audio.Changed -= _onLevel;
            _services.Audio.Adjusted -= _onLevel;
            _services.BrightnessChanges.Changed -= _onLevel;
            if (_wasShown)
            {
                _services.BrightnessChanges.Stop();
            }

            if (_window is not null)
            {
                _window.Opened -= OnOpened;
                _window.Activated -= OnActivated;
                _window = null;
            }

            if (_wasShown)
            {
                (_memory.Typed, _memory.ClosedAt) = (_field.Box.Text ?? "", _services.Clock.GetUtcNow());
            }

            base.OnDetachedFromVisualTree(e);
        }

        private async Task RenewAsync()
        {
            Renew(await Task.Run(LaunchTargetCatalog.Renew));
        }

        /// <summary>Lists what was installed or removed since the palette was last open.</summary>
        internal void Renew(IReadOnlyList<LaunchTarget> catalog)
        {
            if (!_catalog.SequenceEqual(catalog))
            {
                (_catalog, _palette) = (catalog, null);
                Update(Current?.Key);
            }
        }

        private void OnOpened(object? sender, EventArgs e)
        {
            _wasShown = true;
            // Not while it waits hidden: watching asks the screen for its brightness over and over.
            _services.BrightnessChanges.Start();
        }

        private void OnActivated(object? sender, EventArgs e)
        {
            _ = _field.Box.Focus();
        }

        protected override Control Draw()
        {
            _ink = CardInk.For(_services.Accent, Settings.Light);
            // The settings may have changed what is found.
            _palette = null;
            string? chosen = Current?.Key;
            _field = Field(_field.Box.Text ?? "");
            _field.Box.TextChanged += (_, _) =>
            {
                (_asked, _message) = (null, null);
                Update();
            };
            _body = new Border { Width = Wide };
            _foot = Foot();
            _over = new Panel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 44) };
            StackPanel all = new() { Margin = new Thickness(Side, 12, Side, 0), Children = { _field, _body, _foot } };
            Update(chosen);
            Dispatcher.UIThread.Post(() => _field.Box.Focus(), DispatcherPriority.Loaded);
            return new Border
            {
                // Without a fill, the gaps would let clicks through to the desktop.
                Background = Settings.Light ? CardInk.LightCard : Brushes.Transparent,
                CornerRadius = new CornerRadius(Settings.Corner),
                Child = new Border
                {
                    Background = Settings.AccentTint > 0 ? _ink.Tint(Settings.AccentTint) : null,
                    CornerRadius = new CornerRadius(Settings.Corner),
                    Child = new Panel { Children = { all, _over } },
                },
            };
        }

        private CardSearch Field(string typed)
        {
            Image logo = new() { Source = Logo.Value, Width = 24, Height = 24 };
            RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
            return new CardSearch(_ink, typed, "Type to find or run anything", "Find or run anything", 17, logo) { Height = 52, Width = Wide };
        }

        private Grid Foot()
        {
            _said = CardInk.Write(12, _ink.Quiet);
            _said.VerticalAlignment = VerticalAlignment.Center;
            _hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            MaterialIcon cog = new() { Kind = MaterialIconKind.CogOutline, Width = 18, Height = 18, Foreground = _ink.Quiet };
            QuietButton settings = new(cog, Configure) { Focusable = false, Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(settings, "Inlay settings");
            ToolTip.SetTip(settings, "Inlay settings (Ctrl+,)");
            Grid.SetColumn(_said, 1);
            Grid.SetColumn(_hints, 2);
            return new Grid { Height = 40, Margin = new Thickness(4, 0, 6, 0), ColumnSpacing = 8, ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Children = { settings, _said, _hints } };
        }

        private void Configure()
        {
            ConfigureRequested?.Invoke(this, EventArgs.Empty);
        }

        private Palette Found()
        {
            PaletteUsage usage = new(_services.Clock, Settings.LearnsUse);
            return _palette ??= new Palette(
                [
                    new SumSource(this, CultureInfo.CurrentCulture),
                    new CommandSource(this),
                    new ControlSource(_services),
                    new AppSource(_catalog, this, settingsPages: false),
                    new TileSource(this, ModuleCatalog.IsInstalled),
                    new AppSource(_catalog, this, settingsPages: true),
                    new SystemSource(_services.SystemCommands),
                    new TypedSource(this, Settings.SearchEngine),
                ],
                usage);
        }

        /// <summary>Lists what fits what is typed, and chooses <paramref name="keep"/> if it is still there, else the best.</summary>
        private void Update(string? keep = null)
        {
            CloseMenu();
            _choices.Clear();
            _tiles = 0;
            StackPanel rows = new() { Width = Wide };
            string? title = null;
            if (_asked is { } asked)
            {
                title = asked.Action.Question;
                Add(rows, new PaletteItem("no", "Cancel", "", [new("Cancel", () => PaletteResult.Stays)]) { Symbol = PaletteSymbols.Back, IsCounted = false });
                Add(rows, asked.Item with { Title = asked.Action.Name, Kind = "", Detail = "", Actions = [asked.Action with { Question = null }] });
            }
            else if (Typed.Length == 0)
            {
                title = Settings.StartSmall ? null : Start(rows);
            }
            else
            {
                IReadOnlyList<PaletteItem> found = Found().Find(Typed);
                rows.Width = found.Count > Rows ? Wide - CardScroll.BarRoom : Wide;
                foreach (PaletteItem item in found)
                {
                    Add(rows, item);
                }
            }

            StackPanel body = new() { Margin = new Thickness(0, 10, 0, 0) };
            if (_tiles > 0)
            {
                WrapPanel tiles = new() { Width = Wide, ItemSpacing = Gap, LineSpacing = Gap };
                tiles.Children.AddRange(_choices.Take(_tiles).Select(c => c.Control));
                body.Children.Add(tiles);
            }

            if (title is not null)
            {
                TextBlock head = CardInk.Write(_asked is null ? 12 : 15, _asked is null ? _ink.Quiet : _ink.Text, text: title);
                head.Margin = new Thickness(12, _tiles > 0 ? 12 : 4, 12, 6);
                body.Children.Add(head);
            }

            body.Children.Add(rows.Children.Count > Rows ? CardScroll.Limit(rows, Orientation.Vertical, (Rows + 0.5) * InlayRow.Tall, InlayRow.Tall) : rows);
            _body.Child = body;
            _body.IsVisible = _choices.Count > 0;
            _foot.IsVisible = _choices.Count > 0;
            _field.Margin = new Thickness(0, 0, 0, _choices.Count > 0 ? 0 : 12);
            int kept = keep is null ? -1 : _choices.FindIndex(c => c.Item.Key == keep);
            Choose(kept >= 0 ? kept : 0);
            ShowLevels();
        }

        /// <summary>Before anything is typed: the pinned apps as tiles, then what was used last.</summary>
        private string? Start(StackPanel rows)
        {
            IReadOnlyList<PaletteItem> pins = AppSource.Pinned(Settings.Pins, _catalog, this);
            foreach (PaletteItem pin in pins)
            {
                LaunchTile tile = new(pin.Title, pin.Target ?? "", "", (Wide - ((InOneRow - 1) * Gap)) / InOneRow, 0, _ink, _services.AppIcons, () => Run(pin, pin.Actions[0]));
                _choices.Add(new Choice(pin, tile, tile.Light));
            }

            _tiles = pins.Count;
            HashSet<string> pinned = [.. pins.Select(p => p.Key)];
            IReadOnlyList<PaletteItem> recent = Found().Recent(Recents, pinned);
            string title = "Used lately";
            if (recent.Count == 0)
            {
                title = "To start with";
                recent = [.. new TileSource(this, ModuleCatalog.IsInstalled).Items("", alone: false).Take(Recents)];
            }

            foreach (PaletteItem item in recent)
            {
                Add(rows, item);
            }

            return recent.Count > 0 ? title : null;
        }

        private void Add(StackPanel rows, PaletteItem item)
        {
            void Press()
            {
                Run(item, item.Actions[0]);
            }

            Choice choice;
            if (item.Level != PaletteLevel.None)
            {
                FillBar bar = new(item.Title, 14, _ink.Fill, _ink, level => SetLevel(item.Level, level));
                Border frame = new() { Width = rows.Width, Padding = new Thickness(2), Margin = new Thickness(0, 0, 0, 4), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), Child = bar };
                choice = new Choice(item, frame, on => frame.BorderBrush = on ? _ink.Accent : Brushes.Transparent) { Bar = bar };
            }
            else if (item.Answer is not null)
            {
                InlayAnswer answer = new(item, rows.Width, _ink, Press) { Margin = new Thickness(0, 0, 0, 4) };
                choice = new Choice(item, answer, answer.Light);
            }
            else
            {
                InlayRow row = new(item, _asked is null ? Typed : "", rows.Width, _ink, _services.AppIcons, Press);
                choice = new Choice(item, row, row.Light);
            }

            _choices.Add(choice);
            rows.Children.Add(choice.Control);
        }

        private void Choose(int index)
        {
            _chosen = _choices.Count == 0 ? -1 : Math.Clamp(index, 0, _choices.Count - 1);
            foreach ((int i, Choice choice) in _choices.Index())
            {
                choice.Light(i == _chosen);
            }

            if (_chosen >= 0)
            {
                _choices[_chosen].Control.BringIntoView();
            }

            Hint();
        }

        private void Hint()
        {
            PaletteItem? item = Current;
            _said.Text = _message
                ?? (item is null ? "" : item.Level != PaletteLevel.None ? "Left and right change it by 2%"
                : _choices.All(c => c.Item.Key == "web") ? "Nothing here has that name" : "");
            _said.Foreground = _message is null ? _ink.Quiet : _ink.Text;
            _hints.Children.Clear();
            if (item is null)
            {
                return;
            }

            _hints.Children.AddRange([Word(item.Actions[0].Name), new KeyCaps("Enter", _ink)]);
            if (item.Actions.Count > 1)
            {
                TextBlock more = Word("More");
                more.Margin = new Thickness(8, 0, 0, 0);
                QuietButton open = new(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { more, new KeyCaps("Ctrl+K", _ink) } }, ToggleMenu) { Focusable = false };
                AutomationProperties.SetName(open, "More actions");
                _hints.Children.Add(open);
            }
        }

        private TextBlock Word(string text)
        {
            TextBlock word = CardInk.Write(12, _ink.Quiet, text: text);
            word.VerticalAlignment = VerticalAlignment.Center;
            return word;
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            e.Handled = _menu is not null && !control ? OnMenuKey(e.Key) : control ? OnShortcut(e.Key) : OnListKey(e);
        }

        private bool OnListKey(KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Down:
                    Choose(Below());
                    return true;
                case Key.Up:
                    Choose(Above());
                    return true;
                case Key.Tab:
                    int step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
                    Choose(_choices.Count == 0 ? -1 : (_chosen + step + _choices.Count) % _choices.Count);
                    return true;
                case Key.PageDown:
                    Choose(_chosen + Rows);
                    return true;
                case Key.PageUp:
                    Choose(_chosen - Rows);
                    return true;
                case Key.Left or Key.Right:
                    return OnSideways(e.Key == Key.Right ? 1 : -1);
                case Key.Enter:
                    if (Current is { } item)
                    {
                        Run(item, item.Actions[0]);
                    }

                    return true;
                case Key.Escape when _asked is not null:
                    _asked = null;
                    Update();
                    return true;
                case Key.Escape when Settings.EscClearsFirst && Typed.Length > 0:
                    _field.Box.Text = "";
                    return true;
                default:
                    return false;
            }
        }

        private int Below()
        {
            return _chosen >= _tiles ? _chosen + 1 : _chosen + InOneRow < _tiles ? _chosen + InOneRow : _tiles < _choices.Count ? _tiles : _chosen;
        }

        private int Above()
        {
            return _chosen > _tiles || _tiles == 0 ? _chosen - 1
                : _chosen == _tiles ? (_tiles - 1) / InOneRow * InOneRow
                : _chosen >= InOneRow ? _chosen - InOneRow : _chosen;
        }

        /// <summary>Along the pinned tiles, or a level up and down. Inside the text the keys move the cursor.</summary>
        private bool OnSideways(int way)
        {
            if (_chosen < _tiles)
            {
                Choose(Math.Min(_chosen + way, _tiles - 1));
                return true;
            }

            if (Current is not { Level: not PaletteLevel.None } item || _field.Box.CaretIndex < (_field.Box.Text ?? "").Length)
            {
                return false;
            }

            SetLevel(item.Level, Math.Clamp(Level(item.Level) + (way * LevelStep), 0, 1));
            return true;
        }

        private bool OnShortcut(Key key)
        {
            if (key == Key.K)
            {
                ToggleMenu();
                return true;
            }

            if (key == Key.OemComma)
            {
                Configure();
                return true;
            }

            if (_asked is null && Current is { } item && item.Actions.FirstOrDefault(a => a.Shortcut == "Ctrl+" + key) is { } action)
            {
                Run(item, action);
                return true;
            }

            return false;
        }

        private bool OnMenuKey(Key key)
        {
            switch (key)
            {
                case Key.Down or Key.Tab:
                    LightMenu((_menuAt + 1) % _menu!.Count);
                    return true;
                case Key.Up:
                    LightMenu((_menuAt + _menu!.Count - 1) % _menu.Count);
                    return true;
                case Key.Enter:
                    if (Current is { } item)
                    {
                        Run(item, item.Actions[_menuAt]);
                    }

                    return true;
                case Key.Escape:
                    CloseMenu();
                    return true;
                default:
                    CloseMenu();
                    return false;
            }
        }

        private void ToggleMenu()
        {
            if (_menu is not null || Current is not { Actions.Count: > 1 } item)
            {
                CloseMenu();
                return;
            }

            _menu = [.. item.Actions.Select(a => new InlayMenuRow(a.Name, a == item.Actions[0] ? "Enter" : a.Shortcut, _ink, () => Run(item, a)))];
            StackPanel list = new() { Children = { CardInk.Write(12, _ink.Quiet, text: item.Title) } };
            list.Children[0].Margin = new Thickness(10, 4, 10, 8);
            list.Children.AddRange(_menu);
            Border card = new()
            {
                Padding = new Thickness(8),
                Margin = new Thickness(0, 12, Side, 0),
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                BorderBrush = _ink.Hair,
                // Over other text, so nothing may show through.
                Background = new SolidColorBrush(Settings.Light ? Color.FromRgb(0xFB, 0xFC, 0xFE) : Color.FromRgb(0x24, 0x24, 0x34)),
                Child = list,
            };
            _over.Children.Add(card);
            LightMenu(0);
        }

        private void LightMenu(int index)
        {
            _menuAt = index;
            foreach ((int i, InlayMenuRow row) in _menu!.Index())
            {
                row.Light(i == index);
            }
        }

        private void CloseMenu()
        {
            _menu = null;
            _over.Children.Clear();
        }

        private void Run(PaletteItem item, PaletteAction action)
        {
            CloseMenu();
            if (action.Question is not null)
            {
                (_asked, _message) = ((item, action), null);
                Update();
                return;
            }

            bool wasAsked = _asked is not null;
            _asked = null;
            PaletteResult result = action.Run();
            if (!result.Failed)
            {
                Found().Used(item);
            }

            if (result.Closes)
            {
                _window?.Close();
                if (result.Say is not null)
                {
                    _hostUi.ShowLaunchNotice(new LaunchNotice(result.Say, "", ChordNotices.Bottom, true));
                }

                return;
            }

            _message = result.Say;
            Update(wasAsked ? null : item.Key);
        }

        private double Level(PaletteLevel level)
        {
            return level == PaletteLevel.Volume ? _services.Audio.MasterVolume : _services.Brightness.Brightness;
        }

        private void SetLevel(PaletteLevel level, double value)
        {
            if (level == PaletteLevel.Volume)
            {
                _services.Audio.MasterVolume = value;
            }
            else
            {
                _services.Brightness.Brightness = value;
            }

            ShowLevels();
        }

        private void ShowLevels()
        {
            foreach (Choice choice in _choices)
            {
                bool muted = choice.Item.Level == PaletteLevel.Volume && _services.Audio.IsMuted;
                choice.Bar?.Show(Level(choice.Item.Level), muted ? "Muted" : choice.Item.Title, InlaySymbols.Kind(muted ? PaletteSymbols.Muted : choice.Item.Symbol), muted);
            }
        }

        bool IPaletteHost.ShowsWindows => _services.RunningApps.CanShow;

        bool IPaletteHost.Launch(string target, bool orShow)
        {
            return orShow ? _services.RunningApps.ShowOrLaunch(target, _launch) : _launch(target);
        }

        bool IPaletteHost.RunInTerminal(string line)
        {
            return AppLauncher.TryRunInTerminal(line);
        }

        void IPaletteHost.Copy(string text)
        {
            _ = _window?.Clipboard?.SetTextAsync(text);
        }

        void IPaletteHost.ToggleTile(string moduleId)
        {
            _ = _hostUi.ToggleOverlayAsync(moduleId);
        }

        void IPaletteHost.OpenPage(string moduleId)
        {
            _hostUi.OpenModuleConfig(moduleId);
        }

        /// <summary>One result on screen.</summary>
        private sealed record Choice(PaletteItem Item, Control Control, Action<bool> Light)
        {
            /// <summary>The bar of a level.</summary>
            public FillBar? Bar { get; init; }
        }
    }
}
