namespace MosaicShell.Core.Modules
{
    public enum TileEdge
    {
        None,
        Left,
        Right,
        Top,
        Bottom,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    /// <summary>The strip along a borderless widget's edges that resizes it when dragged.</summary>
    public static class TileResizeEdges
    {
        /// <summary>Narrower than the padding around a widget's content, so it never covers a control.</summary>
        private const double Border = 8;

        /// <summary>How far along an edge its corner still counts, so a corner is easy to hit.</summary>
        private const double Corner = 20;

        public static TileEdge At(double x, double y, double width, double height, double rounding = 0)
        {
            if (x >= Border && x <= width - Border && y >= Border && y <= height - Border)
            {
                return TileEdge.None;
            }

            // A round corner cuts off the part that would be its own: count what is left of the curve, up to half a side.
            double corner = Math.Max(Corner, Math.Min(rounding, Math.Min(width, height) / 2));
            bool left = x < corner;
            bool right = !left && x > width - corner;
            bool top = y < corner;
            bool bottom = !top && y > height - corner;
            return (left, right, top, bottom) switch
            {
                (true, _, true, _) => TileEdge.TopLeft,
                (true, _, _, true) => TileEdge.BottomLeft,
                (_, true, true, _) => TileEdge.TopRight,
                (_, true, _, true) => TileEdge.BottomRight,
                (true, _, _, _) => TileEdge.Left,
                (_, true, _, _) => TileEdge.Right,
                (_, _, true, _) => TileEdge.Top,
                _ => TileEdge.Bottom,
            };
        }
    }
}
