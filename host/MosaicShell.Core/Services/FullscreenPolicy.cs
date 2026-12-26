namespace MosaicShell.Core.Services
{
    /// <summary>Which window that fills a monitor counts as a full-screen app.</summary>
    public static class FullscreenPolicy
    {
        /// <summary>The Windows desktop fills its monitor and is in front after a click on the wallpaper.</summary>
        public static bool IsDesktop(string windowClass)
        {
            return windowClass is "Progman" or "WorkerW";
        }
    }
}
