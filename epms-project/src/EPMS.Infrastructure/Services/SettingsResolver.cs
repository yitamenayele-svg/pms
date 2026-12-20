using System.Globalization;
using EPMS.Application.Settings;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Infrastructure-side settings access for background jobs and domain services that cannot
/// reference EPMS.Web (v2.0 Phase 0 #6: every catalog key genuinely consumed). Reads the same
/// SystemPolicy rows as EPMS.Web.Services.SettingsService and falls back to catalog defaults.
/// Secret channel settings (Notify.*, Integrations.*.BearerToken) are read via <see cref="GetPolicyRawAsync"/>.
/// </summary>
public sealed class SettingsResolver(EpmsDbContext db)
{
    private static string? Unquote(string? v)
    {
        if (v is null) return null;
        v = v.Trim();
        return v.Length >= 2 && v[0] == '"' && v[^1] == '"' ? v[1..^1] : v;
    }

    /// <summary>Raw SystemPolicy value by exact storage key (includes Notify.*/Integrations.* secrets), unquoted.</summary>
    public async Task<string?> GetPolicyRawAsync(string storageKey, CancellationToken ct = default)
    {
        var row = await db.SystemPolicies.AsNoTracking().Where(p => p.PolicyKey == storageKey).Select(p => p.PolicyValueJson).FirstOrDefaultAsync(ct);
        return Unquote(row);
    }

    /// <summary>Effective catalog value: persisted Organization/Global row, else catalog default.</summary>
    public async Task<string> GetAsync(string key, CancellationToken ct = default)
    {
        var persisted = await GetPolicyRawAsync(key, ct);
        return string.IsNullOrWhiteSpace(persisted) ? SettingsCatalog.DefaultFor(key) : persisted;
    }

    public async Task<bool> GetBoolAsync(string key, CancellationToken ct = default)
        => bool.TryParse(await GetAsync(key, ct), out var b) && b;

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct = default)
        => int.TryParse(await GetAsync(key, ct), out var i) ? i : fallback;

    public async Task<decimal> GetDecimalAsync(string key, decimal fallback, CancellationToken ct = default)
        => decimal.TryParse(await GetAsync(key, ct), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : fallback;
}
