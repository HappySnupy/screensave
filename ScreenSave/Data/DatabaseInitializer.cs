using ScreenSave.Helpers;
using ScreenSave.Services;
using Microsoft.EntityFrameworkCore;

namespace ScreenSave.Data;

public class DatabaseInitializer
{
    private readonly DbContextOptions<AppDbContext> _options;
    public DatabaseInitializer()
    {
        Directory.CreateDirectory(PathHelper.ApplicationDataDirectory);
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={PathHelper.DatabasePath}").Options;
    }
    public AppDbContext CreateContext() => new(_options);
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync(cancellationToken);
        await new FileLogService().LogAsync("INFO", "Database initialized.");
    }
}
