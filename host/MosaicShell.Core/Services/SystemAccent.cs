using System.Runtime.InteropServices;

namespace MosaicShell.Core.Services
{
    /// <summary>The desktop's accent colour, for Tessera's "System" choice and Pulse's "System accent" colours.</summary>
    public interface ISystemAccent
    {
        /// <summary>Read each time it is asked, so an accent changed on the desktop shows without a restart.</summary>
        (byte A, byte R, byte G, byte B) Current { get; }
    }

    /// <summary>A desktop that names no accent: the Windows blue.</summary>
    public sealed class DefaultSystemAccent : ISystemAccent
    {
        public static readonly (byte A, byte R, byte G, byte B) Blue = (255, 2, 115, 205);

        public (byte A, byte R, byte G, byte B) Current => Blue;
    }

    /// <summary>Windows' DWM colorization.</summary>
    public sealed class WindowsSystemAccent : ISystemAccent
    {
        public (byte A, byte R, byte G, byte B) Current
        {
            get
            {
                if (OperatingSystem.IsWindows())
                {
                    try
                    {
                        if (DwmGetColorizationColor(out uint color, out _) == 0)
                        {
                            return FromColorization(color);
                        }
                    }
                    catch { /* keep the default */ }
                }

                return DefaultSystemAccent.Blue;
            }
        }

        /// <summary>The ARGB colorization, an empty alpha made opaque; the default when it is near black or near white.</summary>
        public static (byte A, byte R, byte G, byte B) FromColorization(uint color)
        {
            byte a = (byte)((color >> 24) & 0xFF);
            byte r = (byte)((color >> 16) & 0xFF);
            byte g = (byte)((color >> 8) & 0xFF);
            byte b = (byte)(color & 0xFF);
            return r + g + b is > 30 and < 750 ? (a == 0 ? (byte)255 : a, r, g, b) : DefaultSystemAccent.Blue;
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmGetColorizationColor(out uint pcrColorization, out bool pfOpaqueBlend);
    }
}
