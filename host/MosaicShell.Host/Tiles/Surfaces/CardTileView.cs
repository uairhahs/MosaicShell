using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Runtime;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// What the tiles made of controls on a card share: a drawing at its own size, scaled to the window, and settings that
    /// show as soon as they are saved.
    /// </summary>
    public abstract class CardTileView<TSettings> : Decorator, ICardTile
        where TSettings : class, ICardSettings, new()
    {
        private readonly string _moduleId;
        private Size _natural;

        protected CardTileView(string moduleId)
        {
            _moduleId = moduleId;
            Settings = Load();
            // On glass, text smoothed for one background colour gets coloured edges.
            RenderOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        }

        protected TSettings Settings { get; private set; }

        public double Corner => Settings.Corner * Scale;

        public event EventHandler? CornerChanged;

        public Size FullSize => _natural * (Settings.Scale / 100.0);

        /// <summary>A card never fades.</summary>
        public double Presence => 1;

        public event EventHandler? PresenceChanged
        {
            add { }
            remove { }
        }

        /// <summary>The scale on screen, which is less than the chosen one where there is no room for it.</summary>
        private double Scale => _natural.Width > 0 ? DesiredSize.Width / _natural.Width : Settings.Scale / 100.0;

        /// <summary>Makes the drawing for <see cref="Settings"/>, at a scale of 100%.</summary>
        protected abstract Control Draw();

        public void FitTo(Size room)
        {
            Settings = Load();
            Settings.Scale = WidgetScale.ToFit(
                (_natural.Width, _natural.Height), (room.Width, room.Height), WidgetScale.CardMin, WidgetScale.CardMax);
            InvalidateMeasure();
            ModuleSettingsStore.Save(_moduleId, Settings);
        }

        /// <summary>The settings changed, and are drawn.</summary>
        protected virtual void OnReloaded()
        {
        }

        /// <summary>Draws again, for something other than a changed value.</summary>
        protected void Redraw()
        {
            Child = new Viewbox { Stretch = Stretch.Uniform, Child = Draw() };
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            ModuleSettingsStore.Saved += OnSettingsSaved;
            Reload();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ModuleSettingsStore.Saved -= OnSettingsSaved;
            base.OnDetachedFromVisualTree(e);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Child is null)
            {
                return default;
            }

            Child.Measure(Size.Infinity);
            _natural = Child.DesiredSize;
            if (_natural.Width <= 0 || _natural.Height <= 0)
            {
                return default;
            }

            Size size = _natural * Math.Min(
                Settings.Scale / 100.0,
                Math.Min(availableSize.Width / _natural.Width, availableSize.Height / _natural.Height));
            Child.Measure(size);
            return size;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == BoundsProperty)
            {
                CornerChanged?.Invoke(this, EventArgs.Empty);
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
            Redraw();
            CornerChanged?.Invoke(this, EventArgs.Empty);
            OnReloaded();
        }
    }
}
