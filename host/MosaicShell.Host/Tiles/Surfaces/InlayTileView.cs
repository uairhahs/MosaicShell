using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;
using MosaicShell.Host.Theming;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// Inlay's launcher. Typing always goes to the search box: the arrow keys move the highlight, Enter starts what is
    /// highlighted, and the window closes once something starts.
    /// </summary>
    public sealed class InlayTileView : UserControl
    {
        private const int PageRows = 8;

        private readonly InlaySettings _settings;
        private readonly Func<string, bool> _launch;
        private readonly TextBox _search = new() { PlaceholderText = "Search apps…" };
        private readonly TextBlock _status = Caption("");
        private readonly ListBox _apps;
        private readonly ListBox _pins;
        private readonly Grid _lists;
        private readonly bool _twoColumns;
        private Window? _window;

        public InlayTileView() : this(AppLauncher.TryLaunch)
        {
        }

        internal InlayTileView(Func<string, bool> launch)
        {
            _launch = launch;
            _settings = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings());
            _twoColumns = StyleIds.Normalize(_settings.Style).Equals(StyleIds.Windows11, StringComparison.OrdinalIgnoreCase);
            _apps = AppList();
            _pins = AppList();
            LaunchTargetCatalog.Refresh();

            _lists = new Grid
            {
                ColumnDefinitions = [with("*,8,*")],
                RowDefinitions = [with("Auto,*")],
                Children = { Caption("Pinned"), At(Caption("All apps"), 0, 2), At(_pins, 1, 0), At(_apps, 1, 2) },
            };
            Grid content = new()
            {
                RowDefinitions = [with("Auto,*,Auto")],
                RowSpacing = 10,
                Children = { _search, At(_lists, 1, 0), At(_status, 2, 0) },
            };
            int radius = _twoColumns ? 12 : _settings.Style.Equals("Flat", StringComparison.OrdinalIgnoreCase) ? 4 : 8;
            Content = new Border
            {
                Background = WidgetChrome.Brush("#E6181825"),
                BorderBrush = ThemeTokens.Brush(ThemeTokens.ControlStroke),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = new Thickness(12),
                Child = content,
            };

            _search.TextChanged += (_, _) => ShowApps();
            AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
            ShowApps();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _window = TopLevel.GetTopLevel(this) as Window;
            if (_window is not null)
            {
                _window.Activated += OnActivated;
                _window.Deactivated += OnDeactivated;
            }

            Dispatcher.UIThread.Post(() => _search.Focus(), DispatcherPriority.Loaded);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            if (_window is not null)
            {
                _window.Activated -= OnActivated;
                _window.Deactivated -= OnDeactivated;
                _window = null;
            }

            base.OnDetachedFromVisualTree(e);
        }

        private void OnActivated(object? sender, EventArgs e)
        {
            _ = _search.Focus();
        }

        internal void OnDeactivated(object? sender, EventArgs e)
        {
            if (_settings.CloseOnClickAway)
            {
                // Later, so the window is not closed in the middle of its own focus change.
                Dispatcher.UIThread.Post(() => _window?.Close());
            }
        }

        private void ShowApps()
        {
            string typed = _search.Text?.Trim() ?? "";
            IReadOnlyList<LaunchTarget> found = InlayLaunchLogic.BuildTargets(typed, _settings.Pins);
            // What is typed is looked for everywhere, so the answer is one list.
            bool split = _twoColumns && typed.Length == 0 && found.Any(InlayLaunchLogic.IsPinned);
            foreach (Control part in _lists.Children)
            {
                part.IsVisible = split || part == _apps;
            }

            Grid.SetColumn(_apps, split ? 2 : 0);
            Grid.SetColumnSpan(_apps, split ? 1 : 3);
            _pins.ItemsSource = split ? [.. found.Where(InlayLaunchLogic.IsPinned)] : Array.Empty<LaunchTarget>();
            _apps.ItemsSource = split ? [.. found.Where(t => !InlayLaunchLogic.IsPinned(t))] : found;
            Highlight(split ? _pins : _apps, 0);
            Say(found.Count > 0 ? null
                : typed.Length == 0 ? "No apps found"
                : InlayLaunchLogic.CanOpenAsTyped(typed) ? "Press Enter to open it"
                : $"No match for \"{typed}\"");
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            ListBox list = _pins.SelectedItem is null ? _apps : _pins;
            ListBox other = list == _pins ? _apps : _pins;
            switch (e.Key)
            {
                case Key.Down:
                    Highlight(list, list.SelectedIndex + 1);
                    break;
                case Key.Up:
                    Highlight(list, list.SelectedIndex - 1);
                    break;
                case Key.PageDown:
                    Highlight(list, list.SelectedIndex + PageRows);
                    break;
                case Key.PageUp:
                    Highlight(list, list.SelectedIndex - PageRows);
                    break;
                case Key.Left or Key.Right or Key.Tab when other.ItemCount > 0:
                    Highlight(other, list.SelectedIndex);
                    break;
                case Key.Tab:
                    break;
                case Key.Enter:
                    Start(list.SelectedItem as LaunchTarget);
                    break;
                default:
                    return;
            }

            e.Handled = true;
        }

        /// <summary>One app is highlighted at a time, in one list or the other.</summary>
        private void Highlight(ListBox list, int index)
        {
            (list == _pins ? _apps : _pins).SelectedIndex = -1;
            list.SelectedIndex = Math.Clamp(index, -1 + Math.Min(1, list.ItemCount), Math.Max(list.ItemCount - 1, 0));
            if (list.SelectedIndex >= 0)
            {
                list.ScrollIntoView(list.SelectedIndex);
            }
        }

        private void Start(LaunchTarget? app)
        {
            string typed = _search.Text?.Trim() ?? "";
            string? target = app?.Target ?? (InlayLaunchLogic.CanOpenAsTyped(typed) ? typed : null);
            if (target is null)
            {
                return;
            }

            if (_launch(target))
            {
                _window?.Close();
            }
            else
            {
                Say($"{app?.DisplayName ?? typed} could not be started");
            }
        }

        private void Say(string? text)
        {
            _status.Text = text;
            _status.IsVisible = text is not null;
        }

        private ListBox AppList()
        {
            ListBox list = new()
            {
                Background = Brushes.Transparent,
                Padding = default,
                Focusable = false,
                ItemTemplate = new FuncDataTemplate<LaunchTarget>((app, _) => new TextBlock
                {
                    Text = app?.DisplayName,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    [ToolTip.TipProperty] = app?.DisplayName,
                }),
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
            list.Tapped += (_, e) =>
            {
                if (e.Source is StyledElement { DataContext: LaunchTarget app })
                {
                    Start(app);
                }
            };
            return list;
        }

        private static TextBlock Caption(string text)
        {
            return new TextBlock { Text = text, FontSize = 12, Foreground = ThemeTokens.Brush(ThemeTokens.TextSecondary) };
        }

        private static Control At(Control control, int row, int column)
        {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, column);
            return control;
        }
    }
}
