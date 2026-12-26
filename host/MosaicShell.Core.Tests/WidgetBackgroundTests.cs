using FluentAssertions;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Modules.Widgets;

namespace MosaicShell.Core.Tests
{
    /// <summary>What a widget has behind it: the same materials as Tessera's flyouts, or nothing.</summary>
    public sealed class WidgetBackgroundTests : IDisposable
    {
        private const NativeTranslucencyBackend NoBlur = NativeTranslucencyBackend.None;
        private const NativeTranslucencyBackend KWin = NativeTranslucencyBackend.KWinBlur;
        private const NativeTranslucencyBackend Windows = NativeTranslucencyBackend.WindowsAcrylic;

        private readonly string _root = Path.Combine(Path.GetTempPath(), "WidgetBackground_" + Guid.NewGuid().ToString("N"));

        public WidgetBackgroundTests()
        {
            AppPaths.SetRootOverride(_root);
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        [Theory]
        [InlineData(WidgetBackgrounds.None, KWin, WidgetBackdrop.None)]
        [InlineData(WidgetBackgrounds.Solid, KWin, WidgetBackdrop.Solid)]
        [InlineData(WidgetBackgrounds.Frosted, KWin, WidgetBackdrop.FrostOverBlur)]
        [InlineData(WidgetBackgrounds.Frosted, Windows, WidgetBackdrop.FrostOverBlur)]
        [InlineData(WidgetBackgrounds.Frosted, NoBlur, WidgetBackdrop.Frost)]
        [InlineData(WidgetBackgrounds.Native, KWin, WidgetBackdrop.PlainOverBlur)]
        [InlineData(WidgetBackgrounds.Native, NoBlur, WidgetBackdrop.Frost)]
        [InlineData("something else", KWin, WidgetBackdrop.Solid)]
        public void Each_choice_is_drawn_with_what_the_system_can_do(
            string choice, NativeTranslucencyBackend backend, WidgetBackdrop expected)
        {
            _ = WidgetBackgroundPolicy.Resolve(choice, backend, transparencyAllowed: true).Should().Be(expected);
        }

        [Theory]
        [InlineData(WidgetBackgrounds.Frosted, WidgetBackdrop.Solid)]
        [InlineData(WidgetBackgrounds.Native, WidgetBackdrop.Solid)]
        [InlineData(WidgetBackgrounds.None, WidgetBackdrop.None)]
        public void With_the_desktops_transparency_off_glass_is_solid(string choice, WidgetBackdrop expected)
        {
            _ = WidgetBackgroundPolicy.Resolve(choice, KWin, transparencyAllowed: false).Should().Be(expected);
        }

        [Theory]
        [InlineData(ModuleIds.Chrono, WidgetBackgrounds.None)]
        [InlineData(ModuleIds.Pulse, WidgetBackgrounds.None)]
        [InlineData(ModuleIds.Canvas, WidgetBackgrounds.Native)]
        [InlineData(ModuleIds.Phono, WidgetBackgrounds.Native)]
        [InlineData("SomeoneElsesWidget", WidgetBackgrounds.Solid)]
        public void A_widget_starts_with_the_background_that_suits_it(string moduleId, string expected)
        {
            _ = WidgetBackgroundPolicy.ChoiceFor(moduleId).Should().Be(expected);
        }

        [Fact]
        public void Every_widget_offers_all_four_and_the_choice_is_read_back()
        {
            foreach (string id in ModuleCatalog.All.Where(m => m.Kind == ModuleKind.Widget).Select(m => m.Id))
            {
                _ = ModuleSettingsSchemas.TryGet(id, out ModuleSettingsSchema? schema).Should().BeTrue();
                SettingRow row = schema!.Row("Background");
                _ = row.Options.Select(o => o.Value).Should().Equal(
                    WidgetBackgrounds.None, WidgetBackgrounds.Solid, WidgetBackgrounds.Frosted, WidgetBackgrounds.Native);
                _ = row.Apply.Should().Be(SettingApplyEffect.Live);

                schema.Open().Set("Background", WidgetBackgrounds.Frosted);

                _ = WidgetBackgroundPolicy.ChoiceFor(id).Should().Be(WidgetBackgrounds.Frosted, id);
            }
        }

        [Fact]
        public void Native_translucency_says_why_it_cannot_be_chosen()
        {
            _ = WidgetBackgroundPolicy.WhyNot(WidgetBackgrounds.Native, nativeOffered: false).Should().NotBeNull();
            _ = WidgetBackgroundPolicy.WhyNot(WidgetBackgrounds.Native, nativeOffered: true).Should().BeNull();
            _ = WidgetBackgroundPolicy.WhyNot(WidgetBackgrounds.Frosted, nativeOffered: false).Should().BeNull();
        }
    }
}
