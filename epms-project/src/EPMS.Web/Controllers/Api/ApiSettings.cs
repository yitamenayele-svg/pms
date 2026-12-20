using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Application.Settings;
using EPMS.Infrastructure.Persistence;
using EPMS.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// General Settings &amp; System Configuration Center APIs (Master §2): categorized catalog,
/// scope-aware effective values (§2.13), validated saves, reset-to-default, change history,
/// import/export. Saves restricted to SystemAdmin; sensitive (§2.9) values are masked for others.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/settings")]
public sealed class ApiSettingsController : ControllerBase
{
    private readonly SettingsService _settings;
    private readonly EpmsDbContext _db;
    private readonly ICurrentUser _user;
    public ApiSettingsController(SettingsService settings, EpmsDbContext db, ICurrentUser user) { _settings = settings; _db = db; _user = user; }

    private bool IsAdmin => _user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase);

    private IActionResult AdminOnly()
        => IsAdmin ? null! : StatusCode(403, new { error = "ERR_FORBIDDEN", details = "Only SystemAdmin may change settings." });

    [HttpGet]
    public async Task<IActionResult> GetSettings(Guid? cycleId, Guid? periodId)
    {
        var sections = new List<object>();
        foreach (var section in SettingsCatalog.Sections)
        {
            var items = new List<object>();
            foreach (var def in SettingsCatalog.All.Where(s => s.Section == section))
            {
                var effective = await _settings.GetEffectiveAsync(def.Key, _user.UserId, cycleId, periodId);
                string stored = def.IsSensitive && !IsAdmin ? "***" : effective;
                items.Add(new
                {
                    def.Key, def.Label, def.Description, Type = def.Type.ToString(), Scope = def.Scope.ToString(),
                    def.DefaultValue, def.Min, def.Max, def.Options, def.IsSensitive, def.RestartRequired,
                    value = stored, isDefault = string.Equals(effective, def.DefaultValue, StringComparison.Ordinal),
                    masked = def.IsSensitive && !IsAdmin
                });
            }
            sections.Add(new { name = section, settings = items });
        }
        return Ok(new
        {
            sections,
            precedence = new[] { "User", "Period", "Plan", "Organization", "Global", "Catalog default" },
            planOverridesActive = cycleId is not null,
            canEdit = IsAdmin
        });
    }

    public sealed class SetSettingRequest { public string Value { get; set; } = ""; public string Scope { get; set; } = "Organization"; public string? ScopeId { get; set; } }

    private (SettingScope Scope, string? ScopeId, string? Error) ParseScope(SetSettingRequest req)
    {
        if (!Enum.TryParse<SettingScope>(req.Scope, true, out var scope)) return (default, null, $"Unknown scope '{req.Scope}'.");
        if (scope is SettingScope.Plan or SettingScope.Period or SettingScope.User && string.IsNullOrWhiteSpace(req.ScopeId))
            return (scope, null, $"{scope} scope requires ScopeId (cycle/period/user GUID).");
        return (scope, req.ScopeId, null);
    }

    [HttpPut("{key}")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> SetSetting(string key, SetSettingRequest req)
    {
        if (AdminOnly() is { } deny) return deny;
        if (SettingsCatalog.Find(key) is null) return BadRequest(new { error = "ERR_UNKNOWN_SETTING", details = $"Unknown setting '{key}'." });
        var (scope, scopeId, parseError) = ParseScope(req);
        if (parseError is not null) return BadRequest(new { error = "ERR_SETTING_SCOPE", details = parseError });
        var errors = await _settings.SetAsync(key, req.Value ?? "", scope, scopeId, _user.UserId);
        if (errors.Count > 0) return BadRequest(new { error = "ERR_SETTING_VALIDATION", details = errors });
        return Ok(new { key, value = await _settings.GetEffectiveAsync(key, _user.UserId, scope == SettingScope.Plan && Guid.TryParse(scopeId, out var cid) ? cid : null), scope = scope.ToString() });
    }

    [HttpPost("{key}/reset")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> ResetSetting(string key, SetSettingRequest req)
    {
        if (AdminOnly() is { } deny) return deny;
        if (SettingsCatalog.Find(key) is null) return BadRequest(new { error = "ERR_UNKNOWN_SETTING", details = $"Unknown setting '{key}'." });
        var (scope, scopeId, parseError) = ParseScope(req);
        if (parseError is not null) return BadRequest(new { error = "ERR_SETTING_SCOPE", details = parseError });
        await _settings.ResetAsync(key, scope, scopeId, _user.UserId);
        return Ok(new { key, value = SettingsCatalog.DefaultFor(key), scope = scope.ToString(), note = "Persisted override removed; catalog default applies." });
    }

    [HttpGet("history")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> History(int take = 100)
    {
        var rows = await _db.ScoreAuditTrails.AsNoTracking()
            .Where(a => a.EntityType == "SystemPolicy")
            .OrderByDescending(a => a.EventSeq).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        return Ok(rows.Select(a => new { a.EventSeq, a.CreatedAtUtc, a.EventType, a.ActorUserId, a.BeforePayloadJson, a.AfterPayloadJson, a.EntrySha256 }));
    }

    [HttpGet("export")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> Export(Guid? cycleId)
    {
        var values = new Dictionary<string, string>();
        foreach (var def in SettingsCatalog.All)
            values[def.Key] = await _settings.GetEffectiveAsync(def.Key, _user.UserId, cycleId);
        var json = JsonSerializer.Serialize(new { exportedAtUtc = DateTimeOffset.UtcNow, cycleId, values }, new JsonSerializerOptions { WriteIndented = true });
        return File(Encoding.UTF8.GetBytes(json), "application/json", "epms-settings.json");
    }

    public sealed class ImportRequest { public Dictionary<string, string> Values { get; set; } = new(); public string Scope { get; set; } = "Organization"; public string? ScopeId { get; set; } }

    [HttpPost("import")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public async Task<IActionResult> Import(ImportRequest req)
    {
        if (AdminOnly() is { } deny) return deny;
        var (scope, scopeId, parseError) = ParseScope(new SetSettingRequest { Scope = req.Scope, ScopeId = req.ScopeId });
        if (parseError is not null) return BadRequest(new { error = "ERR_SETTING_SCOPE", details = parseError });
        var allErrors = new List<string>();
        int saved = 0;
        foreach (var (k, v) in req.Values)
        {
            if (SettingsCatalog.Find(k) is null) { allErrors.Add($"{k}: unknown key"); continue; }
            var errors = await _settings.SetAsync(k, v, scope, scopeId, _user.UserId);
            if (errors.Count > 0) allErrors.AddRange(errors.Select(e => $"{k}: {e}"));
            else saved++;
        }
        return Ok(new { saved, errors = allErrors });
    }
}
