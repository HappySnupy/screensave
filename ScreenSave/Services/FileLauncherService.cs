using System.Diagnostics;
using ScreenSave.Helpers;
using ScreenSave.Models;

namespace ScreenSave.Services;

public class FileLauncherService(FileIndexService fileIndexService)
{
    public async Task<FileLaunchResult> OpenAsync(IndexedFile file, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(file.FullPath))
        {
            await fileIndexService.MarkMissingAsync(file.Id, cancellationToken);
            await new FileLogService().LogAsync("WARN", "File launch skipped because the indexed file is missing.");
            return FileLaunchResult.Missing;
        }
        if (!FileLaunchSafety.IsAllowedDocument(file.FullPath))
        {
            await new FileLogService().LogAsync("WARN", "File launch blocked because its extension is not supported for document launching.");
            return FileLaunchResult.Blocked;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = file.FullPath, UseShellExecute = true });
            await new FileLogService().LogAsync("INFO", "File launched through its default Windows association.");
            return FileLaunchResult.Success;
        }
        catch (Exception exception)
        {
            await new FileLogService().LogAsync("ERROR", "File launch failed.", exception);
            return FileLaunchResult.Failed;
        }
    }

    public async Task<FileLaunchResult> OpenLocationAsync(IndexedFile file, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(file.FullPath))
        {
            await fileIndexService.MarkMissingAsync(file.Id, cancellationToken);
            await new FileLogService().LogAsync("WARN", "Open location skipped because the indexed file is missing.");
            return FileLaunchResult.Missing;
        }
        try
        {
            var startInfo = new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true };
            startInfo.ArgumentList.Add($"/select,{file.FullPath}");
            Process.Start(startInfo);
            await new FileLogService().LogAsync("INFO", "File location opened in Explorer.");
            return FileLaunchResult.Success;
        }
        catch (Exception exception)
        {
            await new FileLogService().LogAsync("ERROR", "Open file location failed.", exception);
            return FileLaunchResult.Failed;
        }
    }
}

public enum FileLaunchResult { Success, Missing, Blocked, Failed }
