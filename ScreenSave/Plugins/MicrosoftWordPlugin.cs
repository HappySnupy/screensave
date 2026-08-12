using System.Runtime.InteropServices;
using ScreenSave.Helpers;

namespace ScreenSave.Plugins;

public class MicrosoftWordPlugin : IDocumentApplicationPlugin
{
    public string Name => "MicrosoftWordPlugin";

    public bool IsAvailable() => OperatingSystem.IsWindows() && Type.GetTypeFromProgID("Word.Application") is not null;

    public Task<bool> RestoreDocumentAsync(DetectedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(document.FullPath) || !FileLaunchSafety.IsAllowedDocument(document.FullPath)) return Task.FromResult(false);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = document.FullPath, UseShellExecute = true });
            return Task.FromResult(true);
        }
        catch (Exception) { return Task.FromResult(false); }
    }

    public Task<IReadOnlyList<DetectedDocument>> DetectOpenDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var detected = new List<DetectedDocument>();
        object? application = null;
        object? documents = null;
        try
        {
            var applicationType = Type.GetTypeFromProgID("Word.Application");
            if (applicationType is null) return Task.FromResult<IReadOnlyList<DetectedDocument>>(detected);
            var classId = applicationType.GUID;
            if (GetActiveObject(ref classId, IntPtr.Zero, out application) != 0 || application is null)
                return Task.FromResult<IReadOnlyList<DetectedDocument>>(detected);
            dynamic word = application;
            documents = word.Documents;
            dynamic wordDocuments = documents;
            var count = (int)wordDocuments.Count;
            for (var index = 1; index <= count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                object? document = null;
                try
                {
                    document = wordDocuments[index];
                    dynamic wordDocument = document;
                    var fullPath = (string)wordDocument.FullName;
                    if (Path.GetExtension(fullPath).Equals(".docx", StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
                        detected.Add(new DetectedDocument { FullPath = fullPath, ApplicationName = Name, ProcessName = "WINWORD" });
                }
                finally { ReleaseComObject(document); }
            }
        }
        catch (COMException) { }
        catch (InvalidCastException) { }
        finally
        {
            ReleaseComObject(documents);
            ReleaseComObject(application);
        }
        return Task.FromResult<IReadOnlyList<DetectedDocument>>(detected);
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value)) Marshal.FinalReleaseComObject(value);
    }

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid rclsid, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object? ppunk);
}
