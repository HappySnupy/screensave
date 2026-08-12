using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSave.Services;

namespace ScreenSave.ViewModels;

public partial class ScreenSaveSelectionViewModel : ObservableObject
{
    public ObservableCollection<OpenDocumentCandidate> Candidates { get; }
    public IReadOnlyList<string> Extensions { get; }

    [ObservableProperty] private string? _selectedExtension;

    public ScreenSaveSelectionViewModel(IEnumerable<OpenDocumentCandidate> candidates)
    {
        Candidates = new ObservableCollection<OpenDocumentCandidate>(candidates);
        Extensions = Candidates.Select(candidate => candidate.File.Extension).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(extension => extension).ToList();
        SelectedExtension = Extensions.FirstOrDefault();
    }

    [RelayCommand]
    private void SelectAll() => SetSelection(Candidates, true);

    [RelayCommand]
    private void ClearSelection() => SetSelection(Candidates, false);

    [RelayCommand]
    private void SelectExtension()
    {
        if (string.IsNullOrWhiteSpace(SelectedExtension)) return;
        SetSelection(Candidates.Where(candidate => string.Equals(candidate.File.Extension, SelectedExtension, StringComparison.OrdinalIgnoreCase)), true);
    }

    private static void SetSelection(IEnumerable<OpenDocumentCandidate> candidates, bool value)
    {
        foreach (var candidate in candidates) candidate.IsSelected = value;
    }
}
