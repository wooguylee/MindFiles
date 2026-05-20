using System.Windows;
using FileMind.App.Services;
using FileMind.App.ViewModels;
using FileMind.Core.Data;
using FileMind.Core.Services;
using FileMind.Core.Utilities;
using FileMind.Worker.Indexing;

namespace FileMind.App;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var paths = AppDataPaths.CreateDefault();
            var repository = new FileRepository(paths.DatabasePath);
            await repository.InitializeAsync();

            var thumbnailGenerator = new ThumbnailGenerator(paths.ThumbnailDirectory);
            var indexingWorker = new FileIndexingWorker(repository, thumbnailGenerator);
            var viewModel = new MainViewModel(repository, indexingWorker, new FolderPicker());

            var window = new MainWindow
            {
                DataContext = viewModel
            };

            window.Show();
            await viewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                ex.Message,
                "FileMind 시작 실패",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }
}
