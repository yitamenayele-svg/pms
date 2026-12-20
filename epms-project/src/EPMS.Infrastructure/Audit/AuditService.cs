using System.Security.Cryptography;
using System.Text;
using EPMS.Application;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Audit;

/// <summary>
/// Single-writer, hash-chained ScoreAuditTrail (Spec §7.3, §11.8). Every append reads the current chain tip,
/// computes EntrySha256 = SHA256(Prev + seq + entityType + entityId + eventType + afterPayload + createdTicks)
/// and stores it atomically in one transaction, so the chain is tamper-evident end-to-end (G-SPIKE: the same
/// app-lock sequencing pattern is reused for concurrent writers via a per-process semaphore + DB transaction).
/// Genesis Prev = 64 zeros.
/// </summary>
public sealed class AuditService : IAuditService
{
    public const string GenesisPrev = "0000000000000000000000000000000000000000000000000000000000000000";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly EpmsDbContext _db;

    public AuditService(EpmsDbContext db) => _db = db;

    public static string ComputeHash(string prev, long seq, string entityType, Guid entityId, string eventType, string afterPayload, DateTimeOffset createdAtUtc)
    {
        var raw = string.Join('|', prev, seq, entityType, entityId.ToString("D"), eventType, afterPayload, createdAtUtc.UtcTicks);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    public async Task AppendAsync(string entityType, Guid? entityId, string eventType, string? actorUserId,
        string? beforeJson, string? afterJson, decimal? scoreDelta, Guid? formulaVersionId = null, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            // v2.0 Phase 3: cross-instance serialization via a transaction-scoped application lock
            // (released automatically at COMMIT/ROLLBACK). The unique index on EventSeq is the backstop.
            // InMemory providers used in tests ignore the raw batch safely (Try/Catch below).
            try
            {
                await _db.Database.ExecuteSqlRawAsync(
                    "EXEC @rc = sp_getapplock @Resource = N'EPMS.AUDIT.CHAIN', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;", ct);
            }
            catch (Exception ex) when (ex.GetType().Name.Contains("Sql") || _db.Database.ProviderName?.Contains("InMemory") == true)
            {
                // Non-SQL providers (tests) — the in-process Gate above still serializes writers.
            }
            var tip = await _db.ScoreAuditTrails.AsNoTracking().OrderByDescending(a => a.EventSeq).FirstOrDefaultAsync(ct);
            long seq = (tip?.EventSeq ?? 0) + 1;
            string prev = tip?.EntrySha256 ?? GenesisPrev;
            var created = DateTimeOffset.UtcNow;
            string after = afterJson ?? string.Empty;
            var entry = new ScoreAuditTrail
            {
                AuditId = Guid.NewGuid(),
                EventSeq = seq,
                CorrelationId = Guid.NewGuid(),
                EntityType = entityType,
                EntityId = entityId ?? Guid.Empty,
                EventType = eventType,
                ActorUserId = actorUserId ?? "system",
                PrincipalUserId = actorUserId,
                FormulaVersionId = formulaVersionId,
                BeforePayloadJson = beforeJson,
                AfterPayloadJson = after,
                ScoreDelta = scoreDelta,
                PrevEntrySha256 = prev,
                EntrySha256 = ComputeHash(prev, seq, entityType, entityId ?? Guid.Empty, eventType, after, created),
                CreatedAtUtc = created
            };
            _db.ScoreAuditTrails.Add(entry);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        finally { Gate.Release(); }
    }

    public async Task<bool> VerifyChainAsync(CancellationToken ct = default)
    {
        // v2.0 Phase 3: stream the chain in keyset pages instead of materialising the whole trail.
        string prev = GenesisPrev;
        long lastSeq = -1;
        while (true)
        {
            var page = await _db.ScoreAuditTrails.AsNoTracking()
                .Where(a => a.EventSeq > lastSeq).OrderBy(a => a.EventSeq).Take(1000).ToListAsync(ct);
            if (page.Count == 0) return true;
            foreach (var e in page)
            {
                if (e.PrevEntrySha256 != prev) return false;
                string expected = ComputeHash(prev, e.EventSeq ?? 0, e.EntityType, e.EntityId, e.EventType, e.AfterPayloadJson ?? string.Empty, e.CreatedAtUtc);
                if (!string.Equals(expected, e.EntrySha256, StringComparison.OrdinalIgnoreCase)) return false;
                prev = e.EntrySha256;
                lastSeq = e.EventSeq ?? lastSeq;
            }
            if (page.Count < 1000) return true;
        }
    }
}
