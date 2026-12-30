using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Inlay;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A key or a combination of them, each in an outline like the one on the Dismiss button.</summary>
    internal sealed class KeyCaps : StackPanel
    {
        public KeyCaps(string shortcut, CardInk ink)
        {
            (Orientation, Spacing, VerticalAlignment) = (Orientation.Horizontal, 4, VerticalAlignment.Center);
            Children.AddRange(shortcut.Split('+').Select(key => new Border
            {
                Height = 20,
                Padding = new Thickness(6, 0),
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1),
                BorderBrush = ink.Quiet,
                Child = Middle(CardInk.Write(11, ink.Quiet, FontWeight.SemiBold, key)),
            }));
        }

        private static TextBlock Middle(TextBlock text)
        {
            text.VerticalAlignment = VerticalAlignment.Center;
            return text;
        }
    }

    /// <summary>One result: its mark, name, detail and kind. The chosen one has Chord's accent fill and outline.</summary>
    internal sealed class InlayRow : QuietButton
    {
        public const double Tall = 46;
        private readonly Border _face;
        private readonly TextBlock _detail;
        private readonly TextBlock _kind;
        private readonly CardInk _ink;

        public InlayRow(PaletteItem item, string typed, double width, CardInk ink, IAppIcons icons, Action press)
            : base(new Border { Width = width, Height = Tall, Padding = new Thickness(10, 0), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2) }, press)
        {
            (_ink, _face) = (ink, (Border)Content!);
            (Padding, CornerRadius, Focusable) = (default, _face.CornerRadius, false);
            TextBlock name = Named(item.Title, item.Fixed is null ? typed : "", ink);
            _detail = CardInk.Write(13, ink.Quiet, text: item.Detail);
            _kind = CardInk.Write(12, ink.Quiet, text: item.Kind);
            Control mark = item.Target is { } target ? new AppMark(item.Title, 28, true, ink, icons, target) : InlaySymbols.Mark(item.Symbol, ink);
            Grid line = new() { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"), ColumnSpacing = 12, Children = { mark, name, _detail, _kind } };
            // A long name must leave room for what kind of thing it is.
            name.MaxWidth = width - 170;
            foreach ((int column, Control part) in line.Children.Index())
            {
                Grid.SetColumn(part, column);
                part.VerticalAlignment = VerticalAlignment.Center;
            }

            _face.Child = line;
            AutomationProperties.SetName(this, item.Kind.Length > 0 ? $"{item.Title}, {item.Kind}" : item.Title);
            Light(false);
        }

        public void Light(bool on)
        {
            _face.Background = on ? _ink.AccentWash : Brushes.Transparent;
            _face.BorderBrush = on ? _ink.Accent : Brushes.Transparent;
            _detail.Foreground = _kind.Foreground = on ? _ink.Text : _ink.Quiet;
        }

        /// <summary>The name, with what was typed in bold.</summary>
        private static TextBlock Named(string name, string typed, CardInk ink)
        {
            TextBlock text = CardInk.Write(15, ink.Text, text: name);
            int at = typed.Length > 0 ? name.IndexOf(typed, StringComparison.CurrentCultureIgnoreCase) : -1;
            if (at >= 0)
            {
                text.Inlines = [new Run(name[..at]), new Run(name.Substring(at, typed.Length)) { FontWeight = FontWeight.Bold }, new Run(name[(at + typed.Length)..])];
            }

            return text;
        }
    }

    /// <summary>One of the other things to do with a result, with its key.</summary>
    internal sealed class InlayMenuRow : QuietButton
    {
        private readonly Border _face;
        private readonly CardInk _ink;

        public InlayMenuRow(string name, string shortcut, CardInk ink, Action press)
            : base(new Border { Width = 284, Height = 40, Padding = new Thickness(10, 0), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2) }, press)
        {
            (_ink, _face) = (ink, (Border)Content!);
            (Padding, CornerRadius, Focusable) = (default, _face.CornerRadius, false);
            TextBlock label = CardInk.Write(14, ink.Text, text: name);
            label.VerticalAlignment = VerticalAlignment.Center;
            Grid line = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { label } };
            if (shortcut.Length > 0)
            {
                KeyCaps keys = new(shortcut, ink);
                Grid.SetColumn(keys, 1);
                line.Children.Add(keys);
            }

            _face.Child = line;
            AutomationProperties.SetName(this, name);
        }

        public void Light(bool on)
        {
            _face.Background = on ? _ink.AccentWash : Brushes.Transparent;
            _face.BorderBrush = on ? _ink.Accent : Brushes.Transparent;
        }
    }

    /// <summary>The answer to a sum, in Canvas' large light figures.</summary>
    internal sealed class InlayAnswer : QuietButton
    {
        private readonly Border _face;
        private readonly CardInk _ink;

        public InlayAnswer(PaletteItem item, double width, CardInk ink, Action press)
            : base(new Border { Width = width, Height = 104, Padding = new Thickness(16, 10), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2) }, press)
        {
            (_ink, _face) = (ink, (Border)Content!);
            (Padding, CornerRadius, Focusable) = (default, _face.CornerRadius, false);
            TextBlock answer = CardInk.Write(44, ink.Text, FontWeight.Light, item.Answer!);
            answer.LetterSpacing = -0.5;
            _face.Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardInk.Write(13, ink.Text, text: item.Title), answer } };
            AutomationProperties.SetName(this, $"{item.Title} is {item.Answer}");
            Light(false);
        }

        public void Light(bool on)
        {
            _face.Background = on ? _ink.AccentWash : _ink.Fill;
            _face.BorderBrush = on ? _ink.Accent : Brushes.Transparent;
        }
    }

    internal static class InlaySymbols
    {
        public static Border Mark(string symbol, CardInk ink)
        {
            return new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = ink.Fill,
                Child = new MaterialIcon { Kind = Kind(symbol), Width = 17, Height = 17, Foreground = ink.Text },
            };
        }

        public static MaterialIconKind Kind(string symbol)
        {
            return symbol switch
            {
                PaletteSymbols.Volume => MaterialIconKind.VolumeHigh,
                PaletteSymbols.Muted => MaterialIconKind.VolumeOff,
                PaletteSymbols.Brightness => MaterialIconKind.WhiteBalanceSunny,
                PaletteSymbols.PlayPause => MaterialIconKind.PlayPause,
                PaletteSymbols.Next => MaterialIconKind.SkipNext,
                PaletteSymbols.Previous => MaterialIconKind.SkipPrevious,
                PaletteSymbols.Web => MaterialIconKind.Web,
                PaletteSymbols.Command => MaterialIconKind.Console,
                PaletteSymbols.Folder => MaterialIconKind.FolderOutline,
                PaletteSymbols.Lock => MaterialIconKind.LockOutline,
                PaletteSymbols.Sleep => MaterialIconKind.WeatherNight,
                PaletteSymbols.LogOut => MaterialIconKind.Logout,
                PaletteSymbols.Restart => MaterialIconKind.Restart,
                PaletteSymbols.ShutDown => MaterialIconKind.Power,
                PaletteSymbols.Bin => MaterialIconKind.TrashCanOutline,
                PaletteSymbols.Hub => MaterialIconKind.ViewDashboardOutline,
                PaletteSymbols.Back => MaterialIconKind.ArrowLeft,
                _ => MaterialIconKind.Magnify,
            };
        }
    }
}
