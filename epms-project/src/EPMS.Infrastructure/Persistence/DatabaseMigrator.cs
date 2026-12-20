using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EPMS.Infrastructure.Persistence;

/// <summary>
/// Versioned SQL migration runner (v2.0 Phase 3). Applies idempotent scripts from
/// database/migrations/*.sql in filename order, recording each in dbo.SchemaVersion.
/// Scripts must not contain GO separators (SqlClient batch rules) and must guard every
/// CREATE/ALTER so they are safe on both freshly ensuredcreated databases and legacy ones.
/// Production provisioning remains database/schema.sql; this runner upgrades existing installs.
/// </summary>
public static class DatabaseMigrator
{
    public static async Task ApplyAsync(EpmsDbContext db, string? migrationsPath, ILogger? logger = null, CancellationToken ct = default)
    {
        var path = ResolvePath(migrationsPath);
        if (path is null)
        {
            logger?.LogInformation("No migrations folder found; skipping schema migrations.");
            return;
        }

        await db.Database.ExecuteSqlRawAsync(
            "IF OBJECT_ID(N'dbo.SchemaVersion', N'U') IS NULL CREATE TABLE dbo.SchemaVersion (Version NVARCHAR(200) NOT NULL PRIMARY KEY, AppliedAtUtc DATETIMEOFFSET NOT NULL);", ct);

        var files = Directory.GetFiles(path, "*.sql").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToList();
        foreach (var file in files)
        {
            string version = Path.GetFileName(file);
            int applied = await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM dbo.SchemaVersion WHERE Version = {0}", version).FirstOrDefaultAsync(ct);
            if (applied > 0) continue;

            string sql = await File.ReadAllTextAsync(file, ct);
            logger?.LogInformation("Applying schema migration {Version}", version);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync(sql, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO dbo.SchemaVersion (Version, AppliedAtUtc) VALUES ({0}, SYSUTCDATETIMEOFFSET())", ct, version);
            await tx.CommitAsync(ct);
        }
    }

    private static string? ResolvePath(string? configured)
    {
        var candidates = new List<string?>();
        if (!string.IsNullOrWhiteSpace(configured)) candidates.Add(configured);
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "database", "migrations"));
        // Walk up from the app base looking for the repo layout (…/EPMS_BSC_System/database/migrations),
        // which is how the app runs in development (bin output is nested under the project).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "database", "migrations"));
            candidates.Add(Path.Combine(dir.FullName, "..", "..", "..", "..", "database", "migrations"));
            dir = dir.Parent;
        }
        foreach (var c in candidates)
        {
            if (c is null) continue;
            string full = Path.GetFullPath(c);
            if (Directory.Exists(full)) return full;
        }
        return null;
    }
}
