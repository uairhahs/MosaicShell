using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public sealed class SystemShortcutTests
    {
        private const int Space = 0x20;
        private readonly SystemShortcut _shortcut = new(ModifierKeys.Win, Space);

        [Fact]
        public void The_whole_press_is_taken_and_fires_once()
        {
            _ = Down(100).Should().Be(HookedPress.Fire);
            _ = Down(600).Should().Be(HookedPress.Swallow, "it repeats");
            _ = Down(630, ModifierKeys.None).Should().Be(HookedPress.Swallow, "Win went up first");
            _ = Up(700).Should().Be(HookedPress.Swallow);
            _ = Down(800).Should().Be(HookedPress.Fire);
        }

        [Theory]
        [InlineData(ModifierKeys.None)]
        [InlineData(ModifierKeys.Win | ModifierKeys.Alt)]
        [InlineData(ModifierKeys.Control)]
        public void Other_modifiers_are_left_alone(ModifierKeys held)
        {
            _ = Down(100, held).Should().Be(HookedPress.Pass);
            _ = Up(150).Should().Be(HookedPress.Pass);
            _ = _shortcut.OnKey(0x41, true, ModifierKeys.Win, 200).Should().Be(HookedPress.Pass);
        }

        [Theory]
        [InlineData(100u, 5000u)]
        [InlineData(uint.MaxValue - 10, 5000u)]
        public void A_release_that_was_missed_does_not_swallow_the_next_press(uint first, uint next)
        {
            _ = Down(first).Should().Be(HookedPress.Fire);

            _ = Down(next, ModifierKeys.None).Should().Be(HookedPress.Pass);
            _ = Up(next + 50).Should().Be(HookedPress.Pass);
        }

        private HookedPress Down(uint time, ModifierKeys held = ModifierKeys.Win)
        {
            return _shortcut.OnKey(Space, true, held, time);
        }

        private HookedPress Up(uint time)
        {
            return _shortcut.OnKey(Space, false, ModifierKeys.Win, time);
        }
    }
}
