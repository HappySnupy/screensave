using ScreenSave.Data;
using ScreenSave.Models;
using Microsoft.EntityFrameworkCore;

namespace ScreenSave.Services;

public class FileIndexService(DatabaseInitializer databaseInitializer, FileMetadataService metadataService)
{
    public async Task<IReadOnlyList<IndexedFile>> GetAllAsync(FileQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new FileQuery();
        await using var context = databaseInitializer.CreateContext();
        IQueryable<IndexedFile> files = context.IndexedFiles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var search = query.SearchText.Trim();
            files = files.Where(file => file.FileName.Contains(search) || file.FullPath.Contains(search) || file.Extension.Contains(search) || (file.Tags != null && file.Tags.Contains(search)));
        }
        if (query.ModifiedFromUtc is not null) files = files.Where(file => file.ModifiedAt >= query.ModifiedFromUtc);
        if (query.ModifiedToExclusiveUtc is not null) files = files.Where(file => file.ModifiedAt < query.ModifiedToExclusiveUtc);
        files = query.SortOrder switch
        {
            FileSortOrder.ModifiedOldest => files.OrderBy(file => file.ModifiedAt),
            FileSortOrder.RegisteredNewest => files.OrderByDescending(file => file.RegisteredAt),
            FileSortOrder.Name => files.OrderBy(file => file.FileName),
            FileSortOrder.Extension => files.OrderBy(file => file.Extension).ThenBy(file => file.FileName),
            _ => files.OrderByDescending(file => file.ModifiedAt)
        };
        return await files.ToListAsync(cancellationToken);
    }

    public async Task<FileRegistrationResult> RegisterFilesAsync(IEnumerable<string> filePaths, CancellationToken cancellationToken = default)
    {
        var result = new FileRegistrationResult();
        await using var context = databaseInitializer.CreateContext();
        foreach (var path in filePaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var metadata = await metadataService.GetMetadataAsync(path, cancellationToken);
            if (metadata is null) { result.MissingCount++; continue; }
            if (await context.IndexedFiles.AnyAsync(file => file.FullPath == metadata.FullPath, cancellationToken)) { result.DuplicateCount++; continue; }
            var now = DateTime.UtcNow;
            context.IndexedFiles.Add(new IndexedFile
            {
                FileName = metadata.FileName, FullPath = metadata.FullPath, Extension = metadata.Extension,
                FileSize = metadata.FileSize, CreatedAt = metadata.CreatedAt, ModifiedAt = metadata.ModifiedAt,
                RegisteredAt = now, LastIndexedAt = now, IsMissing = false
            });
            result.AddedCount++;
        }
        if (result.AddedCount > 0) await context.SaveChangesAsync(cancellationToken);
        await new FileLogService().LogAsync("INFO", $"File registration completed: added={result.AddedCount}, duplicates={result.DuplicateCount}, unavailable={result.MissingCount}.");
        return result;
    }

    public async Task<bool> RemoveAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var file = await context.IndexedFiles.FindAsync([id], cancellationToken);
        if (file is null) return false;
        context.IndexedFiles.Remove(file);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task MarkMissingAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var file = await context.IndexedFiles.FindAsync([id], cancellationToken);
        if (file is null) return;
        file.IsMissing = true;
        file.LastIndexedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ToggleFavoriteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var file = await context.IndexedFiles.FindAsync([id], cancellationToken);
        if (file is null) return false;
        file.IsFavorite = !file.IsFavorite;
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<string>> GetIndexedDirectoriesAsync(CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var paths = await context.IndexedFiles.AsNoTracking().Select(file => file.FullPath).ToListAsync(cancellationToken);
        return paths.Select(Path.GetDirectoryName).Where(path => !string.IsNullOrWhiteSpace(path)).Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task ReindexAllAsync(CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var files = await context.IndexedFiles.ToListAsync(cancellationToken);
        foreach (var file in files)
            await RefreshFileAsync(context, file, "Recheck", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ProcessFileEventAsync(string fullPath, string changeType, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var file = await context.IndexedFiles.SingleOrDefaultAsync(item => item.FullPath == fullPath, cancellationToken);
        if (file is null) return;
        await RefreshFileAsync(context, file, changeType, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ProcessRenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var file = await context.IndexedFiles.SingleOrDefaultAsync(item => item.FullPath == oldPath, cancellationToken);
        if (file is null) return;
        var metadata = await GetMetadataWithRetryAsync(newPath, cancellationToken);
        if (metadata is null)
        {
            if (!File.Exists(newPath)) await MarkMissingAsync(context, file, "Renamed", oldPath, newPath);
            await context.SaveChangesAsync(cancellationToken);
            return;
        }
        var duplicate = await context.IndexedFiles.AnyAsync(item => item.Id != file.Id && item.FullPath == metadata.FullPath, cancellationToken);
        if (duplicate) return;
        var previousPath = file.FullPath;
        var previousModified = file.ModifiedAt;
        ApplyMetadata(file, metadata);
        AddHistory(context, file, "Renamed", previousModified, file.ModifiedAt, previousPath, file.FullPath);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task RefreshFileAsync(AppDbContext context, IndexedFile file, string changeType, CancellationToken cancellationToken)
    {
        var metadata = await GetMetadataWithRetryAsync(file.FullPath, cancellationToken);
        if (metadata is null)
        {
            if (!File.Exists(file.FullPath)) await MarkMissingAsync(context, file, changeType, file.FullPath, null);
            return;
        }
        var previousModified = file.ModifiedAt;
        var previousSize = file.FileSize;
        var wasMissing = file.IsMissing;
        ApplyMetadata(file, metadata);
        if (wasMissing || previousModified != file.ModifiedAt || previousSize != file.FileSize)
            AddHistory(context, file, changeType, previousModified, file.ModifiedAt, file.FullPath, file.FullPath);
    }

    private async Task<FileMetadata?> GetMetadataWithRetryAsync(string path, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var metadata = await metadataService.GetMetadataAsync(path, cancellationToken);
            if (metadata is not null || !File.Exists(path)) return metadata;
            await Task.Delay(250 * (attempt + 1), cancellationToken);
        }
        return null;
    }

    private static void ApplyMetadata(IndexedFile file, FileMetadata metadata)
    {
        file.FileName = metadata.FileName;
        file.FullPath = metadata.FullPath;
        file.Extension = metadata.Extension;
        file.FileSize = metadata.FileSize;
        file.CreatedAt = metadata.CreatedAt;
        file.ModifiedAt = metadata.ModifiedAt;
        file.LastIndexedAt = DateTime.UtcNow;
        file.IsMissing = false;
    }

    private static async Task MarkMissingAsync(AppDbContext context, IndexedFile file, string changeType, string? previousPath, string? currentPath)
    {
        if (!file.IsMissing)
        {
            file.IsMissing = true;
            AddHistory(context, file, changeType, file.ModifiedAt, null, previousPath, currentPath);
        }
        file.LastIndexedAt = DateTime.UtcNow;
        await Task.CompletedTask;
    }

    private static void AddHistory(AppDbContext context, IndexedFile file, string changeType, DateTime? previousModified, DateTime? currentModified, string? previousPath, string? currentPath) =>
        context.FileChangeHistories.Add(new FileChangeHistory
        {
            IndexedFileId = file.Id, DetectedAt = DateTime.UtcNow, ChangeType = changeType,
            PreviousModifiedAt = previousModified, CurrentModifiedAt = currentModified,
            PreviousPath = previousPath, CurrentPath = currentPath
        });
}

public sealed class FileQuery
{
    public string? SearchText { get; init; }
    public DateTime? ModifiedFromUtc { get; init; }
    public DateTime? ModifiedToExclusiveUtc { get; init; }
    public FileSortOrder SortOrder { get; init; } = FileSortOrder.ModifiedNewest;
}

public enum FileSortOrder { ModifiedNewest, ModifiedOldest, RegisteredNewest, Name, Extension }

public sealed class FileRegistrationResult
{
    public int AddedCount { get; set; }
    public int DuplicateCount { get; set; }
    public int MissingCount { get; set; }
}
