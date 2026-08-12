namespace ScreenSave.Helpers;

public static class FileLaunchSafety
{
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bat", ".cmd", ".com", ".dll", ".exe", ".hta", ".jar", ".js", ".jse", ".lnk", ".mht",
        ".msi", ".msp", ".pif", ".ps1", ".ps1xml", ".ps2", ".psd1", ".psm1", ".reg", ".scr",
        ".url", ".vbe", ".vbs", ".wsf", ".wsh"
    };

    public static bool IsAllowedDocument(string fullPath) =>
        !BlockedExtensions.Contains(Path.GetExtension(fullPath));
}
