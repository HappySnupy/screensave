using System.Collections.Concurrent;

namespace ScreenSave.Services;

public class FileWatchService(FileIndexService fileIndexService) : IDisposable
{
    private const int MaximumWatchers = 64;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pendingEvents = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _recheckTimer;
    private bool _disposed;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        await StopAsync();
        var directories = await fileIndexService.GetIndexedDirectoriesAsync(cancellationToken);
        foreach (var directory in directories.Where(Directory.Exists).Take(MaximumWatchers))
        {
            var watcher = new FileSystemWatcher(directory)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            watcher.Changed += (_, args) => QueueEvent(args.FullPath, "Changed");
            watcher.Created += (_, args) => QueueEvent(args.FullPath, "Created");
            watcher.Deleted += (_, args) => QueueEvent(args.FullPath, "Deleted");
            watcher.Renamed += (_, args) => QueueRename(args.OldFullPath, args.FullPath);
            _watchers.Add(watcher);
        }
        _recheckTimer = new Timer(_ => _ = RecheckAsync(), null, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));
    }

    public async Task StopAsync()
    {
        foreach (var watcher in _watchers) watcher.Dispose();
        _watchers.Clear();
        _recheckTimer?.Dispose();
        _recheckTimer = null;
        foreach (var item in _pendingEvents) item.Value.Cancel();
        _pendingEvents.Clear();
        await Task.CompletedTask;
    }

    private void QueueEvent(string fullPath, string changeType) => Queue(fullPath, cancellationToken => fileIndexService.ProcessFileEventAsync(fullPath, changeType, cancellationToken));

    private void QueueRename(string oldPath, string newPath) => Queue($"{oldPath}|{newPath}", cancellationToken => fileIndexService.ProcessRenameAsync(oldPath, newPath, cancellationToken));

    private void Queue(string key, Func<CancellationToken, Task> action)
    {
        if (_disposed) return;
        var cancellation = new CancellationTokenSource();
        if (_pendingEvents.TryGetValue(key, out var previous)) previous.Cancel();
        _pendingEvents[key] = cancellation;
        _ = ProcessAfterDelayAsync(key, action, cancellation);
    }

    private async Task ProcessAfterDelayAsync(string key, Func<CancellationToken, Task> action, CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(600, cancellation.Token);
            await action(cancellation.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { await new FileLogService().LogAsync("ERROR", "File watcher event processing failed.", exception); }
        finally
        {
            _pendingEvents.TryRemove(new KeyValuePair<string, CancellationTokenSource>(key, cancellation));
            cancellation.Dispose();
        }
    }

    private async Task RecheckAsync()
    {
        if (_disposed) return;
        try { await fileIndexService.ReindexAllAsync(); }
        catch (Exception exception) { await new FileLogService().LogAsync("ERROR", "Periodic file recheck failed.", exception); }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FileWatchService));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopAsync().GetAwaiter().GetResult();
    }
}
