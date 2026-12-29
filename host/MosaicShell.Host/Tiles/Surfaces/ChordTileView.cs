using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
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
    /// is highlighted, and the window closes once something opens.
    /// </summary>
    public sealed class ChordTileView : CardTileView<ChordSettings>, IPlacedTile, IConfigurableTile
    {
        private const double Gap = 8;

        /// <summary>How many show before the rest scroll.</summary>
        private const int Rows = 4;
        private const int InOneRow = 10;

        private static readonly IBrush TileFill = new SolidColorBrush(Colors.White, 0.07);

        private readonly ISystemAccent _accent;
        private readonly IAppIcons _icons;
        private readonly Func<string, bool> _launch;

        // Made again by Draw.
        private readonly List<Tile> _tiles = [];
        private TextBox _search = new();
        private Border _searchField = new();
        private TextBlock _status = new();
        private ChordFinder _found = new([], -1);
        private int _highlighted = -1;
        private Window? _window;

        public ChordTileView(ISystemAccent accent, IAppIcons icons) : this(accent, icons, AppLauncher.TryLaunch)
        {
        }

        internal ChordTileView(ISystemAccent accent, IAppIcons icons, Func<string, bool> launch) : base(ModuleIds.Chord)
        {
            (_accent, _icons, _launch) = (accent, icons, launch);
            AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        }

        public AlignPreset Place => InRow ? AlignPreset.BottomCenter : AlignPreset.Center;

        public event EventHandler? ConfigureRequested;

        private bool InRow => Settings.Place == ChordPlaces.Bottom;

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
            _ = _search.Focus();
        }

        protected override Control Draw()
        {
            CardInk ink = CardInk.For(_accent, light: false);
            string typed = _search.Text ?? "";
            _search = SearchBox(ink, typed);
            _searchField = SearchField(ink);
            _status = CardInk.Write(13, ink.Quiet);
            _status.HorizontalAlignment = HorizontalAlignment.Center;
            _status.Margin = new Thickness(0, Gap, 0, 0);
            _tiles.Clear();
            // All of them are as tall as the ones that show a shortcut.
            double extra = Settings.Actions.Any(a => a.Shortcut.Length > 0) ? 16 : 0;
            _tiles.AddRange(Settings.Actions.Select(action => new Tile(action, InRow ? 80 : 92, extra, ink, _icons, () => Open(action.Target, action.Name))));

            StackPanel all = new()
            {
                Margin = new Thickness(InRow ? 10 : 12),
                Children = { _searchField, _tiles.Count == 0 ? Empty(ink) : InRow ? Row() : Grid(), _status },
            };
            _search.TextChanged += (_, _) => Find();
            Find();
            Dispatcher.UIThread.Post(() => _search.Focus(), DispatcherPriority.Loaded);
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
                Background = TileFill,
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

        private static TextBox SearchBox(CardInk ink, string typed)
        {
            return new TextBox
            {
                Text = typed,
                CaretIndex = typed.Length,
                FontSize = 15,
                Foreground = ink.Text,
                VerticalAlignment = VerticalAlignment.Center,
                [AutomationProperties.NameProperty] = "Find an action",
                // The theme's box brings a fill, an outline and an underline of its own.
                Template = new FuncControlTemplate<TextBox>((box, names) => new Panel
                {
                    Background = Brushes.Transparent,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Type to find",
                            Foreground = ink.Quiet,
                            VerticalAlignment = VerticalAlignment.Center,
                            [!IsVisibleProperty] = box.GetObservable(TextBox.TextProperty, text => string.IsNullOrEmpty(text)).ToBinding(),
                        },
                        new TextPresenter
                        {
                            Name = "PART_TextPresenter",
                            CaretBrush = ink.Accent,
                            VerticalAlignment = VerticalAlignment.Center,
                            SelectionBrush = ink.Rest,
                            [!!TextPresenter.TextProperty] = box[!!TextBox.TextProperty],
                            [!!TextPresenter.CaretIndexProperty] = box[!!TextBox.CaretIndexProperty],
                            [!TextPresenter.SelectionStartProperty] = box[!TextBox.SelectionStartProperty],
                            [!TextPresenter.SelectionEndProperty] = box[!TextBox.SelectionEndProperty],
                        }.RegisterInNameScope(names),
                    },
                }),
            };
        }

        private Border SearchField(CardInk ink)
        {
            MaterialIcon glass = new() { Kind = MaterialIconKind.Magnify, Width = 20, Height = 20, Foreground = ink.Quiet };
            Avalonia.Controls.Grid.SetColumn(_search, 1);
            return new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = TileFill,
                ClipToBounds = true,
                Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, Margin = new Thickness(14, 0), Children = { glass, _search } },
            };
        }

        private void Find()
        {
            string typed = (_search.Text ?? "").Trim();
            _found = ChordFinder.Find(Settings.Actions, typed);
            foreach ((Tile tile, bool fits) in _tiles.Zip(_found.Fits))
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
            else
            {
                return;
            }

            e.Handled = true;
        }

        private void OpenHighlighted()
        {
            string typed = (_search.Text ?? "").Trim();
            if (_highlighted >= 0)
            {
                Open(_tiles[_highlighted].Action.Target, _tiles[_highlighted].Action.Name);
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

        private void Open(string target, string name)
        {
            if (_launch(target))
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

        /// <summary>One action: its mark over its name, and its shortcut.</summary>
        private sealed class Tile : QuietButton
        {
            private readonly Border _face;
            private readonly CardInk _ink;
            private readonly TextBlock _shortcut;

            public Tile(ChordAction action, double side, double extra, CardInk ink, IAppIcons icons, Action open)
                : base(new Border { Width = side, Height = side + extra, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2) }, open)
            {
                (Action, _ink, _face) = (action, ink, (Border)Content!);
                (Width, Height, Padding, CornerRadius) = (side, side + extra, default, _face.CornerRadius);
                // The search box keeps the keyboard.
                Focusable = false;
                TextBlock name = CardInk.Write(12, ink.Text, text: action.Name);
                name.TextAlignment = TextAlignment.Center;
                name.Margin = new Thickness(6, 0);
                _shortcut = CardInk.Write(11, ink.Quiet, text: action.Shortcut.Replace('+', ' '));
                _shortcut.TextAlignment = TextAlignment.Center;
                // Kept empty beside tiles that have one, so that all the marks are on one line.
                _shortcut.IsVisible = extra > 0;
                StackPanel words = new() { Children = { name, _shortcut } };
                _face.Child = new StackPanel { Spacing = side > 80 ? 9 : 6, VerticalAlignment = VerticalAlignment.Center, Children = { new AppMark(action.Name, 40, true, ink, icons, action.Target), words } };
                ToolTip.SetTip(this, action.Shortcut.Length > 0 ? $"{action.Name} ({action.Shortcut})" : action.Name);
                // Below the tile, where it does not cover the name.
                ToolTip.SetPlacement(this, PlacementMode.Bottom);
                AutomationProperties.SetName(this, action.Name);
                Light(false);
            }

            public ChordAction Action { get; }

            /// <summary>Lights up the one that Enter opens.</summary>
            public void Light(bool on)
            {
                _face.Background = on ? _ink.AccentWash : TileFill;
                _face.BorderBrush = on ? _ink.Accent : Brushes.Transparent;
                _shortcut.Foreground = on ? _ink.Text : _ink.Quiet;
            }
        }
    }
}
