using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MosaicShell.Host.ViewModels.ModulePage;

namespace MosaicShell.Host.Views
{
    /// <summary>The module page drawn from a Core schema (<see cref="ViewModels.ModulePage.ModulePageViewModel"/>).</summary>
    public partial class ModulePageView : UserControl
    {
        public ModulePageView()
        {
            InitializeComponent();
        }

        private async void OnChoosePictureClicked(object? sender, RoutedEventArgs e)
        {
            if (sender is not Control { DataContext: PictureRowViewModel row } || TopLevel.GetTopLevel(this) is not { } top)
            {
                return;
            }

            IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new()
            {
                Title = "Choose a picture",
                AllowMultiple = false,
                FileTypeFilter = [FilePickerFileTypes.ImageAll],
            });
            if (files.Count == 1 && files[0].TryGetLocalPath() is string path)
            {
                row.Choose(path);
            }
        }
    }
}
