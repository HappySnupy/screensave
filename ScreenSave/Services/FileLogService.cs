using ScreenSave.Helpers;
using System.Text.RegularExpressions;

namespace ScreenSave.Services;

public class FileLogService
{
    private static readonly Regex FilePathPattern = new("(?:(?:[A-Za-z]:\\\\|\\\\\\\\)[^\\r\\n\\\"']+)", RegexOptions.Compiled);
    private static int _maskFilePaths = 1;

    public static void ConfigurePathMasking(bool enabled) => Volatile.Write(ref _maskFilePaths, enabled ? 1 : 0);

    public void Log(string level, string message, Exception? exception = null)
    {
        try
        {
            Directory.CreateDirectory(PathHelper.LogDirectory);
            var line = $"{DateTime.UtcNow:O} [{level}] {message}{(exception is null ? string.Empty : $" {exception}")}{Environment.NewLine}";
            if (Volatile.Read(ref _maskFilePaths) == 1) line = FilePathPattern.Replace(line, "<path>");
            File.AppendAllText(Path.Combine(PathHelper.LogDirectory, $"app-{DateTime.UtcNow:yyyyMMdd}.log"), line);
        }
        catch { }
    }

    public Task LogAsync(string level, string message, Exception? exception = null)
    {
        Log(level, message, exception);
        return Task.CompletedTask;
    }
}
