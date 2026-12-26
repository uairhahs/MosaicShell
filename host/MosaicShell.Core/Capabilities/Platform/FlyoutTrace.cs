namespace MosaicShell.Core.Capabilities.Platform
{
    /// <summary>
    /// Diagnostic sink for flyout routing decisions.
    /// <para>
    /// Core decides whether to present, patch or refresh but owns no logging. Its decision cannot be read
    /// from the Host-side effect (a <c>Show</c> or <c>Update</c> line): the same trigger resolves differently
    /// depending on a visibility answer that Core reads from Host and then discards. Host wires
    /// <see cref="Sink"/> to its flyout log so the decision and its inputs are recorded together.
    /// </para>
    /// No-op until wired, so Core keeps no dependency on any Host logging type.
    /// </summary>
    public static class FlyoutTrace
    {
        public static Action<string>? Sink { get; set; }

        public static bool IsEnabled => Sink is not null;

        public static void Write(string message)
        {
            try
            {
                Sink?.Invoke(message);
            }
            catch
            {
                // Diagnostics must never break routing.
            }
        }
    }
}
