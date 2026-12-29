using MosaicShell.Core.Modules.Canvas;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Runtime;

namespace MosaicShell.Core.Styles
{
    public sealed record StyleDescriptor(string StyleId, string DisplayName)
    {
        public override string ToString()
        {
            return DisplayName;
        }
    }

    /// <summary>Built-in JaxCore style/layout ids for native Avalonia recreations.</summary>
    public static class StyleCatalog
    {
        private static readonly Dictionary<string, string[]> Map = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Tessera"] =
            [
                "Fluent", "MaterialYou", "Gnome", "Meter", "CoreUI", "Radial", "PlainText"
            ],
            ["Chrono"] =
            [
                "Square", "Smart", "Light", "Text", "Measure", "Arc", "Graph"
            ],
            ["Phono"] =
            [
                StyleIds.Compact, StyleIds.Square
            ],
            ["Pulse"] =
            [
                "Regular", "Gradient", "Circ", "Smooth", "Screen", "Boxes"
            ],
            ["Mixdeck"] = [MixdeckLook.Faders, MixdeckLook.Lines, MixdeckLook.Fluent, MixdeckLook.FullScreen],
            ["Inlay"] = ["ClassicWavy", "Flat", "SideBar", "Windows11"],
            ["Chord"] = [ChordLook.Grid, ChordLook.Dock],
            ["Slate"] = [StyleIds.Base, "String", "CoreUI", "Picture"],
            ["Substrate"] = [StyleIds.Base],
            ["Canvas"] = [CanvasLook.Trend, CanvasLook.Text, CanvasLook.Plain],
        };

        public static IReadOnlyList<string> IdsFor(string moduleId)
        {
            if (Map.TryGetValue(moduleId, out string[]? ids))
            {
                return ids;
            }

            ModuleManifest? manifest = ModuleManifest.TryLoad(moduleId);
            return manifest?.Styles is { Count: > 0 } ? manifest.Styles : (IReadOnlyList<string>)[];
        }

        public static IReadOnlyList<StyleDescriptor> For(string moduleId)
        {
            return [.. IdsFor(moduleId).Select(id => new StyleDescriptor(id, StyleIds.DisplayName(id)))];
        }

        public static bool IsValid(string moduleId, string styleId)
        {
            return IdsFor(moduleId).Contains(StyleIds.Normalize(styleId), StringComparer.OrdinalIgnoreCase)
            || IdsFor(moduleId).Contains(styleId, StringComparer.OrdinalIgnoreCase);
        }

        public static string DefaultFor(string moduleId)
        {
            ModuleManifest? manifest = ModuleManifest.TryLoad(moduleId);
            return !string.IsNullOrWhiteSpace(manifest?.DefaultStyle)
                ? StyleIds.Normalize(manifest.DefaultStyle)
                : IdsFor(moduleId).FirstOrDefault() ?? "DEFAULT";
        }
    }
}
