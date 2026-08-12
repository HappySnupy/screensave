using ScreenSave.Models;
using ScreenSave.Plugins;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ScreenSave.Services;

public class ScreenSaveService(DocumentPluginService pluginService, FileIndexService fileIndexService, SessionService sessionService)
{
    public async Task<IReadOnlyList<OpenDocumentCandidate>> FindOpenDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var detected = await pluginService.DetectOpenDocumentsAsync(cancellationToken);
        var detectedPaths = detected.Select(document => document.FullPath).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (detectedPaths.Count > 0)
            await fileIndexService.RegisterFilesAsync(detectedPaths, cancellationToken);
        var indexedFiles = await fileIndexService.GetAllAsync(cancellationToken: cancellationToken);
        var filesByPath = indexedFiles.ToDictionary(file => file.FullPath, StringComparer.OrdinalIgnoreCase);
        return detectedPaths.Select(path => filesByPath.GetValueOrDefault(path))
            .Where(file => file is not null).Cast<IndexedFile>().DistinctBy(file => file.Id)
            .Select(file => new OpenDocumentCandidate(file)).ToList();
    }

    public Task<WorkSession?> SaveSelectionAsync(IEnumerable<OpenDocumentCandidate> candidates, CancellationToken cancellationToken = default)
    {
        return sessionService.CreateAsync($"Screen Save {DateTime.Now:g}", candidates.Where(candidate => candidate.IsSelected).Select(candidate => candidate.File), cancellationToken);
    }
}

public sealed partial class OpenDocumentCandidate(IndexedFile file) : ObservableObject
{
    public IndexedFile File { get; } = file;
    [ObservableProperty] private bool _isSelected = true;
}
