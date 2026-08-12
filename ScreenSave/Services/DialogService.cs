using Microsoft.Win32;
using ScreenSave.ViewModels;
using ScreenSave.Views;

namespace ScreenSave.Services;

public class DialogService(SettingsService settingsService)
{
    private const string DefaultExtensions = "*.hwp;*.hwpx;*.docx;*.xlsx;*.pptx;*.pdf;*.dwg;*.dxf;*.txt";

    public IReadOnlyList<string> SelectFiles()
    {
        var customExtensions = NormalizeExtensions(settingsService.Current.CustomExtensions);
        var filter = string.IsNullOrEmpty(customExtensions)
            ? $"Supported documents|{DefaultExtensions}|All files|*.*"
            : $"Supported documents|{DefaultExtensions}|Custom extensions|{customExtensions}|All files|*.*";
        var dialog = new OpenFileDialog { Multiselect = true, Title = "Select documents to register", Filter = filter };
        return dialog.ShowDialog() == true ? dialog.FileNames : [];
    }

    public bool SelectScreenSaveDocuments(ScreenSaveSelectionViewModel viewModel)
    {
        var window = new ScreenSaveSelectionWindow { Owner = System.Windows.Application.Current.MainWindow, DataContext = viewModel };
        return window.ShowDialog() == true;
    }

    private static string NormalizeExtensions(string extensions)
    {
        return string.Join(';', extensions.Split([';', ',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(extension => extension.Trim().TrimStart('*').TrimStart('.'))
            .Where(extension => extension.Length > 0 && extension.All(character => char.IsLetterOrDigit(character)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(extension => $"*.{extension}"));
    }

    public void ShowInformation(string message, string title = "ScreenSave") =>
        System.Windows.MessageBox.Show(message, title, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);

    public bool Confirm(string message, string title = "ScreenSave") =>
        System.Windows.MessageBox.Show(message, title, System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question) == System.Windows.MessageBoxResult.Yes;

    public RecentSessionChoice AskAboutRecentSession(string sessionName)
    {
        var result = System.Windows.MessageBox.Show($"Restore the most recent session ('{sessionName}') now?\nYes: restore now\nNo: later\nCancel: do not restore this time", "Recent session", System.Windows.MessageBoxButton.YesNoCancel, System.Windows.MessageBoxImage.Question);
        return result switch { System.Windows.MessageBoxResult.Yes => RecentSessionChoice.RestoreNow, System.Windows.MessageBoxResult.No => RecentSessionChoice.RestoreLater, _ => RecentSessionChoice.Skip };
    }
}

public enum RecentSessionChoice { RestoreNow, RestoreLater, Skip }
