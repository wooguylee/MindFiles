using System.Windows;
using System.Windows.Input;
using FileMind.App.ViewModels;

namespace FileMind.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void SearchBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel viewModel)
        {
            return;
        }

        if (viewModel.SearchCommand.CanExecute(null))
        {
            viewModel.SearchCommand.Execute(null);
        }
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        PreviewPlayer.Play();
    }

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        PreviewPlayer.Pause();
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        PreviewPlayer.Stop();
    }

    private void PreviewPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.StatusMessage = $"동영상 미리보기 실패: {e.ErrorException.Message}";
        }
    }
}
