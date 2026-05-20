using System.Collections.ObjectModel;
using System.Windows.Input;
using FileMind.App.Commands;
using FileMind.App.Services;
using FileMind.Core.Data;
using FileMind.Core.Models;
using FileMind.Worker.Indexing;

namespace FileMind.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private const int DefaultPageSize = 500;

    private readonly FileRepository _repository;
    private readonly FileIndexingWorker _indexingWorker;
    private readonly IFolderPicker _folderPicker;
    private CancellationTokenSource? _scanCancellation;

    private RootFolderRecord? _selectedRootFolder;
    private FileRecord? _selectedFile;
    private string _searchText = string.Empty;
    private string _statusMessage = "준비됨";
    private bool _isBusy;
    private int _currentPage;
    private int _totalCount;

    public MainViewModel(
        FileRepository repository,
        FileIndexingWorker indexingWorker,
        IFolderPicker folderPicker)
    {
        _repository = repository;
        _indexingWorker = indexingWorker;
        _folderPicker = folderPicker;

        SelectRootFolderCommand = new AsyncRelayCommand(SelectRootFolderAsync, () => !IsBusy);
        RescanSelectedRootCommand = new AsyncRelayCommand(RescanSelectedRootAsync, () => !IsBusy && SelectedRootFolder is not null);
        SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsBusy);
        ClearSearchCommand = new AsyncRelayCommand(ClearSearchAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(SearchText));
        NextPageCommand = new AsyncRelayCommand(NextPageAsync, () => !IsBusy && CanGoNext);
        PreviousPageCommand = new AsyncRelayCommand(PreviousPageAsync, () => !IsBusy && CanGoPrevious);
        CancelScanCommand = new RelayCommand(CancelScan, () => IsBusy);
    }

    public ObservableCollection<RootFolderRecord> RootFolders { get; } = [];

    public ObservableCollection<FileRecord> Files { get; } = [];

    public ICommand SelectRootFolderCommand { get; }

    public ICommand RescanSelectedRootCommand { get; }

    public ICommand SearchCommand { get; }

    public ICommand ClearSearchCommand { get; }

    public ICommand NextPageCommand { get; }

    public ICommand PreviousPageCommand { get; }

    public ICommand CancelScanCommand { get; }

    public RootFolderRecord? SelectedRootFolder
    {
        get => _selectedRootFolder;
        set
        {
            if (SetProperty(ref _selectedRootFolder, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public FileRecord? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (SetProperty(ref _selectedFile, value))
            {
                OnPropertyChanged(nameof(HasSelectedFile));
                OnPropertyChanged(nameof(PreviewImagePath));
                OnPropertyChanged(nameof(SelectedVideoUri));
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public int CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (SetProperty(ref _currentPage, value))
            {
                OnPropertyChanged(nameof(PageText));
                OnPropertyChanged(nameof(CanGoPrevious));
                OnPropertyChanged(nameof(CanGoNext));
                RaiseCommandStates();
            }
        }
    }

    public int TotalCount
    {
        get => _totalCount;
        private set
        {
            if (SetProperty(ref _totalCount, value))
            {
                OnPropertyChanged(nameof(PageText));
                OnPropertyChanged(nameof(CanGoNext));
                RaiseCommandStates();
            }
        }
    }

    public bool HasSelectedFile => SelectedFile is not null;

    public bool CanGoPrevious => CurrentPage > 0;

    public bool CanGoNext => (CurrentPage + 1) * DefaultPageSize < TotalCount;

    public string PageText
    {
        get
        {
            if (TotalCount == 0)
            {
                return "0 / 0";
            }

            var start = CurrentPage * DefaultPageSize + 1;
            var end = Math.Min((CurrentPage + 1) * DefaultPageSize, TotalCount);
            return $"{start:n0}-{end:n0} / {TotalCount:n0}";
        }
    }

    public string? PreviewImagePath
    {
        get
        {
            if (SelectedFile?.FileType != FileTypeKind.Image)
            {
                return null;
            }

            return !string.IsNullOrWhiteSpace(SelectedFile.ThumbnailPath)
                ? SelectedFile.ThumbnailPath
                : SelectedFile.FullPath;
        }
    }

    public Uri? SelectedVideoUri
    {
        get
        {
            if (SelectedFile?.FileType != FileTypeKind.Video)
            {
                return null;
            }

            return new Uri(SelectedFile.FullPath);
        }
    }

    public async Task InitializeAsync()
    {
        await LoadRootFoldersAsync();
        await LoadFilesAsync();
    }

    private async Task SelectRootFolderAsync()
    {
        var path = _folderPicker.PickFolder();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        await ScanFolderAsync(path);
    }

    private async Task RescanSelectedRootAsync()
    {
        if (SelectedRootFolder is null)
        {
            return;
        }

        await ScanFolderAsync(SelectedRootFolder.Path);
    }

    private async Task SearchAsync()
    {
        CurrentPage = 0;
        await LoadFilesAsync();
    }

    private async Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        CurrentPage = 0;
        await LoadFilesAsync();
    }

    private async Task NextPageAsync()
    {
        if (!CanGoNext)
        {
            return;
        }

        CurrentPage++;
        await LoadFilesAsync();
    }

    private async Task PreviousPageAsync()
    {
        if (!CanGoPrevious)
        {
            return;
        }

        CurrentPage--;
        await LoadFilesAsync();
    }

    private void CancelScan()
    {
        _scanCancellation?.Cancel();
        StatusMessage = "중지 요청됨";
    }

    private async Task ScanFolderAsync(string path)
    {
        IsBusy = true;
        _scanCancellation = new CancellationTokenSource();

        try
        {
            var progress = new Progress<IndexingProgress>(item =>
            {
                StatusMessage =
                    $"스캔 {item.ScannedCount:n0}개, 신규 {item.IndexedCount:n0}, 갱신 {item.UpdatedCount:n0}, 건너뜀 {item.SkippedCount:n0}";
            });

            var summary = await _indexingWorker.IndexRootAsync(path, progress, _scanCancellation.Token);
            StatusMessage =
                $"완료: 스캔 {summary.ScannedCount:n0}, 신규 {summary.IndexedCount:n0}, 갱신 {summary.UpdatedCount:n0}, 삭제 표시 {summary.DeletedCount:n0}, 오류 {summary.ErrorCount:n0}";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "스캔 중지됨";
        }
        finally
        {
            _scanCancellation.Dispose();
            _scanCancellation = null;
            IsBusy = false;

            await LoadRootFoldersAsync();
            CurrentPage = 0;
            await LoadFilesAsync();
        }
    }

    private async Task LoadRootFoldersAsync()
    {
        var selectedPath = SelectedRootFolder?.Path;
        var folders = await _repository.GetRootFoldersAsync();

        RootFolders.Clear();
        foreach (var folder in folders)
        {
            RootFolders.Add(folder);
        }

        SelectedRootFolder = RootFolders.FirstOrDefault(folder => folder.Path == selectedPath) ?? RootFolders.FirstOrDefault();
    }

    private async Task LoadFilesAsync()
    {
        var query = new FileSearchQuery(SearchText, CurrentPage * DefaultPageSize, DefaultPageSize);
        var total = await _repository.CountFilesAsync(SearchText);
        var files = await _repository.SearchFilesAsync(query);

        TotalCount = total;
        Files.Clear();
        foreach (var file in files)
        {
            Files.Add(file);
        }

        SelectedFile = Files.FirstOrDefault();
    }

    private void RaiseCommandStates()
    {
        Raise(SelectRootFolderCommand);
        Raise(RescanSelectedRootCommand);
        Raise(SearchCommand);
        Raise(ClearSearchCommand);
        Raise(NextPageCommand);
        Raise(PreviousPageCommand);
        Raise(CancelScanCommand);
    }

    private static void Raise(ICommand command)
    {
        switch (command)
        {
            case AsyncRelayCommand asyncCommand:
                asyncCommand.RaiseCanExecuteChanged();
                break;
            case RelayCommand relayCommand:
                relayCommand.RaiseCanExecuteChanged();
                break;
        }
    }
}
