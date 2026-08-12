using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSave.Models;
using ScreenSave.Services;

namespace ScreenSave.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly FileIndexService _fileIndexService;
    private readonly FileLauncherService _fileLauncherService;
    private readonly DialogService _dialogService;
    private readonly SessionService _sessionService;
    private readonly FileWatchService _fileWatchService;
    private readonly ScreenSaveService _screenSaveService;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private CancellationTokenSource? _searchCancellation;

    [ObservableProperty] private ObservableCollection<IndexedFile> _files = [];
    public ObservableCollection<DateGroup> DateGroups { get; } = [];
    public ObservableCollection<WorkSession> Sessions { get; } = [];
    [ObservableProperty] private ObservableCollection<IndexedFile> _favoriteFiles = [];
    public SettingsViewModel Settings { get; }
    public IReadOnlyList<string> SortOptions { get; } = ["Modified: newest", "Modified: oldest", "Registered: newest", "Name", "Extension"];
    public IReadOnlyList<string> DateFilterOptions { get; } = ["All", "Today", "Last 7 days", "Last 30 days", "Custom range"];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand), nameof(OpenFileLocationCommand), nameof(RemoveFromIndexCommand), nameof(ToggleFavoriteCommand))]
    private IndexedFile? _selectedFile;

    [ObservableProperty] private string _statusMessage = "Add files to start your document index.";
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _selectedSortOption = "Modified: newest";
    [ObservableProperty] private string _selectedDateFilterOption = "All";
    [ObservableProperty] private DateTime? _customStartDate;
    [ObservableProperty] private DateTime? _customEndDate;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreSessionCommand), nameof(RenameSessionCommand), nameof(DeleteSessionCommand))]
    private WorkSession? _selectedSession;

    [ObservableProperty] private string _sessionName = string.Empty;
    [ObservableProperty] private int _restoreDelayMilliseconds = 400;
    [ObservableProperty] private int _todayModifiedFileCount;
    [ObservableProperty] private int _missingFileCount;
    [ObservableProperty] private bool _allFilesSelectedForFavorite;

    public MainViewModel(FileIndexService fileIndexService, FileLauncherService fileLauncherService, DialogService dialogService, SessionService sessionService, FileWatchService fileWatchService, SettingsViewModel settings, ScreenSaveService screenSaveService)
    {
        _fileIndexService = fileIndexService;
        _fileLauncherService = fileLauncherService;
        _dialogService = dialogService;
        _sessionService = sessionService;
        _fileWatchService = fileWatchService;
        Settings = settings;
        _screenSaveService = screenSaveService;
    }

    public async Task LoadAsync()
    {
        await RefreshAsync();
        await RefreshSessionsAsync();
        await Settings.LoadAsync();
        RestoreDelayMilliseconds = Settings.RestoreDelayMilliseconds;
    }

    partial void OnSearchTextChanged(string value) => DebounceSearch();
    partial void OnSelectedSortOptionChanged(string value) => _ = RefreshAsync();
    partial void OnSelectedDateFilterOptionChanged(string value) => _ = RefreshAsync();
    partial void OnSelectedSessionChanged(WorkSession? value) => SessionName = value?.Name ?? string.Empty;

    [RelayCommand]
    private async Task ApplyCustomRangeAsync() => await RefreshAsync();

    [RelayCommand]
    private async Task AddFilesAsync() => await RegisterFilesAsync(_dialogService.SelectFiles());

    [RelayCommand]
    private async Task CaptureScreenSaveAsync()
    {
        var candidates = await _screenSaveService.FindOpenDocumentsAsync();
        if (candidates.Count == 0)
        {
            StatusMessage = "No open registered documents were detected.";
            return;
        }
        var selection = new ScreenSaveSelectionViewModel(candidates);
        if (!_dialogService.SelectScreenSaveDocuments(selection)) return;
        var session = await _screenSaveService.SaveSelectionAsync(selection.Candidates);
        if (session is null)
        {
            StatusMessage = "Select at least one document to save.";
            return;
        }
        await RefreshSessionsAsync();
        SelectedSession = Sessions.FirstOrDefault(item => item.Id == session.Id);
        StatusMessage = $"Screen Save saved {selection.Candidates.Count(candidate => candidate.IsSelected)} document(s).";
    }

    [RelayCommand]
    private async Task CreateSessionAsync()
    {
        var session = await _sessionService.CreateAsync(SessionName, Files.Where(file => file.IsSelectedForSession));
        if (session is null)
        {
            StatusMessage = "Select one or more files for the session.";
            return;
        }
        foreach (var file in Files) file.IsSelectedForSession = false;
        SessionName = string.Empty;
        await RefreshSessionsAsync();
        SelectedSession = Sessions.FirstOrDefault(item => item.Id == session.Id);
        StatusMessage = "Session saved.";
    }

    [RelayCommand(CanExecute = nameof(HasSelectedSession))]
    private async Task RestoreSessionAsync()
    {
        await RestoreSessionAsync(SelectedSession!);
    }

    [RelayCommand]
    private async Task RestoreMostRecentSessionAsync()
    {
        var session = Sessions.FirstOrDefault();
        if (session is null)
        {
            StatusMessage = "No saved session is available.";
            return;
        }
        SelectedSession = session;
        await RestoreSessionAsync(session);
    }

    private async Task RestoreSessionAsync(WorkSession session)
    {
        var result = await _sessionService.RestoreAsync(session, Math.Max(0, Settings.RestoreDelayMilliseconds));
        StatusMessage = result.Summary;
        _dialogService.ShowInformation(result.Summary, "Session restore");
        await RefreshAsync();
    }

    [RelayCommand(CanExecute = nameof(HasSelectedSession))]
    private async Task RenameSessionAsync()
    {
        if (SelectedSession is null || string.IsNullOrWhiteSpace(SessionName)) return;
        await _sessionService.RenameAsync(SelectedSession.Id, SessionName);
        await RefreshSessionsAsync();
        SelectedSession = Sessions.FirstOrDefault(session => session.Id == SelectedSession?.Id);
        StatusMessage = "Session renamed.";
    }

    [RelayCommand(CanExecute = nameof(HasSelectedSession))]
    private async Task DeleteSessionAsync()
    {
        if (SelectedSession is null || !_dialogService.Confirm($"Delete session '{SelectedSession.Name}'?")) return;
        await _sessionService.DeleteAsync(SelectedSession.Id);
        SelectedSession = null;
        await RefreshSessionsAsync();
        StatusMessage = "Session deleted.";
    }

    public async Task RegisterFilesAsync(IEnumerable<string> paths)
    {
        var result = await _fileIndexService.RegisterFilesAsync(paths);
        if (result.AddedCount > 0) await _fileWatchService.StartAsync();
        await RefreshAsync();
        StatusMessage = $"Added: {result.AddedCount}; duplicates: {result.DuplicateCount}; unavailable: {result.MissingCount}.";
    }

    [RelayCommand(CanExecute = nameof(HasSelectedFile))]
    private async Task OpenFileAsync()
    {
        var result = await _fileLauncherService.OpenAsync(SelectedFile!);
        await HandleLaunchResultAsync(result, "File opened.");
    }

    [RelayCommand(CanExecute = nameof(HasSelectedFile))]
    private async Task OpenFileLocationAsync()
    {
        var result = await _fileLauncherService.OpenLocationAsync(SelectedFile!);
        await HandleLaunchResultAsync(result, "File location opened.");
    }

    [RelayCommand(CanExecute = nameof(HasSelectedFile))]
    private async Task ToggleFavoriteAsync()
    {
        await _fileIndexService.ToggleFavoriteAsync(SelectedFile!.Id);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task AddSelectedToFavoritesAsync()
    {
        var selectedFiles = Files.Where(file => file.IsSelectedForFavorite).ToList();
        if (selectedFiles.Count == 0)
        {
            StatusMessage = "Select one or more files to add to favorites.";
            return;
        }
        foreach (var file in selectedFiles.Where(file => !file.IsFavorite))
            await _fileIndexService.ToggleFavoriteAsync(file.Id);
        await RefreshAsync();
        StatusMessage = $"Added {selectedFiles.Count} file(s) to favorites.";
    }

    [RelayCommand(CanExecute = nameof(HasSelectedFile))]
    private async Task RemoveFromIndexAsync()
    {
        if (SelectedFile is null || !_dialogService.Confirm($"Remove '{SelectedFile.FileName}' from the index? The original file will remain.")) return;
        await _fileIndexService.RemoveAsync(SelectedFile.Id);
        await _fileWatchService.StartAsync();
        StatusMessage = "Removed from the index.";
        await RefreshAsync();
    }

    private bool HasSelectedFile() => SelectedFile is not null;
    private bool HasSelectedSession() => SelectedSession is not null;

    partial void OnAllFilesSelectedForFavoriteChanged(bool value)
    {
        foreach (var file in Files)
            file.IsSelectedForFavorite = value;
    }

    private void DebounceSearch()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;
        _ = SearchAfterDelayAsync(cancellationToken);
    }

    private async Task SearchAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(300, cancellationToken);
            await RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) { }
    }

    private async Task HandleLaunchResultAsync(FileLaunchResult result, string successMessage)
    {
        StatusMessage = result switch
        {
            FileLaunchResult.Success => successMessage,
            FileLaunchResult.Missing => "File not found. It is now marked as missing.",
            FileLaunchResult.Blocked => "For safety, executable files and shortcuts cannot be opened from ScreenSave.",
            _ => "Unable to open the file. Check its default Windows association."
        };
        if (result == FileLaunchResult.Missing) await RefreshAsync();
    }

    private async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _refreshGate.WaitAsync(cancellationToken);
        try
        {
            var currentId = SelectedFile?.Id;
            var files = await _fileIndexService.GetAllAsync(CreateQuery(), cancellationToken);
            Files = new ObservableCollection<IndexedFile>(files);
            AllFilesSelectedForFavorite = false;
            FavoriteFiles = new ObservableCollection<IndexedFile>(files.Where(file => file.IsFavorite));
            TodayModifiedFileCount = files.Count(file => file.ModifiedAt.ToLocalTime().Date == DateTime.Today);
            MissingFileCount = files.Count(file => file.IsMissing);
            DateGroups.Clear();
            foreach (var group in files.GroupBy(file => file.ModifiedAt.ToLocalTime().Date).OrderByDescending(group => group.Key))
                DateGroups.Add(new DateGroup(group.Key, group));
            SelectedFile = Files.FirstOrDefault(file => file.Id == currentId);
            await new FileLogService().LogAsync("INFO", $"File list refreshed: count={files.Count}, sort={SelectedSortOption}, filter={SelectedDateFilterOption}.");
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task RefreshSessionsAsync(CancellationToken cancellationToken = default)
    {
        var currentId = SelectedSession?.Id;
        var sessions = await _sessionService.GetSessionsAsync(cancellationToken);
        Sessions.Clear();
        foreach (var session in sessions) Sessions.Add(session);
        SelectedSession = Sessions.FirstOrDefault(session => session.Id == currentId);
    }

    private FileQuery CreateQuery()
    {
        var (from, toExclusive) = GetDateRangeUtc();
        return new FileQuery
        {
            SearchText = SearchText,
            ModifiedFromUtc = from,
            ModifiedToExclusiveUtc = toExclusive,
            SortOrder = SelectedSortOption switch
            {
                "Modified: oldest" => FileSortOrder.ModifiedOldest,
                "Registered: newest" => FileSortOrder.RegisteredNewest,
                "Name" => FileSortOrder.Name,
                "Extension" => FileSortOrder.Extension,
                _ => FileSortOrder.ModifiedNewest
            }
        };
    }

    private (DateTime? From, DateTime? ToExclusive) GetDateRangeUtc()
    {
        var today = DateTime.Today;
        var range = SelectedDateFilterOption switch
        {
            "Today" => (today, today.AddDays(1)),
            "Last 7 days" => (today.AddDays(-6), today.AddDays(1)),
            "Last 30 days" => (today.AddDays(-29), today.AddDays(1)),
            "Custom range" => (CustomStartDate?.Date, CustomEndDate?.Date.AddDays(1)),
            _ => ((DateTime?)null, (DateTime?)null)
        };
        return (range.Item1?.ToUniversalTime(), range.Item2?.ToUniversalTime());
    }
}
