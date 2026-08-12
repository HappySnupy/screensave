namespace ScreenSave.Models;

public class WorkSession
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? Name { get; set; }
    public ICollection<SessionFile> Files { get; set; } = new List<SessionFile>();
}
