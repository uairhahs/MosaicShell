namespace MosaicShell.Core.Styles
{
    public static class PhonoLayoutCoverage
    {
        private static readonly HashSet<string> Flagship = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Compact];
        private static readonly HashSet<string> Distinct =
        [
with(StringComparer.OrdinalIgnoreCase),             StyleIds.Square, StyleIds.Windows11, "Card", "BigCirc", "DoubleCirc", "Side"
        ];
        private static readonly HashSet<string> ChromeOnly =
        [
with(StringComparer.OrdinalIgnoreCase),             "16", "Blur", "Fortnite", "MIUI", StyleIds.ModernFlyouts, "Neumorphism"
        ];

        public static bool IsFlagship(string styleId)
        {
            return Flagship.Contains(StyleIds.Normalize(styleId));
        }

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Phono").All(id => Flagship.Contains(id) || Distinct.Contains(id) || ChromeOnly.Contains(id));
        }
    }

    public static class CanvasLayoutCoverage
    {
        private static readonly HashSet<string> Flagship = [with(StringComparer.OrdinalIgnoreCase), "DEFAULT"];
        private static readonly HashSet<string> Variant = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Compact];

        public static bool IsFlagship(string styleId)
        {
            return Flagship.Contains(styleId);
        }

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Canvas").All(id => Flagship.Contains(id) || Variant.Contains(id));
        }
    }

    public static class MixdeckLayoutCoverage
    {
        private static readonly HashSet<string> Flagship = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Fluent];
        private static readonly HashSet<string> Chrome =
        [
with(StringComparer.OrdinalIgnoreCase),             StyleIds.Square, "Fluent10", "Fluent11", "Rounded", "Solid"
        ];

        public static bool IsFlagship(string styleId)
        {
            return Flagship.Contains(StyleIds.Normalize(styleId));
        }

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Mixdeck").All(id => Flagship.Contains(id) || Chrome.Contains(id));
        }
    }

    public static class InlayLayoutCoverage
    {
        private static readonly HashSet<string> Flagship = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Windows11];
        private static readonly HashSet<string> Chrome =
        [
with(StringComparer.OrdinalIgnoreCase),             "ClassicWavy", "Flat", "SideBar"
        ];

        public static bool IsFlagship(string styleId)
        {
            return Flagship.Contains(StyleIds.Normalize(styleId));
        }

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Inlay").All(id => Flagship.Contains(id) || Chrome.Contains(id));
        }
    }

    public static class ChordLayoutCoverage
    {
        private static readonly HashSet<string> Distinct =
        [
with(StringComparer.OrdinalIgnoreCase),             StyleIds.Square, "Bottom", "Expand", "VectorSlide", "Spin"
        ];

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Chord").All(Distinct.Contains);
        }
    }
}
