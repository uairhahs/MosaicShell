using Avalonia.Media;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>What a widget's window has behind it follows the choice on its page while it is open.</summary>
    public sealed class WidgetBackdropTests : HeadlessHostTest
    {
        private static void Choose(string moduleId, string background)
        {
            _ = ModuleSettingsSchemas.TryGet(moduleId, out ModuleSettingsSchema? schema);
            schema!.Open().Set("Background", background);
        }

        [AvaloniaTheory]
        [InlineData(ModuleIds.Chrono)]
        [InlineData(ModuleIds.Canvas)]
        [InlineData(ModuleIds.Phono)]
        [InlineData(ModuleIds.Pulse)]
        public void An_open_widget_changes_its_background(string moduleId)
        {
            TileOverlayWindow window = WidgetWindows.Open(moduleId);

            Choose(moduleId, WidgetBackgrounds.Solid);
            _ = HeadlessPump.Until(() => window.Backdrop == WidgetBackdrop.Solid).Should().BeTrue();
            Choose(moduleId, WidgetBackgrounds.None);
            _ = HeadlessPump.Until(() => window.Backdrop == WidgetBackdrop.None).Should().BeTrue();

            window.Close();
        }

        [AvaloniaFact]
        public void A_narrow_widget_is_not_cut_off_on_the_left()
        {
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Canvas);

            window.Width = 220;

            _ = HeadlessPump.Until(() => window.Bounds.Width == 220).Should().BeTrue();
            window.UpdateLayout();
            _ = window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
                .Select(text => text.TranslatePoint(default, window)!.Value.X)
                .Should().NotBeEmpty().And.OnlyContain(left => left >= 12);
            window.Close();
        }

        [AvaloniaFact]
        public void Glass_is_solid_where_the_desktop_turns_transparency_off()
        {
            using HostServices services = HostServicesFakes.Create(transparencyEffects: false);
            Choose(ModuleIds.Canvas, WidgetBackgrounds.Frosted);

            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Canvas, services: services);

            _ = window.Backdrop.Should().Be(WidgetBackdrop.Solid);
            window.Close();
        }

        [AvaloniaFact]
        public void A_widget_opened_before_the_systems_blur_is_found_gets_it()
        {
            NativeTranslucencyBackend before = NativeTranslucencyPlatform.Backend;
            try
            {
                NativeTranslucencyPlatform.Set(NativeTranslucencyBackend.None);
                TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Canvas);
                _ = window.Backdrop.Should().Be(WidgetBackdrop.Frost);

                NativeTranslucencyPlatform.Set(NativeTranslucencyBackend.KWinBlur);

                _ = HeadlessPump.Until(() => window.Backdrop == WidgetBackdrop.PlainOverBlur).Should().BeTrue();
                window.Close();
            }
            finally
            {
                NativeTranslucencyPlatform.Set(before);
            }
        }

        [AvaloniaTheory]
        [InlineData(false)]
        [InlineData(true)]
        public void Glass_has_the_same_layers_on_Windows_as_on_Plasma(bool frosted)
        {
            string[] On(NativeTranslucencyBackend backend)
            {
                return [.. GlassFinish.Layers(new CornerRadius(8), frosted, backend).OfType<Border>()
                    .Select(b => $"{(b.Background as ISolidColorBrush)?.Color} {b.Background is LinearGradientBrush} {(b.BorderBrush as ISolidColorBrush)?.Color}")];
            }

            string[] plasma = On(NativeTranslucencyBackend.KWinBlur);

            // Frosted's crisp edge is the one difference: Windows cuts the window with a hard edge of its own.
            _ = On(NativeTranslucencyBackend.WindowsAcrylic).Should().Equal(frosted ? plasma[..^1] : plasma);
            _ = plasma.Should().NotBeEmpty();
        }
    }
}
