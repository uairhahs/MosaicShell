using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chrono;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// The clock. It is drawn many times a second only while a part of it moves, and otherwise when what it shows changes.
    /// </summary>
    public sealed class ChronoTileView(TimeProvider clock, Func<bool> reducedMotion, ISystemAccent systemAccent)
        : FramelessTileView<ChronoSettings>(ModuleIds.Chrono)
    {
        private DateTime _drawnAt;
        private Color _accent;

        /// <summary>The second colour: the desktop's accent, or the one chosen.</summary>
        private Color Accent => Settings.UseSystemAccent
            ? Color.FromRgb(systemAccent.Current.R, systemAccent.Current.G, systemAccent.Current.B)
            : Color.Parse(Settings.AccentColor);

        private DateTime Now => clock.GetLocalNow().DateTime;

        protected override Size NaturalSize
        {
            get
            {
                (double width, double height) = ChronoLayout.Size(Settings);
                return new Size(width, height);
            }
        }

        protected override int ScaleToFit(Size room)
        {
            return ChronoLayout.ScaleToFit(Settings, room.Width, room.Height);
        }

        protected override void OnSettingsLoaded()
        {
            Effect = Settings.Shadow
                ? new DropShadowEffect { OffsetX = 0, OffsetY = 2, BlurRadius = 8, Color = Colors.Black, Opacity = 0.45 }
                : null;
        }

        protected override TimeSpan NextTick()
        {
            return TimeSpan.FromMilliseconds(ChronoLayout.WaitMs(Settings, Now, reducedMotion()));
        }

        protected override void Tick()
        {
            if (!ChronoLayout.LooksTheSame(Settings, _drawnAt, Now) || Accent != _accent)
            {
                InvalidateVisual();
            }
        }

        protected override void Draw(DrawingContext context, double scale)
        {
            _drawnAt = Now;
            _accent = Accent;
            (double width, double height) = ChronoLayout.Units(Settings);
            double perUnit = scale * ChronoLayout.PixelsPerUnit;
            Matrix placed = Matrix.CreateTranslation(-width / 2, -height / 2)
                * Matrix.CreateScale(perUnit, perUnit)
                * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2);
            using (context.PushTransform(placed))
            {
                new ChronoDrawing(
                    context,
                    Settings,
                    _accent,
                    _drawnAt,
                    clock.LocalTimeZone,
                    ChronoLayout.IsSmooth(Settings, reducedMotion()),
                    TextElement.GetFontFamily(this)).Draw();
            }
        }
    }
}
