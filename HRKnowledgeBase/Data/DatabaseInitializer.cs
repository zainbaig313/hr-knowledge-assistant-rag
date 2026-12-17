using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        await db.Database.EnsureCreatedAsync(cancellationToken);

        // Enable WAL mode for better concurrent read/write behavior in SQLite
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
        await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=ON;", cancellationToken);

        // Create SQLite FTS5 virtual table for keyword search (company-scoped via UNINDEXED CompanyId)
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE VIRTUAL TABLE IF NOT EXISTS DocumentChunksFts USING fts5(
                ChunkId UNINDEXED,
                CompanyId UNINDEXED,
                Content
            );
            """,
            cancellationToken);

        logger.LogInformation("SQLite database and FTS5 index initialized.");
    }
}
