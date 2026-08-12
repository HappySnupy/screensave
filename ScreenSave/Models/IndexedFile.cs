using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScreenSave.Models;

public partial class IndexedFile : ObservableObject
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }
    public DateTime RegisteredAt { get; set; }
    public DateTime LastIndexedAt { get; set; }
    public bool IsMissing { get; set; }
    public bool Exists => !IsMissing;
    [NotMapped]
    public bool IsSelectedForSession { get; set; }
    [property: NotMapped]
    [ObservableProperty]
    private bool _isSelectedForFavorite;
    public bool IsFavorite { get; set; }
    public string? Tags { get; set; }
    public ICollection<SessionFile> SessionFiles { get; set; } = new List<SessionFile>();
    public ICollection<FileChangeHistory> ChangeHistory { get; set; } = new List<FileChangeHistory>();
}
