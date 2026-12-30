using FluentAssertions;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    [Collection("AppPathsIsolation")]
    public sealed class ChordTests : IDisposable
    {
        private static readonly ChordAction[] Actions =
        [
            new() { Name = "Browser", Target = "/apps/firefox" }, new() { Name = "Files", Target = "/apps/files" },
            new() { Name = "Terminal", Target = "/apps/term" }, new() { Name = "Calculator", Target = "/apps/calc" },
            new() { Name = "My camera", Target = "/apps/cam" }, new() { Name = "Notes", Target = "/apps/notes" },
        ];

        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicChord_" + Guid.NewGuid().ToString("N"));

        public ChordTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Theory]
        [InlineData("", 0, 6)]
        [InlineData("ca", 3, 2)]
        [InlineData(" CAM ", 4, 1)]
        [InlineData("firefox", 0, 1)]
        [InlineData("apps", -1, 0)]
        public void What_is_typed_lights_up_the_best_match(string typed, int best, int fitting)
        {
            ChordFinder found = ChordFinder.Find(Actions, typed);

            _ = found.Best.Should().Be(best);
            _ = found.Fits.Count(f => f).Should().Be(fitting);
        }

        [Fact]
        public void The_arrow_keys_step_over_what_does_not_fit_and_stop_at_the_ends()
        {
            ChordFinder found = ChordFinder.Find(Actions, "ca");

            _ = found.Next(3, 1).Should().Be(4);
            _ = found.Next(4, 1).Should().Be(4);
            _ = found.Next(4, -1).Should().Be(3);
            _ = found.Next(3, ChordFinder.Columns).Should().Be(3);
            _ = ChordFinder.Find(Actions, "").Next(1, ChordFinder.Columns).Should().Be(5);
            _ = ChordFinder.Find([], "").Next(-1, 1).Should().Be(-1);
        }

        [Theory]
        [InlineData("Bottom", ChordLook.Dock)]
        [InlineData("Square", ChordLook.Grid)]
        [InlineData("VectorSlide", ChordLook.Grid)]
        public void An_older_style_becomes_the_closest_one_once(string saved, string style)
        {
            string path = ModuleSettingsStore.PathFor("Chord");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $$"""{"Style":"{{saved}}","HotkeyGesture":"Ctrl+Alt+L","Actions":[{"Name":"Mail","Target":"mail"}]}""");

            ChordSettings now = ModuleSettingsStore.Load("Chord", () => new ChordSettings());
            _ = (now.Style, now.HotkeyGesture, now.Actions.Single().Name).Should().Be((style, "Ctrl+Alt+L", "Mail"));
            _ = File.ReadAllText(path).Should().Contain($"\"Style\": \"{style}\"");

            int saves = 0;
            void Count(string id)
            {
                saves++;
            }

            ModuleSettingsStore.Saved += Count;
            _ = ModuleSettingsStore.Load("Chord", () => new ChordSettings()).Style.Should().Be(style);
            ModuleSettingsStore.Saved -= Count;
            _ = saves.Should().Be(0, "reading must not write, or an open Chord would load for ever");
        }
    }
}
