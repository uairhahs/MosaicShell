namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// CapsLock ↔ volume/media Present handoffs. Pending Update/Patch queues and a live
    /// layer state from the prior session must not outlive a kind or stack-mode change.
    /// </summary>
    public static class TesseraFlyoutPresentHandoffPolicy
    {
        public static bool ShouldPostHideToUiThread(bool alreadyOnUiThread)
        {
            return !alreadyOnUiThread;
        }

        /// <summary>
        /// True when Host must <c>CancelDeferredPatch</c> before applying
        /// <paramref name="nextKind"/> / stack mode.
        /// </summary>
        public static bool MustInvalidatePendingWork(
            bool hasOpenSession,
            bool openStacked,
            bool nextStacked,
            string? openKind,
            string? nextKind,
            string? openStyle,
            string? nextStyle)
        {
            // Kind, style, or single↔stacked mode change must cancel coalesced Update / deferred Patch so a late
            // flush cannot replace the new session.
            return hasOpenSession
                && (openStacked != nextStacked
                    || !string.Equals(openKind ?? "", nextKind ?? "", StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(openStyle ?? "", nextStyle ?? "", StringComparison.OrdinalIgnoreCase));
        }
    }
}
