using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    /// <summary>Every arrangement the Tessera settings can give, found by asking for each combination.</summary>
    internal static class TesseraLayoutIds
    {
        public static readonly IReadOnlyList<string> All =
        [
            .. from style in StyleCatalog.IdsFor("Tessera")
               from place in new[] { TesseraVolumePlaces.Beside, TesseraVolumePlaces.Above }
               from split in new[] { false, true }
               from progress in new[] { false, true }
               from shape in new[] { TesseraBarShapes.Pill, TesseraBarShapes.Wide, TesseraBarShapes.Square, TesseraBarShapes.Circle }
               group style by TesseraLook.LayoutFor(new TesseraSettings
               {
                   Style = style,
                   VolumePlace = place,
                   SplitPanels = split,
                   ShowProgress = progress,
                   BarShape = shape,
               }) into layouts
               select layouts.Key,
        ];
    }
}
