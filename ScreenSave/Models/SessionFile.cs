namespace ScreenSave.Models;

public class SessionFile
{
    public int Id { get; set; }
    public int WorkSessionId { get; set; }
    public WorkSession WorkSession { get; set; } = null!;
    public int IndexedFileId { get; set; }
    public IndexedFile IndexedFile { get; set; } = null!;
    public string? ApplicationName { get; set; }
    public int RestoreOrder { get; set; }
}
