namespace ScreenSave.Models;

public class FileChangeHistory
{
    public int Id { get; set; }
    public int IndexedFileId { get; set; }
    public IndexedFile IndexedFile { get; set; } = null!;
    public DateTime DetectedAt { get; set; }
    public DateTime? PreviousModifiedAt { get; set; }
    public DateTime? CurrentModifiedAt { get; set; }
    public string? PreviousPath { get; set; }
    public string? CurrentPath { get; set; }
    public string ChangeType { get; set; } = string.Empty;
}
