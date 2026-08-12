using System.Text.Json;
using ScreenSave.Helpers;
using ScreenSave.Models;

namespace ScreenSave.Services;

public class SettingsService
{
    public AppSettings Current { get; private set; } = new();

    public async Task<AppSettings> LoadAsync()
    {
        try
        {
            if (!File.Exists(PathHelper.SettingsPath)) return Current = new AppSettings();
            await using var stream = File.OpenRead(PathHelper.SettingsPath);
            return Current = await JsonSerializer.DeserializeAsync<AppSettings>(stream) ?? new AppSettings();
        }
        catch (Exception) { return Current = new AppSettings(); }
    }

    public async Task SaveAsync(AppSettings settings)
    {
        Directory.CreateDirectory(PathHelper.ApplicationDataDirectory);
        var temporaryPath = $"{PathHelper.SettingsPath}.{Guid.NewGuid():N}.tmp";
        await using (var stream = File.Create(temporaryPath))
            await JsonSerializer.SerializeAsync(stream, settings, new JsonSerializerOptions { WriteIndented = true });
        File.Move(temporaryPath, PathHelper.SettingsPath, overwrite: true);
        Current = settings;
    }
}
