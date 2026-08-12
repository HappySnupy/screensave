using ScreenSave.Plugins;

namespace ScreenSave.Services;

public class DocumentPluginService(IEnumerable<IDocumentApplicationPlugin> plugins)
{
    private readonly IReadOnlyList<IDocumentApplicationPlugin> _plugins = plugins.Where(plugin => plugin.IsAvailable()).ToList();

    public IReadOnlyList<string> AvailablePluginNames => _plugins.Select(plugin => plugin.Name).ToList();

    public async Task<IReadOnlyList<DetectedDocument>> DetectOpenDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var detectedDocuments = new List<DetectedDocument>();
        foreach (var plugin in _plugins)
            detectedDocuments.AddRange(await plugin.DetectOpenDocumentsAsync(cancellationToken));
        return detectedDocuments;
    }

    public async Task<bool> RestoreDocumentAsync(DetectedDocument document, CancellationToken cancellationToken = default)
    {
        var plugin = _plugins.FirstOrDefault(item => item.Name == document.ApplicationName) ?? _plugins.OfType<GenericDocumentPlugin>().FirstOrDefault();
        return plugin is not null && await plugin.RestoreDocumentAsync(document, cancellationToken);
    }
}
