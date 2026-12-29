using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MosaicShell.Core.Services;
using SkiaSharp;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>Turns the system's app icons into pictures to show, away from the UI thread, and keeps them.</summary>
    internal sealed class AppIconLoader
    {
        /// <summary>Enough for the largest mark on a dense screen; smaller ones are scaled down.</summary>
        private const int Side = 128;

        /// <summary>Shared by every tile, so one that is opened again shows its icons at once.</summary>
        private static readonly ConditionalWeakTable<IAppIcons, AppIconLoader> Loaders = [];

        private readonly IAppIcons _icons;
        private readonly ConcurrentDictionary<(string Source, bool Colour), Bitmap> _known = [];

        private AppIconLoader(IAppIcons icons)
        {
            _icons = icons;
        }

        public static AppIconLoader For(IAppIcons icons)
        {
            return Loaders.GetValue(icons, static i => new AppIconLoader(i));
        }

        /// <summary>The icon when it has been loaded before.</summary>
        public Bitmap? Known(string source, bool colour)
        {
            return _known.GetValueOrDefault((source, colour));
        }

        /// <summary>The icon, or null when the system has none that can be read.</summary>
        public Task<Bitmap?> LoadAsync(string source, bool colour)
        {
            return Task.Run(() =>
            {
                Bitmap? icon = Known(source, colour) ?? (_icons.Find(source, Side) is { } image ? Draw(image, colour) : null);
                return icon is null ? null : _known.GetOrAdd((source, colour), icon);
            });
        }

        private static WriteableBitmap? Draw(AppIconImage image, bool colour)
        {
            using SKBitmap? icon = Render(image, colour);
            if (icon is null)
            {
                return null;
            }

            WriteableBitmap result = new(new PixelSize(Side, Side), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using ILockedFramebuffer to = result.Lock();
            return icon.PeekPixels().ReadPixels(icon.Info, to.Address, to.RowBytes) ? result : null;
        }

        /// <summary>The icon as a square, or null when it cannot be read.</summary>
        internal static SKBitmap? Render(AppIconImage image, bool colour)
        {
            SKBitmap canvas = new(new SKImageInfo(Side, Side, SKColorType.Bgra8888, SKAlphaType.Premul));
            using SKCanvas on = new(canvas);
            on.Clear(SKColors.Transparent);
            using SKPaint paint = new();
            using SKColorFilter grey = SKColorFilter.CreateColorMatrix(
            [
                0.2126f, 0.7152f, 0.0722f, 0, 0,
                0.2126f, 0.7152f, 0.0722f, 0, 0,
                0.2126f, 0.7152f, 0.0722f, 0, 0,
                0, 0, 0, 1, 0,
            ]);
            paint.ColorFilter = colour ? null : grey;
            if (!DrawIcon(on, image, paint))
            {
                canvas.Dispose();
                return null;
            }

            on.Flush();
            return canvas;
        }

        private static bool DrawIcon(SKCanvas on, AppIconImage image, SKPaint paint)
        {
#if !WINDOWS
            // Windows hands out pixels only, so its build has no SVG reader.
            if (image.Format == AppIconFormat.Svg)
            {
                return DrawSvg(on, image, paint);
            }
#endif
            return DrawPicture(on, image, paint);
        }

        private static bool DrawPicture(SKCanvas on, AppIconImage image, SKPaint paint)
        {
            using SKBitmap? picture = image.Format == AppIconFormat.Pixels ? FromPixels(image) : FromFile(image);
            if (picture is null)
            {
                return false;
            }

            using SKImage source = SKImage.FromBitmap(picture);
            on.DrawImage(source, Fit(picture.Width, picture.Height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
            return true;
        }

        /// <summary>The picture, or null when the file is damaged; SKBitmap.Decode would throw.</summary>
        private static SKBitmap? FromFile(AppIconImage image)
        {
            using SKData data = SKData.CreateCopy(image.Data);
            using SKCodec? codec = SKCodec.Create(data);
            return codec is null ? null : SKBitmap.Decode(codec);
        }

        private static SKBitmap FromPixels(AppIconImage image)
        {
            SKBitmap picture = new(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
            System.Runtime.InteropServices.Marshal.Copy(image.Data, 0, picture.GetPixels(), Math.Min(image.Data.Length, picture.ByteCount));
            return picture;
        }

#if !WINDOWS
        private static bool DrawSvg(SKCanvas on, AppIconImage image, SKPaint paint)
        {
            using Svg.Skia.SKSvg svg = new();
            using MemoryStream data = new(image.Data);
            try
            {
                if (svg.Load(data) is not { CullRect: { Width: > 0, Height: > 0 } } picture)
                {
                    return false;
                }

                SKRect size = picture.CullRect;
                SKRect to = Fit(size.Width, size.Height);
                on.Translate(to.Left, to.Top);
                on.Scale(to.Width / size.Width);
                on.Translate(-size.Left, -size.Top);
                on.DrawPicture(picture, paint);
                return true;
            }
            catch (Exception ex) when (ex is System.Xml.XmlException or FormatException or ArgumentException or InvalidOperationException)
            {
                // Not a drawing after all.
                return false;
            }
        }
#endif

        /// <summary>The largest place of this shape in the middle of the icon.</summary>
        private static SKRect Fit(float width, float height)
        {
            float scale = Side / Math.Max(width, height);
            return SKRect.Create((Side - (width * scale)) / 2, (Side - (height * scale)) / 2, width * scale, height * scale);
        }
    }
}
