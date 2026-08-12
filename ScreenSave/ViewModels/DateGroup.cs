using ScreenSave.Models;

namespace ScreenSave.ViewModels;

public sealed class DateGroup(DateTime date, IEnumerable<IndexedFile> files)
{
    public string Title => date.ToLocalTime().ToString("yyyy-MM-dd");
    public IReadOnlyList<IndexedFile> Files { get; } = files.ToList();
}
