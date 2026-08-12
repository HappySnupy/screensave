namespace ScreenSave.Models;

public class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool PromptForRecentSession { get; set; } = true;
    public int RestoreDelayMilliseconds { get; set; } = 400;
    public bool MaskFilePathsInLogs { get; set; } = true;
    public string Language { get; set; } = "en-US";
    public string CustomExtensions { get; set; } = string.Empty;
}
