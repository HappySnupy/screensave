using System.Diagnostics;
using System.Text.RegularExpressions;
using ScreenSave.Helpers;
using ScreenSave.Models;
using ScreenSave.Services;

namespace ScreenSave.Plugins;

public class GenericDocumentPlugin(FileIndexService fileIndexService) : IDocumentApplicationPlugin
{
    private static readonly Regex HancomDocumentTitlePattern = new(
        @"(?<name>[^\\/:*?\""<>|]+?\.(?:hwp|hwpx))\s*\[(?<directory>[^\]]+)\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public string Name => "GenericDocumentPlugin";
    public bool IsAvailable() => OperatingSystem.IsWindows();
    public async Task<IReadOnlyList<DetectedDocument>> DetectOpenDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var indexedFiles = await fileIndexService.GetAllAsync(cancellationToken: cancellationToken);
        var detected = new List<DetectedDocument>();
        var openWindowTitles = new List<(string Title, string ProcessName)>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var title = process.MainWindowTitle;
                if (string.IsNullOrWhiteSpace(title)) continue;
                openWindowTitles.Add((title, process.ProcessName));
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); }
        }
        foreach (var file in indexedFiles)
        {
            var nameWithoutExtension = Path.GetFileNameWithoutExtension(file.FileName);
            var matchingWindow = openWindowTitles.FirstOrDefault(window => !string.IsNullOrWhiteSpace(nameWithoutExtension) && window.Title.Contains(nameWithoutExtension, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(matchingWindow.Title))
                detected.Add(new DetectedDocument { FullPath = file.FullPath, ApplicationName = Name, ProcessName = matchingWindow.ProcessName });
            else if (IsOpenDocumentLockPresent(file))
                detected.Add(new DetectedDocument { FullPath = file.FullPath, ApplicationName = Name, ProcessName = "LockFile" });
        }
        foreach (var window in openWindowTitles)
        {
            var match = HancomDocumentTitlePattern.Match(window.Title);
            if (!match.Success) continue;
            var fullPath = Path.Combine(match.Groups["directory"].Value.Trim(), match.Groups["name"].Value.Trim());
            if (File.Exists(fullPath))
                detected.Add(new DetectedDocument { FullPath = fullPath, ApplicationName = "HancomOffice", ProcessName = window.ProcessName });
        }
        return detected.DistinctBy(document => document.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsOpenDocumentLockPresent(IndexedFile file)
    {
        var directory = Path.GetDirectoryName(file.FullPath);
        if (string.IsNullOrWhiteSpace(directory)) return false;
        var lockFileNames = new[] { $"~${file.FileName}", $".~lock.{file.FileName}#" };
        return lockFileNames.Any(lockFileName => File.Exists(Path.Combine(directory, lockFileName)));
    }
    public Task<bool> RestoreDocumentAsync(DetectedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(document.FullPath) || !FileLaunchSafety.IsAllowedDocument(document.FullPath)) return Task.FromResult(false);
        try
        {
            Process.Start(new ProcessStartInfo { FileName = document.FullPath, UseShellExecute = true });
            return Task.FromResult(true);
        }
        catch (Exception)
        {
            return Task.FromResult(false);
        }
    }
}
