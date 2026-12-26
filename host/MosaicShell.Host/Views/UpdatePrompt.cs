using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MosaicShell.Host.Views
{
    /// <summary>Asks whether to install a newer release now. Closing it means later.</summary>
    public sealed class UpdatePrompt : Window
    {
        public UpdatePrompt(string version, string whatHappens)
        {
            Title = "MosaicShell update";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Button later = new() { Content = "Later", IsCancel = true };
            later.Click += (_, _) => Close(false);
            Button now = new() { Content = "Update now", IsDefault = true, Classes = { "accent" } };
            now.Click += (_, _) => Close(true);

            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Spacing = 12,
                MaxWidth = 420,
                Children =
                {
                    new TextBlock { Text = $"Update to MosaicShell {version}?", FontSize = 20, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = whatHappens, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Margin = new Thickness(0, 8, 0, 0),
                        Children = { later, now },
                    },
                },
            };
        }
    }
}
