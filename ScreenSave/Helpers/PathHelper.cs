namespace ScreenSave.Helpers;

public static class PathHelper
{
    public static string ApplicationDataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenSave");
    public static string DatabasePath => Path.Combine(ApplicationDataDirectory, "screen-save.db");
    public static string SettingsPath => Path.Combine(ApplicationDataDirectory, "settings.json");
    public static string LogDirectory => Path.Combine(ApplicationDataDirectory, "Logs");
}
