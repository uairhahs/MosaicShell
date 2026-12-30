using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>Scrolling for a list on a card that has grown too long.</summary>
    internal static class CardScroll
    {
        /// <summary>What the scroll bar beside an upright list takes from the width of its rows.</summary>
        public const double BarRoom = 16;

        /// <param name="content">What scrolls.</param>
        /// <param name="direction">The way the list runs.</param>
        /// <param name="room">How much of its length shows.</param>
        /// <param name="step">How far a turn of the wheel moves a sideways list.</param>
        public static ScrollViewer Limit(Layoutable content, Orientation direction, double room, double step)
        {
            bool sideways = direction == Orientation.Horizontal;
            // Room for the scroll bar, which lies over the content.
            content.Margin = sideways ? new Thickness(0, 0, 0, 14) : new Thickness(0, 0, BarRoom, 0);
            ScrollViewer view = new()
            {
                MaxWidth = sideways ? room : double.PositiveInfinity,
                MaxHeight = sideways ? double.PositiveInfinity : room,
                HorizontalScrollBarVisibility = sideways ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = sideways ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
                Content = content,
            };
            if (sideways)
            {
                view.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
                {
                    view.Offset -= new Vector((e.Delta.X + e.Delta.Y) * step, 0);
                    e.Handled = true;
                });
            }

            return view;
        }
    }
}
