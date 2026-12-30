#if WINDOWS
using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public sealed class WindowsBrightnessChangeSourceTests
    {
        [Fact]
        public void It_watches_until_the_last_one_stops_it()
        {
            FakeBrightnessService screen = new() { Brightness = 0.5 };
            using WindowsBrightnessChangeSource watch = new(screen);
            using SemaphoreSlim told = new(0);
            watch.Changed += (_, _) => told.Release();

            // Tessera and Substrate, then Substrate closes.
            watch.Start();
            watch.Start();
            watch.Stop();
            screen.Brightness = 0.8;
            _ = told.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            watch.Stop();
            screen.Brightness = 0.2;
            _ = told.Wait(TimeSpan.FromMilliseconds(600)).Should().BeFalse();
        }
    }
}
#endif
