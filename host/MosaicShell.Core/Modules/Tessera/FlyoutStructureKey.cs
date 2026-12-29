using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// What a built flyout was made from: the inputs that decide its layout, size and material. A request whose key
    /// equals the key the content was built with may be patched in place; any other must rebuild, because a patch
    /// would leave the window describing a structure its content does not have (ADR-0002).
    /// <para>
    /// Only structure is here. Values that change on every tick (volume, titles, lock state), motion (<c>Ani</c>),
    /// dismissal time and monitor are not: they are carried by the request and never require a rebuild.
    /// </para>
    /// </summary>
    public readonly record struct FlyoutStructureKey(
        string Kind,
        string Style,
        int ScalePercent,
        bool ShowMedia,
        TesseraFlyoutSessionMode Topology,
        bool Acrylic,
        bool BackdropBlur,
        string Accent,
        bool NativeTranslucency = false,
        string ArtworkPlace = TesseraArtworkPlaces.Left,
        bool ShowProgress = true)
    {
        /// <summary>The key of <paramref name="request"/> as it would be built on <paramref name="topology"/>.</summary>
        public static FlyoutStructureKey From(FlyoutRequest request, TesseraFlyoutSessionMode topology)
        {
            IReadOnlyDictionary<string, string>? payload = request.Payload;
            return new FlyoutStructureKey(
                Kind: (request.Kind ?? string.Empty).Trim().ToLowerInvariant(),
                Style: StyleIds.Normalize(request.StyleId).ToLowerInvariant(),
                ScalePercent: (int)Math.Round(TesseraFlyoutRequestBuilder.FlyoutScaleFromPayload(payload) * 100),
                ShowMedia: TesseraFlyoutRequestBuilder.ShowMediaStripFromPayload(payload),
                Topology: topology,
                Acrylic: TesseraFlyoutMaterialFactory.UseAcrylicFromPayload(payload),
                BackdropBlur: TesseraFlyoutRequestBuilder.BackdropBlurFromPayload(payload),
                Accent: TesseraFlyoutRequestBuilder.AccentFromPayload(payload) ?? string.Empty,
                NativeTranslucency: TesseraFlyoutMaterialFactory.FromPayload(payload, request.StyleId, request.Kind)
                    .UseNativeTranslucency,
                ArtworkPlace: payload?.GetValueOrDefault("artworkPlace") ?? TesseraArtworkPlaces.Left,
                ShowProgress: payload?.GetValueOrDefault("showProgress") is not "0");
        }

        /// <summary>True when a flyout built with <paramref name="builtFrom"/> can take this request as a patch.</summary>
        public bool CanPatch(FlyoutStructureKey builtFrom)
        {
            return this == builtFrom;
        }
    }
}
