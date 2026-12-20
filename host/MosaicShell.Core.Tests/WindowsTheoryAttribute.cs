namespace MosaicShell.Core.Tests
{
    /// <summary>The theory form of <see cref="WindowsFactAttribute"/>: skipped, not dropped, off Windows.</summary>
    public sealed class WindowsTheoryAttribute : TheoryAttribute
    {
        public WindowsTheoryAttribute()
        {
            if (!OperatingSystem.IsWindows())
            {
                Skip = "Windows only.";
            }
        }
    }
}
