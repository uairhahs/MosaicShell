namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// One auto-dismiss clock per Tessera session. Stacked slots suppress per-window
    /// timers; IPC consumers read echoed session snapshots, not optimistic Show flags.
    /// </summary>
    public static class TesseraFlyoutDismissCoordinator
    {
        public static bool ShouldArmSessionAutoDismiss(int autoDismissMs, bool sessionOpen)
        {
            return sessionOpen && autoDismissMs > 0;
        }
    }
}
