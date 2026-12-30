using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.VisualTree;
using MosaicShell.Core.HubShell;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.ViewModels;

namespace MosaicShell.Host.Views
{
    /// <summary>
    /// The tray icon's quick panel: each installed module, whose name opens its page, with a switch; then Open and Quit. Windows and Plasma close a
    /// native tray menu on every click, so turning several modules on or off meant reopening it each time; this panel
    /// stays open until a click elsewhere or Esc. It opens by the pointer (<see cref="TrayPanelPlacement"/>).
    /// </summary>
    public partial class TrayPanel : Window
    {
        public TrayPanel()
        {
            InitializeComponent();
            Deactivated += (_, _) => Hide();
            OpenButton.Content = TrayMenu.OpenLabel;
            QuitButton.Content = TrayMenu.QuitLabel;
        }

        public event EventHandler? OpenRequested;

        public event EventHandler? QuitRequested;

        /// <summary>A module's name was chosen: its id.</summary>
        public event Action<string>? ModuleRequested;

        /// <summary>Opens by the pointer that clicked the tray icon, or at the work area's bottom right without one.</summary>
        public void ShowByPointer()
        {
            PixelPoint? pointer = Win32WindowChrome.PointerPosition();
            Screen? screen = (pointer is { } at ? Screens.ScreenFromPoint(at) : null) ?? Screens.Primary;
            if (screen is not null)
            {
                double scale = screen.Scaling > 0.1 ? screen.Scaling : 1;
                Measure(new Size(Width, double.PositiveInfinity));
                int widthPx = (int)Math.Ceiling(Width * scale);
                int heightPx = (int)Math.Ceiling(DesiredSize.Height * scale);
                PixelRect work = screen.WorkingArea;
                (int left, int top) = TrayPanelPlacement.TopLeft(
                    pointer?.X,
                    pointer?.Y,
                    new PixelBox(work.X, work.Y, work.Right, work.Bottom),
                    widthPx,
                    heightPx);
                Position = new PixelPoint(left, top);
            }

            Show();
            Activate();
            _ = this.GetVisualDescendants().OfType<ToggleSwitch>().FirstOrDefault()?.Focus() ?? OpenButton.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        private void OnOpenClicked(object? sender, RoutedEventArgs e)
        {
            Hide();
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnModuleClicked(object? sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: LibraryItemViewModel module })
            {
                Hide();
                ModuleRequested?.Invoke(module.Id);
            }
        }

        private void OnQuitClicked(object? sender, RoutedEventArgs e)
        {
            Hide();
            QuitRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
