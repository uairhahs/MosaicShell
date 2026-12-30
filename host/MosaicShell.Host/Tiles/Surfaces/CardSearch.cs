using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A card's search field: a mark and a line of text on a round fill.</summary>
    internal sealed class CardSearch : Border
    {
        /// <param name="ink">The card's colours.</param>
        /// <param name="typed">What it starts with.</param>
        /// <param name="hint">Shown while it is empty.</param>
        /// <param name="name">For a screen reader.</param>
        /// <param name="size">Of the text.</param>
        /// <param name="mark">Stands before the text, a glass if there is none.</param>
        public CardSearch(CardInk ink, string typed, string hint, string name, double size, Control? mark = null)
        {
            Box = Make(ink, typed, hint, name, size);
            mark ??= new MaterialIcon { Kind = MaterialIconKind.Magnify, Width = 20, Height = 20, Foreground = ink.Quiet };
            Grid.SetColumn(Box, 1);
            CornerRadius = new CornerRadius(14);
            Background = ink.Fill;
            ClipToBounds = true;
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, Margin = new Thickness(14, 0), Children = { mark, Box } };
        }

        public TextBox Box { get; }

        private static TextBox Make(CardInk ink, string typed, string hint, string name, double size)
        {
            return new TextBox
            {
                Text = typed,
                CaretIndex = typed.Length,
                FontSize = size,
                Foreground = ink.Text,
                VerticalAlignment = VerticalAlignment.Center,
                [AutomationProperties.NameProperty] = name,
                // The theme's box brings a fill, an outline and an underline of its own.
                Template = new FuncControlTemplate<TextBox>((box, names) => new Panel
                {
                    Background = Brushes.Transparent,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = hint,
                            Foreground = ink.Quiet,
                            VerticalAlignment = VerticalAlignment.Center,
                            [!IsVisibleProperty] = box.GetObservable(TextBox.TextProperty, text => string.IsNullOrEmpty(text)).ToBinding(),
                        },
                        new TextPresenter
                        {
                            Name = "PART_TextPresenter",
                            CaretBrush = ink.Accent,
                            VerticalAlignment = VerticalAlignment.Center,
                            SelectionBrush = ink.Rest,
                            [!!TextPresenter.TextProperty] = box[!!TextBox.TextProperty],
                            [!!TextPresenter.CaretIndexProperty] = box[!!TextBox.CaretIndexProperty],
                            [!TextPresenter.SelectionStartProperty] = box[!TextBox.SelectionStartProperty],
                            [!TextPresenter.SelectionEndProperty] = box[!TextBox.SelectionEndProperty],
                        }.RegisterInNameScope(names),
                    },
                }),
            };
        }
    }
}
