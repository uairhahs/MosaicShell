using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>The button that sends a flyout or an overlay away, with the Esc key drawn on it where Esc does the same.</summary>
    internal sealed class DismissPill : PillButton
    {
        private readonly TextBlock _word = Write(TesseraFlyoutDismissSpec.Label);
        private readonly TextBlock _esc = Write("Esc");
        private readonly Border _key;

        public DismissPill() : base()
        {
            _key = new Border
            {
                Child = _esc,
                BorderBrush = new SolidColorBrush(Colors.White, 0.55),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Child = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false, Children = { _key, _word } };
            ShowEsc(false, false);
            ApplyScale(1);
        }

        /// <summary>
        /// Draws the Esc key on it where <paramref name="closes"/>, dimmed while the key goes to another window
        /// (<paramref name="works"/> false). It keeps its place then, so that nothing beside it moves.
        /// </summary>
        public void ShowEsc(bool closes, bool works)
        {
            _key.IsVisible = closes;
            _key.Opacity = works ? 1 : 0.35;
            Call(closes && works ? $"{_word.Text} (Esc)" : _word.Text);
        }

        protected override void Resize(double scale)
        {
            Padding = new Thickness(TesseraFlyoutDismissSpec.PaddingXDip * scale, 0);
            _word.FontSize = TesseraFlyoutDismissSpec.FontSizeDip * scale;
            _esc.FontSize = 10 * scale;
            _key.Height = 16 * scale;
            _key.Padding = new Thickness(4 * scale, 0);
            _key.CornerRadius = new CornerRadius(4 * scale);
            _key.Margin = new Thickness(-4 * scale, 0, 6 * scale, 0);
        }

        private static TextBlock Write(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI, Cantarell, Noto Sans, sans-serif"),
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }
    }
}
