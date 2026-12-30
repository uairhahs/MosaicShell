namespace MosaicShell.Core.Services.Gnome
{
    public static partial class GnomeOsdGuardExtension
    {
        /// <summary>The top bar icon's file in the extension's folder; "-symbolic" makes Shell tint it like its own.</summary>
        public const string PanelIconFile = "mosaicshell-symbolic.svg";

        /// <summary>
        /// MosaicShell's logo in one colour as a 16 px symbolic SVG. It ships inside the extension so the icon does
        /// not depend on MosaicShell's icons being installed in the icon theme.
        /// </summary>
        public const string PanelIconSvg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 16 16"><path fill="#bebebe" d="M1 2.5Q1 1 2.5 1L5.5 1Q7 1 7 2.5L7 1.42Q7 2.17 6.47 2.7L2.7 6.47Q2.17 7 1.42 7L2.5 7Q1 7 1 5.5ZM15 2.5Q15 1 13.5 1L10.5 1Q9 1 9 2.5L9 1.42Q9 2.17 9.53 2.7L13.3 6.47Q13.8 7 14.6 7L13.5 7Q15 7 15 5.5ZM1 13.5Q1 15 2.5 15L5.5 15Q7 15 7 13.5L7 14.6Q7 13.8 6.47 13.3L2.7 9.53Q2.17 9 1.42 9L2.5 9Q1 9 1 10.5ZM15 13.5Q15 15 13.5 15L10.5 15Q9 15 9 13.5L9 14.6Q9 13.8 9.53 13.3L13.3 9.53Q13.8 9 14.6 9L13.5 9Q15 9 15 10.5ZM7.21 5.8Q8 5 8.79 5.8L10.2 7.21Q11 8 10.2 8.79L8.79 10.2Q8 11 7.21 10.2L5.8 8.79Q5 8 5.8 7.21Z"/></svg>
            """;
    }
}
