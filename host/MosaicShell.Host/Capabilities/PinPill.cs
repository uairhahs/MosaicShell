using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>Keeps an overlay open when another window is used.</summary>
    internal sealed class PinPill : PillButton
    {
        private readonly MaterialIcon _icon = new()
        {
            Width = 14,
            Height = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.White,
            IsHitTestVisible = false,
        };

        public PinPill() : base()
        {
            Child = _icon;
            ApplyScale(1);
            Width = Height;
            ShowPinned(false);
        }

        public void ShowPinned(bool pinned)
        {
            _icon.Kind = pinned ? MaterialIconKind.Pin : MaterialIconKind.PinOutline;
            string what = pinned ? "Pinned: stays open. Click to unpin" : "Pin: keep open when you click elsewhere";
            Call(what);
            ToolTip.SetTip(this, what);
        }
    }
}
