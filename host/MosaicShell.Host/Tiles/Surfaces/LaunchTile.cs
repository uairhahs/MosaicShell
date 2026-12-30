using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>Something to open, as a tile: its mark over its name, and its shortcut.</summary>
    internal sealed class LaunchTile : QuietButton
    {
        private readonly Border _face;
        private readonly CardInk _ink;
        private readonly TextBlock _shortcut;

        /// <param name="name">What it is called.</param>
        /// <param name="target">What it opens, for its icon.</param>
        /// <param name="shortcut">Such as <c>Ctrl+Alt+B</c>; empty for none.</param>
        /// <param name="side">Its width, and its height without a shortcut.</param>
        /// <param name="extra">Room for a shortcut below the name; 0 where no tile beside it has one.</param>
        /// <param name="ink">The card's colours.</param>
        /// <param name="icons">The apps' icons.</param>
        /// <param name="open">Opens it.</param>
        public LaunchTile(string name, string target, string shortcut, double side, double extra, CardInk ink, IAppIcons icons, Action open)
            : base(new Border { Width = side, Height = side + extra, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2) }, open)
        {
            (_ink, _face) = (ink, (Border)Content!);
            (Width, Height, Padding, CornerRadius) = (side, side + extra, default, _face.CornerRadius);
            // The search box keeps the keyboard.
            Focusable = false;
            TextBlock label = CardInk.Write(12, ink.Text, text: name);
            label.TextAlignment = TextAlignment.Center;
            label.Margin = new Thickness(6, 0);
            _shortcut = CardInk.Write(11, ink.Quiet, text: shortcut.Replace('+', ' '));
            _shortcut.TextAlignment = TextAlignment.Center;
            // Kept empty beside tiles that have one, so that all the marks are on one line.
            _shortcut.IsVisible = extra > 0;
            StackPanel words = new() { Children = { label, _shortcut } };
            _face.Child = new StackPanel { Spacing = side > 80 ? 9 : 6, VerticalAlignment = VerticalAlignment.Center, Children = { new AppMark(name, 40, true, ink, icons, target), words } };
            ToolTip.SetTip(this, shortcut.Length > 0 ? $"{name} ({shortcut})" : name);
            // Below the tile, where it does not cover the name.
            ToolTip.SetPlacement(this, PlacementMode.Bottom);
            AutomationProperties.SetName(this, name);
            Light(false);
        }

        /// <summary>Lights up the one that Enter opens.</summary>
        public void Light(bool on)
        {
            _face.Background = on ? _ink.AccentWash : _ink.Fill;
            _face.BorderBrush = on ? _ink.Accent : Brushes.Transparent;
            _shortcut.Foreground = on ? _ink.Text : _ink.Quiet;
        }
    }
}
