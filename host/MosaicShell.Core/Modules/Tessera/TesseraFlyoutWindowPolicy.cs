namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// The flyout window itself: a Transparent HWND that the glass is painted on, and the size it must reach before it is
    /// placed.
    /// </summary>
    public static class TesseraFlyoutWindowPolicy
    {
        public static IReadOnlyList<string> ResolveTransparencyHints(TesseraFlyoutMaterial material)
        {
            return material.TransparencyHints;
        }

        /// <summary>Minimum client width before a single flyout may anchor (legacy chip gate).</summary>
        public const double RelayoutMinWidthDip = 40;

        /// <summary>Minimum client height before a flyout may anchor.</summary>
        public const double RelayoutMinHeightDip = 24;

        public static double ResolveRelayoutMinWidthDip(bool stackedClusterPanel)
        {
            return stackedClusterPanel
                ? TesseraNativeTranslucencyStackedPolicy.ClusterRelayoutMinWidthDip
                : RelayoutMinWidthDip;
        }

        public static bool MeetsRelayoutSizeGate(double widthDip, double heightDip, bool stackedClusterPanel)
        {
            return widthDip >= ResolveRelayoutMinWidthDip(stackedClusterPanel)
            && heightDip >= RelayoutMinHeightDip;
        }
    }
}
