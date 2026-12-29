namespace MosaicShell.Core.Services
{
    /// <summary>How <see cref="AppIconImage.Data"/> is written.</summary>
    public enum AppIconFormat
    {
        /// <summary>A picture file, such as PNG.</summary>
        Picture,
        Svg,

        /// <summary>Rows of blue, green, red and alpha, top row first, with the colours already multiplied by alpha.</summary>
        Pixels,
    }

    /// <summary>An app's icon as the system hands it out.</summary>
    /// <param name="Format">How the data is written.</param>
    /// <param name="Data">The icon.</param>
    /// <param name="Width">In pixels; only given for <see cref="AppIconFormat.Pixels"/>.</param>
    /// <param name="Height">In pixels; only given for <see cref="AppIconFormat.Pixels"/>.</param>
    public sealed record AppIconImage(AppIconFormat Format, byte[] Data, int Width = 0, int Height = 0);

    /// <summary>The icons of the apps on this computer. It reads files, so it is not for the UI thread.</summary>
    public interface IAppIcons
    {
        /// <summary>The icon of an app, file or folder, or null when there is none to be found.</summary>
        /// <param name="source">What the launcher starts (<see cref="Modules.LaunchTarget"/>) or <see cref="AppAudioSession.IconSource"/>.</param>
        /// <param name="pixels">The size it is wanted for; the icon may be larger or smaller.</param>
        AppIconImage? Find(string source, int pixels);
    }

    public sealed class NoAppIcons : IAppIcons
    {
        public AppIconImage? Find(string source, int pixels)
        {
            return null;
        }
    }
}
