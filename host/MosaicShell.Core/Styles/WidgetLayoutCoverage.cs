namespace MosaicShell.Core.Styles
{
    public static class PhonoLayoutCoverage
    {
        private static readonly HashSet<string> Flagship = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Compact];
        private static readonly HashSet<string> Distinct = [with(StringComparer.OrdinalIgnoreCase), StyleIds.Square];

        public static bool IsFlagship(string styleId)
        {
            return Flagship.Contains(StyleIds.Normalize(styleId));
        }

        public static bool CoversCatalog()
        {
            return StyleCatalog.IdsFor("Phono").All(id => Flagship.Contains(id) || Distinct.Contains(id));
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
}
