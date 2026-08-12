using ScreenSave.Data;
using ScreenSave.Models;
using ScreenSave.Plugins;
using Microsoft.EntityFrameworkCore;

namespace ScreenSave.Services;

public class SessionService(DatabaseInitializer databaseInitializer, FileLauncherService fileLauncherService, DocumentPluginService pluginService)
{
    public async Task<IReadOnlyList<WorkSession>> GetSessionsAsync(CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        return await context.WorkSessions.AsNoTracking()
            .Include(session => session.Files).ThenInclude(file => file.IndexedFile)
            .OrderByDescending(session => session.StartedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<WorkSession?> GetMostRecentAsync(CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        return await context.WorkSessions.AsNoTracking()
            .Include(session => session.Files).ThenInclude(file => file.IndexedFile)
            .OrderByDescending(session => session.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<WorkSession?> CreateAsync(string? name, IEnumerable<IndexedFile> files, CancellationToken cancellationToken = default)
    {
        var selectedFiles = files.ToList();
        if (selectedFiles.Count == 0) return null;
        var session = new WorkSession { Name = string.IsNullOrWhiteSpace(name) ? $"Session {DateTime.Now:g}" : name.Trim(), StartedAt = DateTime.UtcNow };
        for (var index = 0; index < selectedFiles.Count; index++)
            session.Files.Add(new SessionFile { IndexedFileId = selectedFiles[index].Id, ApplicationName = "GenericDocumentPlugin", RestoreOrder = index });
        await using var context = databaseInitializer.CreateContext();
        context.WorkSessions.Add(session);
        await context.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task RenameAsync(int sessionId, string name, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var session = await context.WorkSessions.FindAsync([sessionId], cancellationToken);
        if (session is null) return;
        session.Name = name.Trim();
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int sessionId, CancellationToken cancellationToken = default)
    {
        await using var context = databaseInitializer.CreateContext();
        var session = await context.WorkSessions.FindAsync([sessionId], cancellationToken);
        if (session is null) return;
        context.WorkSessions.Remove(session);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<SessionRestoreResult> RestoreAsync(WorkSession session, int delayMilliseconds, CancellationToken cancellationToken = default)
    {
        var result = new SessionRestoreResult();
        var sessionFiles = session.Files.OrderBy(file => file.RestoreOrder).ToList();
        foreach (var sessionFile in sessionFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(sessionFile.IndexedFile.FullPath))
            {
                await fileLauncherService.OpenAsync(sessionFile.IndexedFile, cancellationToken);
                result.MissingCount++;
            }
            else if (await pluginService.RestoreDocumentAsync(new DetectedDocument { FullPath = sessionFile.IndexedFile.FullPath, ApplicationName = sessionFile.ApplicationName ?? "GenericDocumentPlugin" }, cancellationToken))
                result.SuccessCount++;
            else result.FailedCount++;
            if (delayMilliseconds > 0 && sessionFile != sessionFiles[^1])
                await Task.Delay(delayMilliseconds, cancellationToken);
        }
        await new FileLogService().LogAsync("INFO", $"Session restore completed: success={result.SuccessCount}, missing={result.MissingCount}, failed={result.FailedCount}.");
        return result;
    }
}

public sealed class SessionRestoreResult
{
    public int SuccessCount { get; set; }
    public int MissingCount { get; set; }
    public int FailedCount { get; set; }
    public string Summary => $"Restored: {SuccessCount}; missing: {MissingCount}; failed: {FailedCount}.";
}
