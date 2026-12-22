namespace MosaicShell.Core.Services
{
    /// <summary>The app whose window should come to the front. Any part can be missing; the title picks between its windows.</summary>
    public sealed record AppWindowTarget(int? ProcessId, string? AppId, string? Title);

    /// <summary>Brings another app's window to the front.</summary>
    public interface IAppWindowActivator : IDisposable
    {
        /// <summary>Does nothing when no window matches; never throws.</summary>
        Task ActivateAsync(AppWindowTarget target);
    }
}
