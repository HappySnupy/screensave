namespace ScreenSave.Plugins;

public interface IDocumentApplicationPlugin
{
    string Name { get; }
    bool IsAvailable();
    Task<IReadOnlyList<DetectedDocument>> DetectOpenDocumentsAsync(CancellationToken cancellationToken = default);
    Task<bool> RestoreDocumentAsync(DetectedDocument document, CancellationToken cancellationToken = default);
}

public class DetectedDocument
{
    public string FullPath { get; set; } = string.Empty;
    public string ApplicationName { get; set; } = string.Empty;
    public string? ProcessName { get; set; }
}
