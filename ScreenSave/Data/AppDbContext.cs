using ScreenSave.Models;
using Microsoft.EntityFrameworkCore;

namespace ScreenSave.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<IndexedFile> IndexedFiles => Set<IndexedFile>();
    public DbSet<WorkSession> WorkSessions => Set<WorkSession>();
    public DbSet<SessionFile> SessionFiles => Set<SessionFile>();
    public DbSet<FileChangeHistory> FileChangeHistories => Set<FileChangeHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IndexedFile>().HasIndex(file => file.FullPath).IsUnique();
        modelBuilder.Entity<IndexedFile>().Property(file => file.FullPath).IsRequired();
        modelBuilder.Entity<IndexedFile>().Ignore(file => file.IsSelectedForSession);
        modelBuilder.Entity<IndexedFile>().Ignore(file => file.IsSelectedForFavorite);
        modelBuilder.Entity<SessionFile>().HasOne(file => file.WorkSession).WithMany(session => session.Files).HasForeignKey(file => file.WorkSessionId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SessionFile>().HasOne(file => file.IndexedFile).WithMany(indexedFile => indexedFile.SessionFiles).HasForeignKey(file => file.IndexedFileId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<FileChangeHistory>().HasOne(history => history.IndexedFile).WithMany(indexedFile => indexedFile.ChangeHistory).HasForeignKey(history => history.IndexedFileId).OnDelete(DeleteBehavior.Cascade);
    }
}
