using System.Runtime.InteropServices;
using ScreenSave.Helpers;

namespace ScreenSave.Plugins;

public class AutoCadPlugin : IDocumentApplicationPlugin
{
    public string Name => "AutoCadPlugin";

    public bool IsAvailable() =>
        OperatingSystem.IsWindows() && Type.GetTypeFromProgID("AutoCAD.Application") is not null;

    public Task<bool> RestoreDocumentAsync(DetectedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(document.FullPath) || !FileLaunchSafety.IsAllowedDocument(document.FullPath))
            return Task.FromResult(false);

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = document.FullPath,
                UseShellExecute = true
            });
            return Task.FromResult(true);
        }
        catch (Exception)
        {
            return Task.FromResult(false);
        }
    }

    public Task<IReadOnlyList<DetectedDocument>> DetectOpenDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var detected = new List<DetectedDocument>();
        object? application = null;
        object? documents = null;

        try
        {
            var applicationType = Type.GetTypeFromProgID("AutoCAD.Application");
            if (applicationType is null) return Task.FromResult<IReadOnlyList<DetectedDocument>>(detected);

            var classId = applicationType.GUID;
            if (GetActiveObject(ref classId, IntPtr.Zero, out application) != 0 || application is null)
                return Task.FromResult<IReadOnlyList<DetectedDocument>>(detected);

            dynamic autoCad = application;
            documents = autoCad.Documents;
            dynamic autoCadDocuments = documents;
            var count = (int)autoCadDocuments.Count;

            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                object? document = null;
                try
                {
                    document = autoCadDocuments.Item(index);
                    dynamic autoCadDocument = document;
                    var fullPath = (string)autoCadDocument.FullName;
                    var extension = Path.GetExtension(fullPath);
                    if ((extension.Equals(".dwg", StringComparison.OrdinalIgnoreCase) || extension.Equals(".dxf", StringComparison.OrdinalIgnoreCase)) && File.Exists(fullPath))
                    {
                        detected.Add(new DetectedDocument
                        {
                            FullPath = fullPath,
                            ApplicationName = Name,
                            ProcessName = "acad"
                        });
                    }
                }
                finally
                {
                    ReleaseComObject(document);
                }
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
