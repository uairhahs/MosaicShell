using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Runtime;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A widget that draws itself: the window takes the size it asks for.</summary>
    public interface IFramelessTile
    {
        /// <summary>The size to draw at when there is room for it.</summary>
        Size FullSize { get; }

        /// <summary>The user resized the window and left this much room: ask for a size that fits it from now on.</summary>
        void FitTo(Size room);

        /// <summary>How visible the widget is, from 0 (nothing at all, its background included) to 1.</summary>
        double Presence { get; }

        event EventHandler? PresenceChanged;
    }

    /// <summary>A widget that fills its window to the edges and decides how round the window is.</summary>
    public interface ICardTile : IFramelessTile
    {
        /// <summary>In pixels, at the size on screen.</summary>
        double Corner { get; }

        event EventHandler? CornerChanged;
    }

    /// <summary>A tile that opens at a place of its own, and stays there as it grows, until the user moves it.</summary>
    public interface IPlacedTile
    {
        AlignPreset Place { get; }
    }

    /// <summary>
    /// A tile whose content grows and shrinks all the time. On X11 a new size can cross with the window manager's word on
    /// the last one, so only dragging its edge counts as the user's choice of a size.
    /// </summary>
    public interface IGrowingTile;

    /// <summary>A tile that opens on a screen of its choice, not always on the one in use.</summary>
    public interface IScreenChoice
    {
        bool OnMainScreen { get; }
    }

    /// <summary>A tile that reaches the rest of MosaicShell: its tiles, the Hub and its notices.</summary>
    public interface IBridgedTile
    {
        /// <summary>Called once, before the tile is shown.</summary>
        void Connect(IHostUiBridge hostUi);
    }

    /// <summary>A tile whose window can be made some time before it is shown.</summary>
    public interface IReadyTile
    {
        /// <summary>It is about to be shown after waiting: catch up with what changed.</summary>
        void CatchUp();
    }

    /// <summary>A tile that can send the user to its page in the Hub.</summary>
    public interface IConfigurableTile
    {
        event EventHandler? ConfigureRequested;
    }

    /// <summary>How a tile covers the screen.</summary>
    /// <param name="Place">In the middle, or at the top right.</param>
    /// <param name="Dim">How dark the desktop gets, from 0 to 1.</param>
    /// <param name="Blur">Whether the desktop is blurred too, where the system can.</param>
    public sealed record ScreenLook(AlignPreset Place, double Dim, bool Blur);

    /// <summary>A tile that can take a whole screen instead of a window of its own.</summary>
    public interface IScreenTile
    {
        /// <summary>Null while it is in a window of its own.</summary>
        ScreenLook? Look { get; }

        /// <summary>It started or stopped covering the screen.</summary>
        event EventHandler? LookChanged;
    }

    /// <summary>A tile with buttons for other modules.</summary>
    public interface IModuleLinks
    {
        /// <summary>Asks for a module by its id.</summary>
        event EventHandler<string>? ModuleRequested;
    }

    /// <summary>
    /// What the drawn widgets share: a drawing scaled to its window, settings that show as soon as they are saved, and a
    /// timer that runs only while the widget is on screen.
    /// </summary>
    public abstract class FramelessTileView<TSettings> : Control, IFramelessTile
        where TSettings : class, IScaledWidgetSettings, new()
    {
        private readonly string _moduleId;
        private readonly DispatcherTimer _timer = new();

        protected FramelessTileView(string moduleId)
        {
            _moduleId = moduleId;
            Settings = Load();
            _timer.Tick += (_, _) =>
            {
                Tick();
                _timer.Interval = NextTick();
            };
        }

        protected TSettings Settings { get; private set; }

        public double Presence { get; private set; } = 1;

        public event EventHandler? PresenceChanged;

        protected void SetPresence(double presence)
        {
            if (presence != Presence)
            {
                Presence = presence;
                PresenceChanged?.Invoke(this, EventArgs.Empty);
                InvalidateVisual();
            }
        }

        /// <summary>The drawing's size at a scale of 100%.</summary>
        protected abstract Size NaturalSize { get; }

        public Size FullSize => NaturalSize * (Settings.Scale / 100.0);

        protected abstract int ScaleToFit(Size room);

        protected abstract void Tick();

        protected abstract TimeSpan NextTick();

        /// <summary>Draws at <paramref name="scale"/> times <see cref="NaturalSize"/>, in the middle of the bounds.</summary>
        protected abstract void Draw(DrawingContext context, double scale);

        protected virtual void OnSettingsLoaded()
        {
        }

        public void FitTo(Size room)
        {
            Settings = Load();
            Settings.Scale = ScaleToFit(room);
            InvalidateMeasure();
            ModuleSettingsStore.Save(_moduleId, Settings);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            ModuleSettingsStore.Saved += OnSettingsSaved;
            Reload();
            _timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ModuleSettingsStore.Saved -= OnSettingsSaved;
            _timer.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        /// <summary>The size of the drawing at its scale, shrunk in proportion when there is less room.</summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            Size natural = NaturalSize;
            return natural * Math.Min(
                Settings.Scale / 100.0,
                Math.Min(availableSize.Width / natural.Width, availableSize.Height / natural.Height));
        }

        public sealed override void Render(DrawingContext context)
        {
            // Without a fill the empty space in the drawing would let clicks through to the desktop.
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            if (Presence <= 0)
            {
                return;
            }

            Size natural = NaturalSize;
            using (context.PushOpacity(Presence))
            {
                Draw(context, Math.Min(Bounds.Width / natural.Width, Bounds.Height / natural.Height));
            }
        }

        private TSettings Load()
        {
            return ModuleSettingsStore.Load(_moduleId, () => new TSettings());
        }

        private void OnSettingsSaved(string moduleId)
        {
            if (moduleId == _moduleId)
            {
                Dispatcher.UIThread.Post(Reload);
            }
        }

        private void Reload()
        {
            Settings = Load();
            OnSettingsLoaded();
            _timer.Interval = NextTick();
            InvalidateMeasure();
            InvalidateVisual();
        }
    }
}
