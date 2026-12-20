using EPMS.Application;
using EPMS.Application.Settings;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace EPMS.Web.Services;

/// <summary>
/// Centralized, DB-backed settings service (Master §2.14): strongly-typed access via
/// <see cref="SettingsCatalog"/>, scope-precedence resolution (§2.13), 60-second memory cache
/// with invalidation on write, versioned SystemPolicy rows and hash-chained audit on every change.
/// Storage keys: "{Key}" (Organization/Global), "Plan:{cycleId}:{Key}", "Period:{periodId}:{Key}",
/// "User:{userId}:{Key}" — plan/period overrides never touch global values.
/// </summary>
public sealed class SettingsService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly IMemoryCache _cache;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public SettingsService(EpmsDbContext db, IAuditService audit, IMemoryCache cache) { _db = db; _audit = audit; _cache = cache; }

    public static string StorageKey(SettingScope scope, string? scopeId, string key) => scope switch
    {
        SettingScope.Plan => $"Plan:{scopeId}:{key}",
        SettingScope.Period => $"Period:{scopeId}:{key}",
        SettingScope.User => $"User:{scopeId}:{key}",
        _ => key
    };

    private static string CacheKey(string storageKey) => "settings:" + storageKey;

    private static string? Unquote(string? v)
    {
        if (v is null) return null;
        v = v.Trim();
        return v.Length >= 2 && v[0] == '"' && v[^1] == '"' ? v[1..^1] : v;
    }

    /// <summary>Raw persisted value at one exact scope (null when unset). Cached.</summary>
    public async Task<string?> GetRawAsync(string key, SettingScope scope = SettingScope.Organization, string? scopeId = null)
    {
        var storageKey = StorageKey(scope, scopeId, key);
        if (_cache.TryGetValue(CacheKey(storageKey), out string? cached)) return cached;
        var row = await _db.SystemPolicies.AsNoTracking().Where(p => p.PolicyKey == storageKey).Select(p => p.PolicyValueJson).FirstOrDefaultAsync();
        var value = Unquote(row);
        _cache.Set(CacheKey(storageKey), value, CacheTtl);
        return value;
    }

    /// <summary>Effective value with §2.13 precedence User > Period > Plan > Organization > Global > default.</summary>
    public async Task<string> GetEffectiveAsync(string key, string? userId = null, Guid? cycleId = null, Guid? periodId = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["User"] = userId is null ? null : await GetRawAsync(key, SettingScope.User, userId),
            ["Period"] = periodId is Guid pid ? await GetRawAsync(key, SettingScope.Period, pid.ToString()) : null,
            ["Plan"] = cycleId is Guid cid ? await GetRawAsync(key, SettingScope.Plan, cid.ToString()) : null,
            ["Organization"] = await GetRawAsync(key, SettingScope.Organization),
            ["Global"] = await GetRawAsync(key, SettingScope.Global)
        };
        return SettingsCatalog.Resolve(key, values);
    }

    public async Task<bool> GetBoolAsync(string key, string? userId = null, Guid? cycleId = null)
        => bool.TryParse(await GetEffectiveAsync(key, userId, cycleId), out var b) && b;

    public async Task<int> GetIntAsync(string key, int fallback, string? userId = null, Guid? cycleId = null)
        => int.TryParse(await GetEffectiveAsync(key, userId, cycleId), out var i) ? i : fallback;

    /// <summary>Validate → upsert (VersionNo++) → invalidate cache → audit. Returns field errors (empty = saved).</summary>
    public async Task<IReadOnlyList<string>> SetAsync(string key, string rawValue, SettingScope scope, string? scopeId, string? actorUserId)
    {
        var errors = SettingsCatalog.Validate(key, rawValue);
        if (errors.Count > 0) return errors;
        var storageKey = StorageKey(scope, scopeId, key);
        var def = SettingsCatalog.Find(key)!;
        var row = await _db.SystemPolicies.FirstOrDefaultAsync(p => p.PolicyKey == storageKey);
        string? before = row?.PolicyValueJson;
        if (row is null)
        {
            row = new SystemPolicy
            {
                PolicyKey = storageKey, PolicyValueJson = rawValue,
                ValueType = def.Type == SettingValueType.Boolean ? "BOOLEAN" : def.Type is SettingValueType.Integer or SettingValueType.Decimal ? "NUMBER" : "TEXT",
                VersionNo = 1, ModifiedBy = actorUserId, ModifiedAtUtc = DateTimeOffset.UtcNow
            };
            _db.SystemPolicies.Add(row);
        }
        else
        {
            row.PolicyValueJson = rawValue;
            row.VersionNo += 1;
            row.ModifiedBy = actorUserId;
            row.ModifiedAtUtc = DateTimeOffset.UtcNow;
        }
        await _db.SaveChangesAsync();
        _cache.Remove(CacheKey(storageKey));
        await _audit.AppendAsync("SystemPolicy", null, $"SETTING_SET:{storageKey}", actorUserId, before, rawValue, null);
        return Array.Empty<string>();
    }

    /// <summary>Delete the persisted override so the catalog default applies again (reset-to-default, §2.2). Critical/sensitive keys still resettable by admins, but the change is audited.</summary>
    public async Task ResetAsync(string key, SettingScope scope, string? scopeId, string? actorUserId)
    {
        var storageKey = StorageKey(scope, scopeId, key);
        var row = await _db.SystemPolicies.FirstOrDefaultAsync(p => p.PolicyKey == storageKey);
        if (row is not null)
        {
            string before = row.PolicyValueJson;
            _db.SystemPolicies.Remove(row);
            await _db.SaveChangesAsync();
            _cache.Remove(CacheKey(storageKey));
            await _audit.AppendAsync("SystemPolicy", null, $"SETTING_RESET:{storageKey}", actorUserId, before, SettingsCatalog.DefaultFor(key), null);
        }
    }
}
