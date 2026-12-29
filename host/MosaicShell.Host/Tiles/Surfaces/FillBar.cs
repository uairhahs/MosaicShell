using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A level as a card that fills up, with its name and figure on it. Drag anywhere on it.</summary>
    internal sealed class FillBar : Border
    {
        private const double Tall = 50;
        private const double Side = 14;
        private readonly LevelLine _line;
        private readonly MaterialIcon _icon;
        private readonly TextBlock _name;
        private readonly TextBlock _figure = CardInk.Write(14, Brushes.White, FontWeight.Medium);
        private readonly CardInk _ink;

        public FillBar(string name, double corner, IBrush card, CardInk ink, Action<double> moved)
        {
            _ink = ink;
            (Height, CornerRadius, ClipToBounds, Background) = (Tall, new CornerRadius(corner), true, card);
            _line = new LevelLine(Orientation.Horizontal, Tall, default) { IsSquare = true };
            _line.Moved += moved;
            AutomationProperties.SetName(_line, name);
            _icon = new MaterialIcon { Width = 20, Height = 20 };
            _name = CardInk.Write(14, ink.Text, FontWeight.Medium);
            Grid words = new()
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 10,
                Margin = new Thickness(Side, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Children = { _icon, _name, _figure },
            };
            Grid.SetColumn(_name, 1);
            Grid.SetColumn(_figure, 2);
            Child = new Panel { Children = { _line, words } };
        }

        public void Show(double level, string name, MaterialIconKind symbol, bool off)
        {
            _line.Show(level, off ? _ink.Rest : _ink.AccentWash, Brushes.Transparent);
            _name.Text = name;
            _figure.Text = $"{Math.Round(_line.Value * 100)}%";
            _icon.Kind = symbol;
            _icon.Foreground = _name.Foreground = _figure.Foreground = off ? _ink.Quiet : _ink.Text;
        }
    }
}
