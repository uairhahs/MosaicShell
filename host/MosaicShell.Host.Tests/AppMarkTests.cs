using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles.Surfaces;
using SkiaSharp;

namespace MosaicShell.Host.Tests
{
    /// <summary>An app's icon in place of its letter.</summary>
    public sealed class AppMarkTests : HeadlessHostTest
    {
        private sealed class Icons(AppIconImage? icon) : IAppIcons
        {
            public List<string> Asked { get; } = [];

            public AppIconImage? Find(string source, int pixels)
            {
                lock (Asked)
                {
                    Asked.Add(source);
                }

                return icon;
            }
        }

        /// <summary>Two by one, red then clear.</summary>
        private static AppIconImage Red => new(AppIconFormat.Pixels, [0, 0, 255, 255, 0, 0, 0, 0], 2, 1);

        private static AppMark Mark(IAppIcons icons, bool colour = true)
        {
            return new AppMark("Browser", 40, colour, CardInk.For(new FakeSystemAccent(), light: false), icons, "browser.desktop");
        }

        [AvaloniaFact]
        public void The_letter_shows_until_the_icon_is_there_and_the_next_mark_has_it_at_once()
        {
            Icons icons = new(Red);
            AppMark first = Mark(icons);
            _ = first.Child.Should().BeOfType<TextBlock>();

            HeadlessPump.For(150);

            _ = first.Child.Should().BeOfType<Image>();
            _ = Mark(icons).Child.Should().BeOfType<Image>();
            _ = icons.Asked.Should().Equal("browser.desktop");
        }

        [Fact]
        public void The_icon_keeps_its_shape_and_can_be_grey()
        {
            using SKBitmap colour = AppIconLoader.Render(Red, colour: true)!;
            using SKBitmap grey = AppIconLoader.Render(Red, colour: false)!;

            _ = colour.GetPixel(20, 64).Should().Be(new SKColor(255, 0, 0));
            _ = colour.GetPixel(20, 5).Alpha.Should().Be(0, "a wide picture leaves room above it");
            SKColor shade = grey.GetPixel(20, 64);
            _ = (shade.Red == shade.Green && shade.Green == shade.Blue && shade.Alpha == 255).Should().BeTrue();
        }

        [AvaloniaFact]
        public void The_letter_stays_when_there_is_no_icon_or_it_cannot_be_read()
        {
            foreach (AppIconImage? icon in new[] { null, new AppIconImage(AppIconFormat.Picture, [1, 2, 3]), new AppIconImage(AppIconFormat.Svg, [1, 2, 3]) })
            {
                AppMark mark = Mark(new Icons(icon));
                HeadlessPump.For(150);
                _ = mark.Child.Should().BeOfType<TextBlock>();
            }
        }

        [Theory]
        [InlineData(AppIconFormat.Picture)]
        [InlineData(AppIconFormat.Svg)]
        public void A_damaged_icon_is_none(AppIconFormat format)
        {
            _ = AppIconLoader.Render(new AppIconImage(format, [1, 2, 3]), colour: true).Should().BeNull();
        }

        [Fact]
        public void A_drawing_is_read_on_Linux()
        {
            using SKBitmap? icon = AppIconLoader.Render(new AppIconImage(AppIconFormat.Svg, Encoding.UTF8.GetBytes(
                """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><rect width="10" height="10" fill="#00f"/></svg>""")), colour: true);

            if (OperatingSystem.IsWindows())
            {
                _ = icon.Should().BeNull("Windows hands out pixels");
                return;
            }

            _ = icon!.GetPixel(64, 64).Should().Be(new SKColor(0, 0, 255));
        }
    }
}
