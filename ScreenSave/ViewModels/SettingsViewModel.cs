using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSave.Helpers;
using ScreenSave.Models;
using ScreenSave.Services;

namespace ScreenSave.ViewModels;

public partial class SettingsViewModel(SettingsService settingsService, StartupRegistrationService startupRegistrationService, LocalizationService localizationService) : ObservableObject
{
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _closeToTray = true;
    [ObservableProperty] private bool _promptForRecentSession = true;
    [ObservableProperty] private int _restoreDelayMilliseconds = 400;
    [ObservableProperty] private bool _maskFilePathsInLogs = true;
    [ObservableProperty] private string _selectedLanguage = LocalizationService.English;
    [ObservableProperty] private string _customExtensions = string.Empty;
    public IReadOnlyList<LanguageOption> LanguageOptions { get; } =
    [new(LocalizationService.English, "English"), new(LocalizationService.Korean, "한국어")];
    public string DatabasePath => PathHelper.DatabasePath;

    public async Task LoadAsync()
    {
        var settings = await settingsService.LoadAsync();
        StartWithWindows = settings.StartWithWindows;
        CloseToTray = settings.CloseToTray;
        PromptForRecentSession = settings.PromptForRecentSession;
        RestoreDelayMilliseconds = settings.RestoreDelayMilliseconds;
        MaskFilePathsInLogs = settings.MaskFilePathsInLogs;
        FileLogService.ConfigurePathMasking(MaskFilePathsInLogs);
        SelectedLanguage = settings.Language;
        CustomExtensions = settings.CustomExtensions;
        localizationService.Apply(SelectedLanguage);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        startupRegistrationService.SetEnabled(StartWithWindows);
        await settingsService.SaveAsync(new AppSettings
        {
            StartWithWindows = StartWithWindows, CloseToTray = CloseToTray, PromptForRecentSession = PromptForRecentSession,
            RestoreDelayMilliseconds = Math.Max(0, RestoreDelayMilliseconds), MaskFilePathsInLogs = MaskFilePathsInLogs,
            Language = SelectedLanguage, CustomExtensions = CustomExtensions
        });
        FileLogService.ConfigurePathMasking(MaskFilePathsInLogs);
        localizationService.Apply(SelectedLanguage);
    }
}
