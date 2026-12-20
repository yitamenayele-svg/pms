using System.Reflection;
using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Admin-area enterprise APIs (v1.1): compensation bands + merit/bonus matrix, payroll/IFMIS export,
/// self-service report builder, DSAR compliance, SIEM audit export, SCIM provisioning, identity (SSO) settings.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiAdminGrowthController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly UserManager<IdentityUser> _users;
    private readonly NotificationDeliveryService _notify;
    private readonly SettingsResolver _settings;
    private readonly IFileStorage _storage;

    public ApiAdminGrowthController(EpmsDbContext db, IAuditService audit, ICurrentUser user, UserManager<IdentityUser> users,
        NotificationDeliveryService notify, SettingsResolver settings, IFileStorage storage)
    { _db = db; _audit = audit; _user = user; _users = users; _notify = notify; _settings = settings; _storage = storage; }

    // ---- Compensation bands + merit/bonus matrix ----
    public sealed class BandRequest { public string GradeCode { get; set; } = ""; public decimal MinSalary { get; set; } public decimal MidSalary { get; set; } public decimal MaxSalary { get; set; } public string Currency { get; set; } = "ETB"; }

    [HttpPost("compensation/bands")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> CreateBand(BandRequest req)
    {
        var b = new CompensationBand { GradeCode = req.GradeCode, MinSalary = req.MinSalary, MidSalary = req.MidSalary, MaxSalary = req.MaxSalary, Currency = req.Currency, IsActive = true };
        _db.CompensationBands.Add(b);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/compensation/bands/{b.BandId}", b);
    }

    [HttpGet("compensation/bands")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> ListBands() => Ok(await _db.CompensationBands.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.GradeCode).ToListAsync());

    public sealed class CompCalcRequest { public Guid PeriodId { get; set; } public Dictionary<Guid, decimal> Salaries { get; set; } = new(); public bool Overwrite { get; set; } public bool AllowOverBudget { get; set; } }

    private static (decimal Merit, decimal Bonus) Matrix(decimal score)
        => score >= 110m ? (8m, 15m) : score >= 100m ? (6m, 10m) : score >= 90m ? (4m, 6m) : score >= 70m ? (2m, 2m) : (0m, 0m);

    [HttpPost("compensation/calculate")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> CalculateCompensation(CompCalcRequest req)
    {
        var snaps = await _db.ScorecardSnapshots.LatestPerEmployee(req.PeriodId);
        // v2.0 Phase 2: compensation-cycle budget guard — estimate before persisting anything.
        var compCycle = await _db.CompensationCycles.AsNoTracking()
            .Where(c => c.PeriodId == req.PeriodId && c.BudgetAmount > 0)
            .OrderByDescending(c => c.CreatedAtUtc).FirstOrDefaultAsync();
        if (compCycle is not null && !req.AllowOverBudget)
        {
            decimal estBonus = 0, estIncrease = 0;
            foreach (var s in snaps)
            {
                if (!req.Salaries.TryGetValue(s.SubjectId, out var sal)) continue;
                var (mPct, bPct) = Matrix(s.FinalScore);
                estBonus += sal * bPct / 100m;
                estIncrease += sal * mPct / 100m;
            }
            decimal estTotal = estBonus + estIncrease;
            if (estTotal > compCycle.BudgetAmount)
                return Conflict(new
                {
                    error = "ERR_COMP_BUDGET_EXCEEDED",
                    details = $"Estimated merit+bonus {estTotal:0.##} exceeds cycle budget {compCycle.BudgetAmount:0.##} ({compCycle.NameEn}). Resubmit with allowOverBudget=true to proceed.",
                    estimatedTotal = estTotal, budget = compCycle.BudgetAmount, estimatedBonus = estBonus, estimatedIncrease = estIncrease
                });
        }
        var engine = new EPMS.Application.Scoring.ScoringEngine();
        decimal totalBonus = 0, totalIncrease = 0;
        int created = 0;
        foreach (var s in snaps)
        {
            bool exists = await _db.CompensationReviews.AnyAsync(c => c.EmployeeId == s.SubjectId && c.PeriodId == req.PeriodId);
            if (exists && !req.Overwrite) continue;
            var (merit, bonusPct) = Matrix(s.FinalScore);
            decimal? salary = req.Salaries.TryGetValue(s.SubjectId, out var sal) ? sal : null;
            decimal recommended = salary is decimal cur ? cur * (1 + merit / 100m) : 0m;
            decimal bonus = salary is decimal c2 ? c2 * bonusPct / 100m : 0m;
            _db.CompensationReviews.Add(new CompensationReview
            {
                EmployeeId = s.SubjectId, PeriodId = req.PeriodId, SnapshotId = s.SnapshotId, FinalScore = s.FinalScore,
                Rating = engine.Rating(s.FinalScore), MeritPct = merit, BonusPctOfSalary = bonusPct,
                CurrentSalary = salary, RecommendedSalary = salary.HasValue ? recommended : null, BonusAmount = bonus,
                Status = "CALCULATED", CalculatedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            totalBonus += bonus; if (salary is decimal c3) totalIncrease += c3 * merit / 100m;
            created++;
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("CompensationReview", req.PeriodId, "MATRIX_RUN", _user.UserId, null, $"{{\"created\":{created}}}", null);
        return Ok(new { periodId = req.PeriodId, created, totalBonus, totalIncrease, matrix = new[]
        {
            new { band = ">=110", meritPct = 8m, bonusPct = 15m }, new { band = "100-109", meritPct = 6m, bonusPct = 10m },
            new { band = "90-99", meritPct = 4m, bonusPct = 6m }, new { band = "70-89", meritPct = 2m, bonusPct = 2m },
            new { band = "<70", meritPct = 0m, bonusPct = 0m }
        }});
    }

    [HttpGet("compensation/reviews")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> CompensationReviews(Guid? periodId, Guid? employeeId, int page = 1, int pageSize = 100)
    {
        var q = _db.CompensationReviews.AsNoTracking().AsQueryable();
        if (periodId is Guid p) q = q.Where(c => c.PeriodId == p);
        if (employeeId is Guid e) q = q.Where(c => c.EmployeeId == e);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(c => c.FinalScore).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total });
    }

    [HttpPost("compensation/reviews/{compensationId:guid}/approve")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> ApproveCompensation(Guid compensationId)
    {
        var c = await _db.CompensationReviews.FirstOrDefaultAsync(x => x.CompensationId == compensationId);
        if (c is null) return NotFound();
        c.Status = "APPROVED";
        await _db.SaveChangesAsync();
        return Ok(c);
    }

    /// <summary>Payroll / IFMIS export: CSV of APPROVED recommendations (employee, recommended salary, bonus).</summary>
    [HttpGet("payroll/export")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> PayrollExport(Guid periodId)
    {
        var rows = await _db.CompensationReviews.AsNoTracking().Where(c => c.PeriodId == periodId && c.Status == "APPROVED").ToListAsync();
        var sb = new StringBuilder();
        sb.AppendLine("EmployeeId,FinalScore,Rating,CurrentSalary,RecommendedSalary,MeritPct,BonusAmount,Currency");
        foreach (var r in rows)
            sb.AppendLine($"{r.EmployeeId},{r.FinalScore},{r.Rating},{r.CurrentSalary},{r.RecommendedSalary},{r.MeritPct},{r.BonusAmount},ETB");
        await _audit.AppendAsync("CompensationReview", periodId, "PAYROLL_EXPORT", _user.UserId, null, $"{rows.Count} rows", null);
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"payroll_{periodId}.csv");
    }

    [HttpGet("payroll/ifmis-config")]
    [Authorize(Policy = EpmsPolicies.IntegrationsManage)]
    public async Task<IActionResult> IfmisConfig()
        => Ok(await _db.IntegrationRegistries.AsNoTracking().Where(i => i.SystemCode.Contains("IFMIS") || i.SystemCode.Contains("PAYROLL")).ToListAsync());

    // ---- Self-service report builder (generic entity/column projection + saved definitions) ----
    public sealed class ReportQueryRequest { public string EntityName { get; set; } = ""; public List<string> Columns { get; set; } = new(); public string? GroupBy { get; set; } public int Take { get; set; } = 200; }

    [HttpPost("report-builder/query")]
    public IActionResult ReportQuery(ReportQueryRequest req)
    {
        // v2.0 Phase 0: the ad-hoc builder honours the same deny-by-default families as /api/data.
        if (!DataAccessRules.CanReadEntity(req.EntityName, _user.Roles))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = $"Entity '{req.EntityName}' is not readable with your roles." });
        var prop = typeof(EpmsDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => string.Equals(p.PropertyType.GetGenericArguments().FirstOrDefault()?.Name, req.EntityName, StringComparison.OrdinalIgnoreCase));
        if (prop is null) return BadRequest(new { error = $"Unknown entity '{req.EntityName}'." });
        var entityType = prop.PropertyType.GetGenericArguments()[0];
        foreach (var col in req.Columns)
            if (entityType.GetProperty(col, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) is null)
                return BadRequest(new { error = $"Unknown column '{col}' on '{req.EntityName}'." });
        var set = (System.Collections.IEnumerable)prop.GetValue(_db)!;
        var rows = new List<Dictionary<string, object?>>();
        foreach (var item in set.Cast<object>().Take(Math.Clamp(req.Take, 1, 1000)))
        {
            var dict = new Dictionary<string, object?>();
            var type = item.GetType();
            foreach (var col in req.Columns)
            {
                var p = type.GetProperty(col, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                dict[col] = p?.GetValue(item);
            }
            rows.Add(dict);
        }
        object result = rows;
        if (!string.IsNullOrWhiteSpace(req.GroupBy))
        {
            result = rows.GroupBy(r => r.TryGetValue(req.GroupBy, out var v) ? v?.ToString() ?? "(null)" : "(null)")
                .Select(g => (object)new { group = g.Key, count = g.Count() }).ToList();
        }
        return Ok(new { entity = req.EntityName, rows = result });
    }

    public sealed class ReportDefinitionRequest { public string Name { get; set; } = ""; public string EntityName { get; set; } = ""; public string ColumnsJson { get; set; } = "[]"; public string? FiltersJson { get; set; } public bool IsShared { get; set; } }

    [HttpPost("report-builder/definitions")]
    public async Task<IActionResult> SaveReportDefinition(ReportDefinitionRequest req)
    {
        var d = new ReportDefinition { Name = req.Name, EntityName = req.EntityName, ColumnsJson = req.ColumnsJson, FiltersJson = req.FiltersJson, OwnerUserId = _user.UserId, IsShared = req.IsShared, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.ReportDefinitions.Add(d);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/report-builder/definitions/{d.ReportDefinitionId}", d);
    }

    [HttpGet("report-builder/definitions")]
    public async Task<IActionResult> ReportDefinitions()
        => Ok(await _db.ReportDefinitions.AsNoTracking().Where(d => d.IsShared || d.OwnerUserId == _user.UserId).OrderBy(d => d.Name).ToListAsync());

    // ---- Compliance: DSAR + SIEM export ----
    public sealed class DsarRequestBody { public Guid SubjectEmployeeId { get; set; } public string RequestType { get; set; } = "EXPORT"; }

    [HttpPost("compliance/dsar")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> CreateDsar(DsarRequestBody req)
    {
        var d = new DsarRequest { SubjectEmployeeId = req.SubjectEmployeeId, RequestType = req.RequestType.ToUpperInvariant(), Status = "OPEN", RequestedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.DsarRequests.Add(d);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/compliance/dsar/{d.DsarId}", d);
    }

    [HttpPost("compliance/dsar/{dsarId:guid}/complete")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> CompleteDsar(Guid dsarId)
    {
        var d = await _db.DsarRequests.FirstOrDefaultAsync(x => x.DsarId == dsarId);
        if (d is null) return NotFound();
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == d.SubjectEmployeeId);
        if (emp is null) return BadRequest(new { error = "Subject employee not found." });
        if (d.RequestType == "DELETE")
        {
            // Right-to-erasure: anonymize direct identifiers; scores/audit retained per legal obligation (documented retention).
            emp.FullNameEn = "REDACTED"; emp.FullNameAm = null; emp.Email = null;
            d.PayloadJson = JsonSerializer.Serialize(new { anonymized = true, employeeId = emp.EmployeeId, note = "Direct identifiers removed; performance history retained under legal hold policy." });
        }
        else
        {
            var payload = new
            {
                employee = emp,
                snapshots = await _db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectId == emp.EmployeeId).ToListAsync(),
                feedback = await _db.FeedbackEntries.AsNoTracking().Where(f => f.ToEmployeeId == emp.EmployeeId || f.FromEmployeeId == emp.EmployeeId).ToListAsync(),
                checkIns = await _db.CheckIns.AsNoTracking().Where(c => c.EmployeeId == emp.EmployeeId).ToListAsync()
            };
            // v2.0 Phase 2: DSAR export artifact persisted through IFileStorage (Local/S3) and returned as a download.
            string json = JsonSerializer.Serialize(payload);
            using var ms = new MemoryStream(Encoding.UTF8.GetBytes(json));
            string uri = await _storage.SaveAsync(ms, $"dsar-{d.DsarId}.json");
            d.PayloadJson = JsonSerializer.Serialize(new { artifactUri = uri, employeeId = emp.EmployeeId, exportedAtUtc = DateTimeOffset.UtcNow });
            d.Status = "COMPLETED"; d.CompletedAtUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("DsarRequest", d.DsarId, $"DSAR_{d.RequestType}_COMPLETED", _user.UserId, null, uri, null);
            return File(Encoding.UTF8.GetBytes(json), "application/json", $"dsar-{emp.EmployeeId}.json");
        }
        d.Status = "COMPLETED"; d.CompletedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("DsarRequest", d.DsarId, $"DSAR_{d.RequestType}_COMPLETED", _user.UserId, null, d.RequestType, null);
        return Ok(new { d.DsarId, d.Status, d.PayloadJson });
    }

    [HttpGet("compliance/siem/export")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> SiemExport(DateTimeOffset? from, DateTimeOffset? to, int take = 5000)
    {
        var q = _db.ScoreAuditTrails.AsNoTracking().AsQueryable();
        if (from is DateTimeOffset f) q = q.Where(a => a.CreatedAtUtc >= f);
        if (to is DateTimeOffset t) q = q.Where(a => a.CreatedAtUtc <= t);
        var rows = await q.OrderBy(a => a.EventSeq).Take(Math.Clamp(take, 1, 20000)).ToListAsync();
        var sb = new StringBuilder();
        foreach (var r in rows)
            sb.AppendLine(JsonSerializer.Serialize(new { seq = r.EventSeq, ts = r.CreatedAtUtc, entity = r.EntityType, entityId = r.EntityId, eventType = r.EventType, actor = r.ActorUserId, scoreDelta = r.ScoreDelta, prev = r.PrevEntrySha256, hash = r.EntrySha256 }));
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "application/x-ndjson", "epms-audit-siem.ndjson");
    }

    // ---- Identity: SSO settings (OIDC live via config; SAML endpoint config) + SCIM provisioning ----
    [HttpGet("admin/identity/settings")]
    [Authorize(Policy = EpmsPolicies.PoliciesManage)]
    public IActionResult IdentitySettings() => Ok(new
    {
        oidc = new { enabled = HttpContext.RequestServices.GetService(typeof(Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider)) != null, note = "Configure Authentication:OpenIdConnect in appsettings (Authority, ClientId, ClientSecret, CallbackPath) and restart; AddOpenIdConnect is wired in Program.cs when Enabled=true." },
        saml = new { note = "SAML 2.0 (e.g., Keycloak/Entra ID federation) is configured at the reverse proxy / IdP; EPMS trusts the resulting authenticated principal and maps it via AspNetUserLink. Store IdP metadata in SystemPolicy key 'Identity.Saml.MetadataUrl'." },
        scim = new { endpoint = "/scim/v2/Users", note = "Token-protected SCIM 2.0 Users provisioning (Bearer = SystemPolicy Identity.Scim.BearerToken)." }
    });

    public sealed class ScimUserRequest { public string UserName { get; set; } = ""; public string? DisplayName { get; set; } public string? EMail { get; set; } public bool Active { get; set; } = true; }

    private async Task<IActionResult?> ScimGuardAsync()
    {
        string? token = await _settings.GetPolicyRawAsync("Identity.Scim.BearerToken");
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(503, new { error = "SCIM token not configured. Set SystemPolicy Identity.Scim.BearerToken (Admin → Policies)." });
        string presented = Request.Headers.Authorization.ToString().Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (!string.Equals(presented, token, StringComparison.Ordinal)) return Unauthorized();
        return null;
    }

    [AllowAnonymous]
    [HttpPost("~/scim/v2/Users")]
    public async Task<IActionResult> ScimCreateUser([FromBody] ScimUserRequest req)
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var existing = await _users.FindByNameAsync(req.UserName);
        if (existing is null)
        {
            existing = new IdentityUser { UserName = req.UserName, Email = req.EMail ?? req.UserName, EmailConfirmed = true };
            var created = await _users.CreateAsync(existing, "Scim@" + Guid.NewGuid().ToString("N")[..8] + "1");
            if (!created.Succeeded) return BadRequest(new { errors = created.Errors.Select(e => e.Description) });
        }
        return Ok(new { id = existing.Id, userName = existing.UserName, active = req.Active, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:User" } });
    }

    [AllowAnonymous]
    [HttpGet("~/scim/v2/Users/{id}")]
    public async Task<IActionResult> ScimGetUser(string id)
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var u = await _users.FindByIdAsync(id);
        if (u is null) return NotFound();
        return Ok(new { id = u.Id, userName = u.UserName, email = u.Email, active = !u.LockoutEnabled || u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:User" } });
    }

    [AllowAnonymous]
    [HttpPut("~/scim/v2/Users/{id}")]
    public async Task<IActionResult> ScimUpdateUser(string id, [FromBody] ScimUserRequest req)
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var u = await _users.FindByIdAsync(id);
        if (u is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.EMail) && req.EMail != u.Email)
        {
            var emailResult = await _users.SetEmailAsync(u, req.EMail);
            if (!emailResult.Succeeded) return BadRequest(new { errors = emailResult.Errors.Select(e => e.Description) });
        }
        if (!string.IsNullOrWhiteSpace(req.DisplayName)) u.UserName = req.UserName == "" ? u.UserName : u.UserName;
        if (!req.Active) await _users.SetLockoutEnabledAsync(u, true);
        await _users.UpdateAsync(u);
        if (req.Active) { u.LockoutEnd = null; await _users.UpdateAsync(u); }
        return Ok(new { id = u.Id, userName = u.UserName, email = u.Email, active = req.Active, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:User" } });
    }

    [AllowAnonymous]
    [HttpDelete("~/scim/v2/Users/{id}")]
    public async Task<IActionResult> ScimDeactivateUser(string id)
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var u = await _users.FindByIdAsync(id);
        if (u is null) return NotFound();
        await _users.SetLockoutEnabledAsync(u, true);
        u.LockoutEnd = DateTimeOffset.MaxValue;
        await _users.UpdateAsync(u);
        return Ok(new { id = u.Id, active = false });
    }

    [AllowAnonymous]
    [HttpGet("~/scim/v2/Groups")]
    public async Task<IActionResult> ScimListGroups()
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var roleManager = HttpContext.RequestServices.GetRequiredService<RoleManager<IdentityRole>>();
        var groups = await roleManager.Roles.AsNoTracking().Select(r => new { id = r.Id, displayName = r.Name }).ToListAsync();
        return Ok(new { Resources = groups, totalResults = groups.Count, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:ListResponse" } });
    }

    public sealed class ScimGroupRequest { public string DisplayName { get; set; } = ""; }

    [AllowAnonymous]
    [HttpPost("~/scim/v2/Groups")]
    public async Task<IActionResult> ScimCreateGroup([FromBody] ScimGroupRequest req)
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        if (string.IsNullOrWhiteSpace(req.DisplayName)) return BadRequest(new { error = "displayName is required." });
        var roleManager = HttpContext.RequestServices.GetRequiredService<RoleManager<IdentityRole>>();
        if (await roleManager.RoleExistsAsync(req.DisplayName)) return Conflict(new { error = "Group already exists." });
        var role = new IdentityRole(req.DisplayName);
        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(e => e.Description) });
        return Ok(new { id = role.Id, displayName = role.Name, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:Group" } });
    }

    [AllowAnonymous]
    [HttpGet("~/scim/v2/Users")]
    public async Task<IActionResult> ScimListUsers()
    {
        if (await ScimGuardAsync() is { } guard) return guard;
        var users = await _users.Users.AsNoTracking().Take(200).Select(u => new { id = u.Id, userName = u.UserName, email = u.Email }).ToListAsync();
        return Ok(new { Resources = users, totalResults = users.Count, schemas = new[] { "urn:ietf:params:scim:schemas:core:2.0:ListResponse" } });
    }

    // ---- Notification channels (email/SMS test dispatch via policy-configured gateways) ----
    public sealed class ChannelTestRequest { public string Channel { get; set; } = "EMAIL"; public string Target { get; set; } = ""; public string Message { get; set; } = "EPMS notification channel test."; }

    [HttpPost("admin/notifications/test")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> TestChannel(ChannelTestRequest req)
    {
        // v2.0 Phase 0 (#5): performs a REAL send through NotificationDeliveryService (SMTP/SMS gateway).
        string result = await _notify.TestChannelAsync(req.Channel, req.Target, req.Message);
        await _audit.AppendAsync("Notification", null, $"CHANNEL_TEST_{req.Channel.ToUpperInvariant()}", _user.UserId, null, result, null);
        bool sent = result == "SENT";
        return Ok(new
        {
            channel = req.Channel.ToUpperInvariant(),
            status = sent ? "SENT" : "FAILED",
            detail = sent ? $"Delivered to {req.Target}." : result
        });
    }
}

/// <summary>Latest FINALIZED snapshot per employee subject for a period (compensation input).</summary>
internal static class CompensationSnapshotQuery
{
    public static async Task<List<ScorecardSnapshot>> LatestPerEmployee(this Microsoft.EntityFrameworkCore.DbSet<ScorecardSnapshot> set, Guid periodId)
    {
        var all = await set.AsNoTracking().Where(s => s.PeriodId == periodId && s.SubjectType == "EMPLOYEE")
            .OrderByDescending(s => s.SnapshotVersion).ToListAsync();
        return all.GroupBy(s => s.SubjectId).Select(g => g.First()).ToList();
    }
}
