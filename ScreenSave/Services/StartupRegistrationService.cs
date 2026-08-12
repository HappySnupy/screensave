using Microsoft.Win32;
using System.Reflection;

namespace ScreenSave.Services;

public class StartupRegistrationService
{
    private const string RegistryPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string ValueName = "ScreenSave";

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: true) ?? Registry.CurrentUser.CreateSubKey(RegistryPath, writable: true);
        if (enabled) key.SetValue(ValueName, GetStartupCommand());
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string GetStartupCommand()
    {
        var executablePath = Environment.ProcessPath ?? throw new InvalidOperationException("Unable to determine the application executable path.");
        if (!Path.GetFileName(executablePath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            return $"\"{executablePath}\"";

        var assemblyPath = Assembly.GetEntryAssembly()?.Location ?? throw new InvalidOperationException("Unable to determine the application assembly path.");
        return $"\"{executablePath}\" \"{assemblyPath}\"";
    }
}
