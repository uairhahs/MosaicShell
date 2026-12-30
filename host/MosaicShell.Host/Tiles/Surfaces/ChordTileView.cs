using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// Chord's actions as tiles. Typing always goes to the search box: the arrow keys move the highlight, Enter opens what
    /// is highlighted or shows its open window, Ctrl+N always opens another one, and the window closes once something opens.
    /// </summary>
    public sealed class ChordTileView : CardTileView<ChordSettings>, IPlacedTile, IConfigurableTile
    {
        private const double Gap = 8;

        /// <summary>How many show before the rest scroll.</summary>
        private const int Rows = 4;
        private const int InOneRow = 10;

        private readonly ISystemAccent _accent;
        private readonly IAppIcons _icons;
        private readonly IRunningApps _running;
        private readonly Func<string, bool> _launch;

        // Made again by Draw.
        private readonly List<LaunchTile> _tiles = [];
        private CardSearch _searchField = new(CardInk.For(new DefaultSystemAccent(), light: false), "", "", "", 1);
        private TextBlock _status = new();
        private ChordFinder _found = new([], -1);
        private int _highlighted = -1;
        private Window? _window;

        public ChordTileView(ISystemAccent accent, IAppIcons icons, IRunningApps running) : this(accent, icons, running, AppLauncher.TryLaunch)
        {
        }

        internal ChordTileView(ISystemAccent accent, IAppIcons icons, IRunningApps running, Func<string, bool> launch) : base(ModuleIds.Chord)
        {
            (_accent, _icons, _running, _launch) = (accent, icons, running, launch);
            AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        }

        public AlignPreset Place => InRow ? AlignPreset.BottomCenter : AlignPreset.Center;

        public event EventHandler? ConfigureRequested;

        private TextBox Search => _searchField.Box;

        private bool InRow => Settings.Style == ChordLook.Dock;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _window = TopLevel.GetTopLevel(this) as Window;
            if (_window is not null)
            {
                _window.Activated += OnActivated;
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            if (_window is not null)
            {
                _window.Activated -= OnActivated;
                _window = null;
            }

            base.OnDetachedFromVisualTree(e);
        }

        private void OnActivated(object? sender, EventArgs e)
        {
            _ = Search.Focus();
        }

        protected override Control Draw()
        {
            CardInk ink = CardInk.For(_accent, light: false);
            _searchField = new CardSearch(ink, Search.Text ?? "", "Type to find", "Find an action", 15);
            _status = CardInk.Write(13, ink.Quiet);
            _status.HorizontalAlignment = HorizontalAlignment.Center;
            _status.Margin = new Thickness(0, Gap, 0, 0);
            _tiles.Clear();
            // All of them are as tall as the ones that show a shortcut.
            double extra = Settings.Actions.Any(a => a.Shortcut.Length > 0) ? 16 : 0;
            _tiles.AddRange(Settings.Actions.Select(action => new LaunchTile(action.Name, action.Target, action.Shortcut, InRow ? 80 : 92, extra, ink, _icons, () => Open(action.Target, action.Name))));

            StackPanel all = new()
            {
                Margin = new Thickness(InRow ? 10 : 12),
                Children = { _searchField, _tiles.Count == 0 ? Empty(ink) : InRow ? Row() : Grid(), _status },
            };
            Search.TextChanged += (_, _) => Find();
            Find();
            Dispatcher.UIThread.Post(() => Search.Focus(), DispatcherPriority.Loaded);
            // Without a fill, the gaps would let clicks through to the desktop.
            return new Border { Background = Brushes.Transparent, Child = all };
        }

        private Control Grid()
        {
            double step = _tiles[0].Width + Gap;
            WrapPanel grid = new() { Width = (ChordFinder.Columns * step) - Gap, ItemSpacing = Gap, LineSpacing = Gap };
            grid.Children.AddRange(_tiles);
            return _tiles.Count > Rows * ChordFinder.Columns ? CardScroll.Limit(grid, Orientation.Vertical, (Rows + 0.5) * (_tiles[0].Height + Gap), _tiles[0].Height + Gap) : grid;
        }

        private Control Row()
        {
            double step = _tiles[0].Width + Gap;
            StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = Gap };
            row.Children.AddRange(_tiles);
            return _tiles.Count > InOneRow ? CardScroll.Limit(row, Orientation.Horizontal, (InOneRow - 0.5) * step, step) : row;
        }

        private QuietButton Empty(CardInk ink)
        {
            Border plus = new()
            {
                Width = 56,
                Height = 56,
                CornerRadius = new CornerRadius(16),
                Background = ink.Fill,
                Child = new MaterialIcon { Kind = MaterialIconKind.Plus, Width = 28, Height = 28, Foreground = ink.Accent },
            };
            StackPanel words = new()
            {
                Width = 392,
                Margin = new Thickness(0, 18),
                Spacing = 12,
                Children = { plus, CardInk.Write(14, ink.Quiet, text: "Add your first app or folder in the Hub") },
            };
            words.Children[1].HorizontalAlignment = HorizontalAlignment.Center;
            QuietButton add = new(words, () => ConfigureRequested?.Invoke(this, EventArgs.Empty)) { CornerRadius = new CornerRadius(16), Padding = default };
            AutomationProperties.SetName(add, "Add your first app or folder in the Hub");
            return add;
        }

        private void Find()
        {
            string typed = (Search.Text ?? "").Trim();
            _found = ChordFinder.Find(Settings.Actions, typed);
            foreach ((LaunchTile tile, bool fits) in _tiles.Zip(_found.Fits))
            {
                tile.Opacity = fits ? 1 : 0.32;
            }

            // One row has no search field until something is typed; the box still takes the first letter.
            bool hidden = InRow && typed.Length == 0;
            _searchField.Height = hidden ? 0 : 44;
            _searchField.Margin = new Thickness(0, 0, 0, hidden ? 0 : Gap);
            Highlight(_found.Best);
            Say(typed.Length > 0 && _found.Best < 0 ? "Press Enter to open it as typed" : null);
        }

        private void Highlight(int index)
        {
            _highlighted = index;
            for (int i = 0; i < _tiles.Count; i++)
            {
                _tiles[i].Light(i == index);
            }

            if (index >= 0)
            {
                _tiles[index].BringIntoView();
            }
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            int line = InRow ? 1 : ChordFinder.Columns;
            int? step = e.Key switch
            {
                Key.Right => 1,
                Key.Left => -1,
                Key.Tab => e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1,
                Key.Down => line,
                Key.Up => -line,
                _ => null,
            };
            if (step is { } places)
            {
                Highlight(_found.Next(_highlighted, places));
            }
            else if (e.Key == Key.Enter)
            {
                OpenHighlighted();
            }
            else if (e.Key == Key.N && e.KeyModifiers == KeyModifiers.Control && _running.CanShow && _highlighted >= 0)
            {
                Open(Settings.Actions[_highlighted].Target, Settings.Actions[_highlighted].Name, another: true);
            }
            else
            {
                return;
            }

            e.Handled = true;
        }

        private void OpenHighlighted()
        {
            string typed = (Search.Text ?? "").Trim();
            if (_highlighted >= 0)
            {
                Open(Settings.Actions[_highlighted].Target, Settings.Actions[_highlighted].Name);
            }
            else if (typed.Length > 0)
            {
                Open(typed, typed);
            }
            else
            {
                ConfigureRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Open(string target, string name, bool another = false)
        {
            if (another ? _launch(target) : _running.ShowOrLaunch(target, _launch))
            {
                _window?.Close();
            }
            else
            {
                Say($"{name} could not be opened");
            }
        }

        private void Say(string? text)
        {
            _status.Text = text;
            _status.IsVisible = text is not null;
        }
    }
}
