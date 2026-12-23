using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Jobs;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using EPMS.Web.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// v2.0 enterprise APIs (Phases 1–2): strategy portfolio (themes/initiatives/action plans/risks/
/// assumptions/hypotheses), governed metrics (definitions/scenarios/forecasts/quality), enhanced
/// strategy map, governed report exports + subscriptions, workflow definitions & form submissions,
/// IDP/learning/certifications, pay-equity & compensation cycles, survey invitations, collaboration
/// comments, saved views/widgets/notification preferences, global search + lookups (§18.11 extension).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiEnterpriseController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly ReportExportService _exports;
    private readonly IFileStorage _storage;

    public ApiEnterpriseController(EpmsDbContext db, IAuditService audit, ICurrentUser user, ReportExportService exports, IFileStorage storage)
    { _db = db; _audit = audit; _user = user; _exports = exports; _storage = storage; }

    private Guid Me() => _user.EmployeeId ?? Guid.Empty;
    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);
    private bool IsPeoplePrivileged => _user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector" or "DirectorGeneral");

    private async Task<bool> IsManagerOfAsync(Guid employeeId)
    {
        if (IsPeoplePrivileged) return true;
        if (Me() == Guid.Empty) return false;
        return await _db.EmployeeAssignments.AsNoTracking().AnyAsync(a => a.EmployeeId == employeeId && a.SupervisorId == Me());
    }

    private async Task<bool> CanAccessEmployeeAsync(Guid employeeId)
    {
        if (Exempt || Me() == employeeId) return true;
        if (await IsManagerOfAsync(employeeId)) return true;
        string? prefix = _user.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var path = await (from e in _db.Employees.AsNoTracking()
                          join u in _db.OrganizationalUnits.AsNoTracking() on e.PrimaryUnitId equals u.UnitId
                          where e.EmployeeId == employeeId
                          select u.HierarchyPathText).FirstOrDefaultAsync();
        return path is not null && path.StartsWith(prefix!);
    }

    private IActionResult ScopeForbidden() => StatusCode(StatusCodes.Status403Forbidden, new { error = "This record is outside your data scope." });
    private static string HashOf(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    // ---------- Strategic themes ----------
    public sealed class ThemeRequest { public Guid CycleId { get; set; } public string ThemeCode { get; set; } = ""; public string NameEn { get; set; } = ""; public string? NameAm { get; set; } public string? Description { get; set; } public Guid? OwnerEmployeeId { get; set; } public int DisplayOrder { get; set; } }

    [HttpGet("themes")]
    public async Task<IActionResult> ListThemes(Guid? cycleId)
    {
        var q = _db.StrategicThemes.AsNoTracking().Where(x => x.Status == "ACTIVE");
        if (cycleId is Guid c) q = q.Where(x => x.CycleId == c);
        return Ok(await q.OrderBy(x => x.DisplayOrder).ThenBy(x => x.ThemeCode).ToListAsync());
    }

    [HttpPost("themes")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateTheme(ThemeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ThemeCode) || string.IsNullOrWhiteSpace(req.NameEn)) return BadRequest(new { error = "ThemeCode and NameEn are required." });
        if (await _db.StrategicThemes.AnyAsync(x => x.CycleId == req.CycleId && x.ThemeCode == req.ThemeCode)) return Conflict(new { error = "ERR_DUPLICATE", details = "ThemeCode already exists in this cycle." });
        var theme = new StrategicTheme { CycleId = req.CycleId, ThemeCode = req.ThemeCode, NameEn = req.NameEn, NameAm = req.NameAm, Description = req.Description, OwnerEmployeeId = req.OwnerEmployeeId ?? Me(), DisplayOrder = req.DisplayOrder, Status = "ACTIVE", CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.StrategicThemes.Add(theme);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicTheme", theme.ThemeId, "CREATED", _user.UserId, null, theme.ThemeCode, null);
        return Created($"/api/v1/themes/{theme.ThemeId}", theme);
    }

    [HttpPut("themes/{themeId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateTheme(Guid themeId, ThemeRequest req)
    {
        var theme = await _db.StrategicThemes.FirstOrDefaultAsync(x => x.ThemeId == themeId);
        if (theme is null) return NotFound();
        theme.NameEn = req.NameEn; theme.NameAm = req.NameAm; theme.Description = req.Description;
        if (req.OwnerEmployeeId is Guid o) theme.OwnerEmployeeId = o;
        theme.DisplayOrder = req.DisplayOrder;
        await _db.SaveChangesAsync();
        return Ok(theme);
    }

    [HttpDelete("themes/{themeId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeactivateTheme(Guid themeId)
    {
        var theme = await _db.StrategicThemes.FirstOrDefaultAsync(x => x.ThemeId == themeId);
        if (theme is null) return NotFound();
        theme.Status = "INACTIVE";
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicTheme", themeId, "DEACTIVATED", _user.UserId, null, theme.ThemeCode, null);
        return Ok(theme);
    }

    // ---------- Initiatives portfolio ----------
    public sealed class InitiativeRequest
    {
        public Guid? ThemeId { get; set; } public Guid? CycleId { get; set; } public string InitiativeCode { get; set; } = ""; public string NameEn { get; set; } = "";
        public string? NameAm { get; set; } public string? Description { get; set; } public Guid OwnerUnitId { get; set; } public Guid? SponsorEmployeeId { get; set; }
        public Guid? OwnerEmployeeId { get; set; } public string Priority { get; set; } = "NORMAL"; public DateTimeOffset? StartDateUtc { get; set; }
        public DateTimeOffset? EndDateUtc { get; set; } public decimal BudgetAmount { get; set; } public decimal? ExpectedBenefitAmount { get; set; } public string? CurrencyCode { get; set; }
    }

    [HttpGet("initiatives")]
    public async Task<IActionResult> ListInitiatives(Guid? cycleId, Guid? themeId, string? status)
    {
        var q = _db.StrategicInitiatives.AsNoTracking().AsQueryable();
        if (cycleId is Guid c) q = q.Where(x => x.CycleId == c);
        if (themeId is Guid th) q = q.Where(x => x.ThemeId == th);
        if (!string.IsNullOrEmpty(status)) q = q.Where(x => x.Status == status);
        return Ok(await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("initiatives")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateInitiative(InitiativeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.InitiativeCode) || string.IsNullOrWhiteSpace(req.NameEn)) return BadRequest(new { error = "InitiativeCode and NameEn are required." });
        var init = new StrategicInitiative
        {
            ThemeId = req.ThemeId, CycleId = req.CycleId, InitiativeCode = req.InitiativeCode, NameEn = req.NameEn, NameAm = req.NameAm,
            Description = req.Description, OwnerUnitId = req.OwnerUnitId, SponsorEmployeeId = req.SponsorEmployeeId ?? Me(),
            OwnerEmployeeId = req.OwnerEmployeeId ?? Me(), Status = "DRAFT", Priority = req.Priority.ToUpperInvariant(), HealthStatus = "ON_TRACK",
            StartDateUtc = req.StartDateUtc, EndDateUtc = req.EndDateUtc, BudgetAmount = req.BudgetAmount,
            ExpectedBenefitAmount = req.ExpectedBenefitAmount, CurrencyCode = req.CurrencyCode, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = _user.UserId
        };
        _db.StrategicInitiatives.Add(init);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicInitiative", init.InitiativeId, "CREATED", _user.UserId, null, init.InitiativeCode, null);
        return Created($"/api/v1/initiatives/{init.InitiativeId}", init);
    }

    [HttpPut("initiatives/{initiativeId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateInitiative(Guid initiativeId, InitiativeRequest req)
    {
        var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == initiativeId);
        if (init is null) return NotFound();
        init.ThemeId = req.ThemeId; init.NameEn = req.NameEn; init.NameAm = req.NameAm; init.Description = req.Description;
        init.OwnerUnitId = req.OwnerUnitId; init.Priority = req.Priority.ToUpperInvariant();
        init.StartDateUtc = req.StartDateUtc; init.EndDateUtc = req.EndDateUtc; init.BudgetAmount = req.BudgetAmount;
        init.ExpectedBenefitAmount = req.ExpectedBenefitAmount; init.CurrencyCode = req.CurrencyCode;
        if (req.OwnerEmployeeId is Guid o) init.OwnerEmployeeId = o;
        if (req.SponsorEmployeeId is Guid s) init.SponsorEmployeeId = s;
        await _db.SaveChangesAsync();
        return Ok(init);
    }

    public sealed class InitiativeStatusRequest { public string Status { get; set; } = ""; public string? HealthStatus { get; set; } public decimal? ActualCostAmount { get; set; } public decimal? BenefitRealizedAmount { get; set; } }

    [HttpPost("initiatives/{initiativeId:guid}/status")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SetInitiativeStatus(Guid initiativeId, InitiativeStatusRequest req)
    {
        var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == initiativeId);
        if (init is null) return NotFound();
        string status = (req.Status ?? "").ToUpperInvariant();
        if (status is not ("DRAFT" or "APPROVED" or "ACTIVE" or "ON_HOLD" or "COMPLETED" or "CANCELLED"))
            return BadRequest(new { error = $"Invalid initiative status '{req.Status}'." });
        init.Status = status;
        if (!string.IsNullOrEmpty(req.HealthStatus)) init.HealthStatus = req.HealthStatus.ToUpperInvariant();
        if (req.ActualCostAmount is decimal cost) init.ActualCostAmount = cost;
        if (req.BenefitRealizedAmount is decimal benefit) init.BenefitRealizedAmount = benefit;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicInitiative", initiativeId, "STATUS_CHANGED", _user.UserId, null, status, null);
        return Ok(init);
    }

    public sealed class MilestoneRequest { public string TitleEn { get; set; } = ""; public string? TitleAm { get; set; } public DateTimeOffset DueDateUtc { get; set; } public decimal CompletionPct { get; set; } public string Status { get; set; } = "OPEN"; public Guid? EvidenceDocumentId { get; set; } public string? Note { get; set; } }

    [HttpGet("initiatives/{initiativeId:guid}/milestones")]
    public async Task<IActionResult> ListMilestones(Guid initiativeId)
        => Ok(await _db.InitiativeMilestones.AsNoTracking().Where(m => m.InitiativeId == initiativeId).OrderBy(m => m.DueDateUtc).ToListAsync());

    [HttpPost("initiatives/{initiativeId:guid}/milestones")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateMilestone(Guid initiativeId, MilestoneRequest req)
    {
        var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == initiativeId);
        if (init is null) return NotFound();
        var ms = new InitiativeMilestone { InitiativeId = initiativeId, TitleEn = req.TitleEn, TitleAm = req.TitleAm, DueDateUtc = req.DueDateUtc, CompletionPct = Math.Clamp(req.CompletionPct, 0, 100), Status = req.Status.ToUpperInvariant(), EvidenceDocumentId = req.EvidenceDocumentId, Note = req.Note };
        if (ms.Status == "COMPLETED") { ms.CompletionPct = 100m; ms.CompletedAtUtc = DateTimeOffset.UtcNow; }
        _db.InitiativeMilestones.Add(ms);
        await _db.SaveChangesAsync();
        await RecomputeInitiativeProgressAsync(init);
        return Created($"/api/v1/initiatives/{initiativeId}/milestones/{ms.MilestoneId}", ms);
    }

    [HttpPut("initiatives/{initiativeId:guid}/milestones/{milestoneId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateMilestone(Guid initiativeId, Guid milestoneId, MilestoneRequest req)
    {
        var ms = await _db.InitiativeMilestones.FirstOrDefaultAsync(m => m.MilestoneId == milestoneId && m.InitiativeId == initiativeId);
        if (ms is null) return NotFound();
        ms.TitleEn = req.TitleEn; ms.TitleAm = req.TitleAm; ms.DueDateUtc = req.DueDateUtc;
        ms.CompletionPct = Math.Clamp(req.CompletionPct, 0, 100); ms.Status = req.Status.ToUpperInvariant();
        ms.EvidenceDocumentId = req.EvidenceDocumentId; ms.Note = req.Note;
        if (ms.Status == "COMPLETED") { ms.CompletionPct = 100m; ms.CompletedAtUtc ??= DateTimeOffset.UtcNow; }
        else ms.CompletedAtUtc = null;
        await _db.SaveChangesAsync();
        var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == initiativeId);
        if (init is not null) await RecomputeInitiativeProgressAsync(init);
        return Ok(ms);
    }

    private async Task RecomputeInitiativeProgressAsync(StrategicInitiative init)
    {
        var milestones = await _db.InitiativeMilestones.AsNoTracking().Where(m => m.InitiativeId == init.InitiativeId).ToListAsync();
        init.ProgressPct = milestones.Count == 0 ? 0m : Math.Round(milestones.Average(m => m.CompletionPct), 2);
        await _db.SaveChangesAsync();
    }

    public sealed class InitiativeLinkRequest { public Guid ObjectiveId { get; set; } public Guid? KpiId { get; set; } public decimal ContributionPct { get; set; } public string LinkType { get; set; } = "SUPPORTS"; }

    [HttpGet("initiatives/{initiativeId:guid}/links")]
    public async Task<IActionResult> ListInitiativeLinks(Guid initiativeId)
        => Ok(await _db.InitiativeObjectiveLinks.AsNoTracking().Where(l => l.InitiativeId == initiativeId).ToListAsync());

    [HttpPost("initiatives/{initiativeId:guid}/links")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateInitiativeLink(Guid initiativeId, InitiativeLinkRequest req)
    {
        var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == initiativeId);
        if (init is null) return NotFound();
        var link = new InitiativeObjectiveLink { InitiativeId = initiativeId, ObjectiveId = req.ObjectiveId, KpiId = req.KpiId, ContributionPct = Math.Clamp(req.ContributionPct, 0, 100), LinkType = (req.LinkType ?? "SUPPORTS").ToUpperInvariant(), CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.InitiativeObjectiveLinks.Add(link);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/initiatives/{initiativeId}/links/{link.LinkId}", link);
    }

    // ---------- Action plans ----------
    public sealed class ActionPlanRequest { public Guid? InitiativeId { get; set; } public Guid? ObjectiveId { get; set; } public Guid? KpiId { get; set; } public string TitleEn { get; set; } = ""; public string? Description { get; set; } public Guid? OwnerEmployeeId { get; set; } public Guid? UnitId { get; set; } public DateTimeOffset? StartDateUtc { get; set; } public DateTimeOffset? EndDateUtc { get; set; } public decimal BudgetAmount { get; set; } }

    [HttpGet("action-plans")]
    public async Task<IActionResult> ListActionPlans(Guid? initiativeId, Guid? objectiveId)
    {
        var q = _db.ActionPlans.AsNoTracking().AsQueryable();
        if (initiativeId is Guid i) q = q.Where(x => x.InitiativeId == i);
        if (objectiveId is Guid o) q = q.Where(x => x.ObjectiveId == o);
        return Ok(await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("action-plans")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateActionPlan(ActionPlanRequest req)
    {
        var plan = new ActionPlan { InitiativeId = req.InitiativeId, ObjectiveId = req.ObjectiveId, KpiId = req.KpiId, TitleEn = req.TitleEn, Description = req.Description, OwnerEmployeeId = req.OwnerEmployeeId ?? Me(), UnitId = req.UnitId, StartDateUtc = req.StartDateUtc, EndDateUtc = req.EndDateUtc, BudgetAmount = req.BudgetAmount, Status = "DRAFT", ProgressPct = 0, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.ActionPlans.Add(plan);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/action-plans/{plan.ActionPlanId}", plan);
    }

    public sealed class ActionItemRequest { public string TitleEn { get; set; } = ""; public Guid? AssignedToEmployeeId { get; set; } public DateTimeOffset? DueDateUtc { get; set; } public decimal CompletionPct { get; set; } public string Status { get; set; } = "OPEN"; public string? Note { get; set; } }

    [HttpGet("action-plans/{planId:guid}/items")]
    public async Task<IActionResult> ListActionItems(Guid planId)
        => Ok(await _db.ActionPlanItems.AsNoTracking().Where(i => i.ActionPlanId == planId).OrderBy(i => i.DueDateUtc).ToListAsync());

    [HttpPost("action-plans/{planId:guid}/items")]
    public async Task<IActionResult> CreateActionItem(Guid planId, ActionItemRequest req)
    {
        var plan = await _db.ActionPlans.FirstOrDefaultAsync(x => x.ActionPlanId == planId);
        if (plan is null) return NotFound();
        if (!await IsManagerOfAsync(plan.OwnerEmployeeId) && plan.OwnerEmployeeId != Me())
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the plan owner or a people-privileged/manager role may add items." });
        var item = new ActionPlanItem { ActionPlanId = planId, TitleEn = req.TitleEn, AssignedToEmployeeId = req.AssignedToEmployeeId, DueDateUtc = req.DueDateUtc, CompletionPct = Math.Clamp(req.CompletionPct, 0, 100), Status = req.Status.ToUpperInvariant(), Note = req.Note };
        if (item.Status == "COMPLETED") { item.CompletionPct = 100m; item.CompletedAtUtc = DateTimeOffset.UtcNow; }
        _db.ActionPlanItems.Add(item);
        await _db.SaveChangesAsync();
        await RecomputeActionPlanProgressAsync(plan);
        return Created($"/api/v1/action-plans/{planId}/items/{item.ItemId}", item);
    }

    [HttpPut("action-plans/{planId:guid}/items/{itemId:guid}")]
    public async Task<IActionResult> UpdateActionItem(Guid planId, Guid itemId, ActionItemRequest req)
    {
        var item = await _db.ActionPlanItems.FirstOrDefaultAsync(i => i.ItemId == itemId && i.ActionPlanId == planId);
        if (item is null) return NotFound();
        var plan = await _db.ActionPlans.FirstOrDefaultAsync(x => x.ActionPlanId == planId);
        bool assignee = item.AssignedToEmployeeId != null && item.AssignedToEmployeeId.Value == Me();
        if (plan is not null && !assignee && plan.OwnerEmployeeId != Me() && !await IsManagerOfAsync(plan.OwnerEmployeeId))
            return ScopeForbidden();
        item.TitleEn = req.TitleEn; item.AssignedToEmployeeId = req.AssignedToEmployeeId; item.DueDateUtc = req.DueDateUtc;
        item.CompletionPct = Math.Clamp(req.CompletionPct, 0, 100); item.Status = req.Status.ToUpperInvariant(); item.Note = req.Note;
        if (item.Status == "COMPLETED") { item.CompletionPct = 100m; item.CompletedAtUtc ??= DateTimeOffset.UtcNow; plan!.Status = "ACTIVE"; }
        else item.CompletedAtUtc = null;
        await _db.SaveChangesAsync();
        if (plan is not null) await RecomputeActionPlanProgressAsync(plan);
        return Ok(item);
    }

    private async Task RecomputeActionPlanProgressAsync(ActionPlan plan)
    {
        var items = await _db.ActionPlanItems.AsNoTracking().Where(i => i.ActionPlanId == plan.ActionPlanId).ToListAsync();
        plan.ProgressPct = items.Count == 0 ? 0m : Math.Round(items.Average(i => i.CompletionPct), 2);
        if (items.Count > 0 && items.All(i => i.Status == "COMPLETED")) plan.Status = "COMPLETED";
        else if (plan.Status == "COMPLETED" && items.Any(i => i.Status != "COMPLETED")) plan.Status = "ACTIVE";
        await _db.SaveChangesAsync();
    }

    // ---------- Risks / assumptions / hypotheses ----------
    public sealed class RiskRequest { public Guid? CycleId { get; set; } public Guid? ThemeId { get; set; } public Guid? InitiativeId { get; set; } public Guid? ObjectiveId { get; set; } public Guid? OwnerUnitId { get; set; } public string RiskCode { get; set; } = ""; public string Category { get; set; } = "STRATEGIC"; public string DescriptionEn { get; set; } = ""; public int Likelihood { get; set; } = 3; public int Impact { get; set; } = 3; public string? MitigationPlan { get; set; } public Guid? OwnerEmployeeId { get; set; } public string Status { get; set; } = "OPEN"; public DateTimeOffset? ReviewDateUtc { get; set; } }
    public sealed class RiskKpiLinkRequest { public string ImpactSeverity { get; set; } = "MODERATE"; public string? MitigationNote { get; set; } }

    [HttpGet("risks")]
    public async Task<IActionResult> ListRisks(Guid? cycleId, Guid? unitId, string? category, string? status)
    {
        var q = _db.StrategicRisks.AsNoTracking().AsQueryable();
        if (cycleId is Guid cid) q = q.Where(r => r.CycleId == cid || r.CycleId == null);
        if (unitId is Guid uid) q = q.Where(r => r.OwnerUnitId == uid);
        if (!string.IsNullOrEmpty(category)) q = q.Where(r => r.Category == category.ToUpperInvariant());
        if (!string.IsNullOrEmpty(status)) q = q.Where(r => r.Status == status.ToUpperInvariant());
        var risks = await q.OrderByDescending(r => r.ExposureScore).ToListAsync();
        var riskIds = risks.Select(r => r.RiskId).ToHashSet();
        var links = riskIds.Count == 0 ? new List<RiskKpiLink>()
            : await _db.RiskKpiLinks.AsNoTracking().Where(l => riskIds.Contains(l.RiskId)).ToListAsync();
        var linkedKpiIds = links.Select(l => l.KpiId).Distinct().ToList();
        var ownerUnitIds = risks.Where(r => r.OwnerUnitId.HasValue).Select(r => r.OwnerUnitId!.Value).Distinct().ToList();
        var ownerEmpIds = risks.Where(r => r.OwnerEmployeeId.HasValue).Select(r => r.OwnerEmployeeId!.Value).Distinct().ToList();
        var kpis = linkedKpiIds.Count == 0
            ? new Dictionary<Guid, (string KpiCode, string NameEn)>()
            : await _db.KPIs.AsNoTracking().Where(k => linkedKpiIds.Contains(k.KpiId))
                .Select(k => new { k.KpiId, k.KpiCode, k.NameEn })
                .ToDictionaryAsync(k => k.KpiId, k => (k.KpiCode, k.NameEn));
        var units = ownerUnitIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.OrganizationalUnits.AsNoTracking().Where(u => ownerUnitIds.Contains(u.UnitId))
                .ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var emps = ownerEmpIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Employees.AsNoTracking().Where(e => ownerEmpIds.Contains(e.EmployeeId))
                .ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn);

        return Ok(risks.Select(r => new
        {
            r.RiskId, r.CycleId, r.ThemeId, r.InitiativeId, r.ObjectiveId, r.OwnerUnitId,
            ownerUnitName = r.OwnerUnitId is Guid u && units.TryGetValue(u, out var un) ? un : "Enterprise",
            ownerName = r.OwnerEmployeeId is Guid eid && emps.TryGetValue(eid, out var en) ? en : "Unassigned",
            r.RiskCode, r.Category, r.DescriptionEn, r.Likelihood, r.Impact, r.ExposureScore,
            severityBand = PlanningValidators.RiskSeverityBand(r.Likelihood, r.Impact),
            r.MitigationPlan, r.OwnerEmployeeId, r.Status, r.ReviewDateUtc, r.CreatedAtUtc,
            linkedKpis = links.Where(l => l.RiskId == r.RiskId).Select(l => new
            {
                l.LinkId, l.KpiId,
                kpiCode = kpis.TryGetValue(l.KpiId, out var k) ? k.KpiCode : "—",
                kpiName = kpis.TryGetValue(l.KpiId, out var k2) ? k2.NameEn : "KPI",
                l.ImpactSeverity, l.MitigationNote
            }).ToList()
        }));
    }

    [HttpGet("risks/matrix")]
    public async Task<IActionResult> RiskMatrix(Guid? cycleId)
    {
        var q = _db.StrategicRisks.AsNoTracking().Where(r => r.Status != "CLOSED");
        if (cycleId is Guid cid) q = q.Where(r => r.CycleId == cid || r.CycleId == null);
        var risks = await q.ToListAsync();
        var cells = new List<object>();
        for (int likelihood = 1; likelihood <= 5; likelihood++)
        {
            for (int impact = 1; impact <= 5; impact++)
            {
                var matched = risks.Where(r => r.Likelihood == likelihood && r.Impact == impact).ToList();
                cells.Add(new
                {
                    likelihood, impact, score = likelihood * impact,
                    severity = PlanningValidators.RiskSeverityBand(likelihood, impact),
                    count = matched.Count,
                    riskCodes = matched.Select(r => r.RiskCode).ToList()
                });
            }
        }
        return Ok(new
        {
            totalOpen = risks.Count,
            criticalCount = risks.Count(r => r.ExposureScore >= 15),
            highCount = risks.Count(r => r.ExposureScore is >= 10 and < 15),
            moderateCount = risks.Count(r => r.ExposureScore is >= 5 and < 10),
            lowCount = risks.Count(r => r.ExposureScore < 5),
            cells
        });
    }

    [HttpPost("risks")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateRisk(RiskRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.RiskCode) || string.IsNullOrWhiteSpace(req.DescriptionEn))
            return BadRequest(new { error = "RiskCode and DescriptionEn are required." });
        int likelihood = Math.Clamp(req.Likelihood, 1, 5), impact = Math.Clamp(req.Impact, 1, 5);
        var risk = new StrategicRisk
        {
            CycleId = req.CycleId, ThemeId = req.ThemeId, InitiativeId = req.InitiativeId, ObjectiveId = req.ObjectiveId, OwnerUnitId = req.OwnerUnitId,
            RiskCode = req.RiskCode.Trim(), Category = req.Category.ToUpperInvariant(), DescriptionEn = req.DescriptionEn.Trim(),
            Likelihood = likelihood, Impact = impact, ExposureScore = likelihood * impact,
            MitigationPlan = req.MitigationPlan, OwnerEmployeeId = req.OwnerEmployeeId ?? (Me() == Guid.Empty ? null : Me()),
            Status = req.Status.ToUpperInvariant(), ReviewDateUtc = req.ReviewDateUtc, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.StrategicRisks.Add(risk);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicRisk", risk.RiskId, "CREATED", _user.UserId, null, risk.RiskCode, null);
        return Created($"/api/v1/risks/{risk.RiskId}", risk);
    }

    [HttpPut("risks/{riskId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateRisk(Guid riskId, RiskRequest req)
    {
        var risk = await _db.StrategicRisks.FirstOrDefaultAsync(r => r.RiskId == riskId);
        if (risk is null) return NotFound();
        risk.CycleId = req.CycleId ?? risk.CycleId; risk.ThemeId = req.ThemeId; risk.InitiativeId = req.InitiativeId;
        risk.ObjectiveId = req.ObjectiveId; risk.OwnerUnitId = req.OwnerUnitId;
        if (!string.IsNullOrWhiteSpace(req.RiskCode)) risk.RiskCode = req.RiskCode.Trim();
        risk.Category = req.Category.ToUpperInvariant(); risk.DescriptionEn = req.DescriptionEn.Trim();
        risk.Likelihood = Math.Clamp(req.Likelihood, 1, 5); risk.Impact = Math.Clamp(req.Impact, 1, 5);
        risk.ExposureScore = risk.Likelihood * risk.Impact;
        risk.MitigationPlan = req.MitigationPlan; risk.OwnerEmployeeId = req.OwnerEmployeeId;
        risk.Status = req.Status.ToUpperInvariant(); risk.ReviewDateUtc = req.ReviewDateUtc;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicRisk", risk.RiskId, "UPDATED", _user.UserId, null, risk.RiskCode, null);
        return Ok(risk);
    }

    [HttpDelete("risks/{riskId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteRisk(Guid riskId)
    {
        var risk = await _db.StrategicRisks.FirstOrDefaultAsync(r => r.RiskId == riskId);
        if (risk is null) return NotFound();
        _db.RiskKpiLinks.RemoveRange(_db.RiskKpiLinks.Where(l => l.RiskId == riskId));
        _db.StrategicRisks.Remove(risk);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategicRisk", riskId, "DELETED", _user.UserId, null, risk.RiskCode, null);
        return NoContent();
    }

    [HttpPost("risks/{riskId:guid}/kpis/{kpiId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> LinkRiskKpi(Guid riskId, Guid kpiId, [FromBody] RiskKpiLinkRequest? req)
    {
        if (!await _db.StrategicRisks.AnyAsync(r => r.RiskId == riskId)) return NotFound(new { error = "Risk not found." });
        if (!await _db.KPIs.AnyAsync(k => k.KpiId == kpiId)) return NotFound(new { error = "KPI not found." });
        var existing = await _db.RiskKpiLinks.FirstOrDefaultAsync(l => l.RiskId == riskId && l.KpiId == kpiId);
        if (existing is not null)
        {
            existing.ImpactSeverity = (req?.ImpactSeverity ?? existing.ImpactSeverity).ToUpperInvariant();
            existing.MitigationNote = req?.MitigationNote ?? existing.MitigationNote;
            await _db.SaveChangesAsync();
            return Ok(existing);
        }
        var link = new RiskKpiLink
        {
            RiskId = riskId, KpiId = kpiId,
            ImpactSeverity = (req?.ImpactSeverity ?? "MODERATE").ToUpperInvariant(),
            MitigationNote = req?.MitigationNote, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.RiskKpiLinks.Add(link);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("RiskKpiLink", link.LinkId, "LINKED", _user.UserId, null, $"{riskId}->{kpiId}", null);
        return Created($"/api/v1/risks/{riskId}/kpis/{kpiId}", link);
    }

    [HttpDelete("risks/{riskId:guid}/kpis/{kpiId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UnlinkRiskKpi(Guid riskId, Guid kpiId)
    {
        var link = await _db.RiskKpiLinks.FirstOrDefaultAsync(l => l.RiskId == riskId && l.KpiId == kpiId);
        if (link is null) return NotFound();
        _db.RiskKpiLinks.Remove(link);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    public sealed class AssumptionRequest { public Guid? ThemeId { get; set; } public Guid? ObjectiveId { get; set; } public string StatementEn { get; set; } = ""; public string? Basis { get; set; } public string ValidationStatus { get; set; } = "UNTESTED"; public Guid? OwnerEmployeeId { get; set; } public DateTimeOffset? ReviewDateUtc { get; set; } }

    [HttpGet("assumptions")]
    public async Task<IActionResult> ListAssumptions(Guid? objectiveId)
    {
        var q = _db.StrategicAssumptions.AsNoTracking().AsQueryable();
        if (objectiveId is Guid o) q = q.Where(a => a.ObjectiveId == o);
        return Ok(await q.OrderByDescending(a => a.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("assumptions")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateAssumption(AssumptionRequest req)
    {
        var a = new StrategicAssumption { ThemeId = req.ThemeId, ObjectiveId = req.ObjectiveId, StatementEn = req.StatementEn, Basis = req.Basis, ValidationStatus = req.ValidationStatus.ToUpperInvariant(), OwnerEmployeeId = req.OwnerEmployeeId ?? (Me() == Guid.Empty ? null : Me()), ReviewDateUtc = req.ReviewDateUtc, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.StrategicAssumptions.Add(a);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/assumptions/{a.AssumptionId}", a);
    }

    [HttpPut("assumptions/{assumptionId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateAssumption(Guid assumptionId, AssumptionRequest req)
    {
        var a = await _db.StrategicAssumptions.FirstOrDefaultAsync(x => x.AssumptionId == assumptionId);
        if (a is null) return NotFound();
        a.StatementEn = req.StatementEn; a.Basis = req.Basis; a.ValidationStatus = req.ValidationStatus.ToUpperInvariant();
        a.OwnerEmployeeId = req.OwnerEmployeeId; a.ReviewDateUtc = req.ReviewDateUtc; a.ThemeId = req.ThemeId; a.ObjectiveId = req.ObjectiveId;
        await _db.SaveChangesAsync();
        return Ok(a);
    }

    [HttpDelete("assumptions/{assumptionId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteAssumption(Guid assumptionId)
    {
        var a = await _db.StrategicAssumptions.FirstOrDefaultAsync(x => x.AssumptionId == assumptionId);
        if (a is null) return NotFound();
        _db.StrategicAssumptions.Remove(a);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    public sealed class HypothesisRequest { public Guid ParentObjectiveId { get; set; } public Guid ChildObjectiveId { get; set; } public string StatementEn { get; set; } = ""; public string? AssumptionText { get; set; } public decimal ConfidencePct { get; set; } = 50m; public string EvidenceStatus { get; set; } = "UNTESTED"; public DateTimeOffset? ReviewDateUtc { get; set; } }

    [HttpGet("hypotheses")]
    public async Task<IActionResult> ListHypotheses(Guid? objectiveId)
    {
        var q = _db.CauseEffectHypothesiss.AsNoTracking().AsQueryable();
        if (objectiveId is Guid o) q = q.Where(h => h.ParentObjectiveId == o || h.ChildObjectiveId == o);
        return Ok(await q.OrderByDescending(h => h.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("hypotheses")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateHypothesis(HypothesisRequest req)
    {
        if (req.ParentObjectiveId == req.ChildObjectiveId) return BadRequest(new { error = "A hypothesis cannot link an objective to itself." });
        var h = new CauseEffectHypothesis { ParentObjectiveId = req.ParentObjectiveId, ChildObjectiveId = req.ChildObjectiveId, StatementEn = req.StatementEn, AssumptionText = req.AssumptionText, ConfidencePct = Math.Clamp(req.ConfidencePct, 0, 100), EvidenceStatus = req.EvidenceStatus.ToUpperInvariant(), ReviewDateUtc = req.ReviewDateUtc, CreatedByEmployeeId = Me() == Guid.Empty ? null : Me(), CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.CauseEffectHypothesiss.Add(h);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/hypotheses/{h.HypothesisId}", h);
    }

    [HttpPut("hypotheses/{hypothesisId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateHypothesis(Guid hypothesisId, HypothesisRequest req)
    {
        var h = await _db.CauseEffectHypothesiss.FirstOrDefaultAsync(x => x.HypothesisId == hypothesisId);
        if (h is null) return NotFound();
        if (req.ParentObjectiveId == req.ChildObjectiveId) return BadRequest(new { error = "A hypothesis cannot link an objective to itself." });
        h.ParentObjectiveId = req.ParentObjectiveId; h.ChildObjectiveId = req.ChildObjectiveId;
        h.StatementEn = req.StatementEn; h.AssumptionText = req.AssumptionText;
        h.ConfidencePct = Math.Clamp(req.ConfidencePct, 0, 100); h.EvidenceStatus = req.EvidenceStatus.ToUpperInvariant();
        h.ReviewDateUtc = req.ReviewDateUtc;
        await _db.SaveChangesAsync();
        return Ok(h);
    }

    [HttpDelete("hypotheses/{hypothesisId:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> DeleteHypothesis(Guid hypothesisId)
    {
        var h = await _db.CauseEffectHypothesiss.FirstOrDefaultAsync(x => x.HypothesisId == hypothesisId);
        if (h is null) return NotFound();
        _db.CauseEffectHypothesiss.Remove(h);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Governed metrics ----------
    public sealed class MetricDefinitionRequest { public string BusinessDefinitionEn { get; set; } = ""; public string? BusinessDefinitionAm { get; set; } public Guid? OwnerEmployeeId { get; set; } public Guid? StewardEmployeeId { get; set; } public string? SourceSystem { get; set; } public string? SourceField { get; set; } public string RefreshCadence { get; set; } = "MONTHLY"; public int RefreshSlaHours { get; set; } = 24; public string Classification { get; set; } = "OUTCOME"; public string? QualityRulesJson { get; set; } public string? LineageJson { get; set; } public string? UnitConversionJson { get; set; } public DateTimeOffset? ReviewDateUtc { get; set; } }

    [HttpGet("kpis/{kpiId:guid}/metric-definition")]
    public async Task<IActionResult> GetMetricDefinition(Guid kpiId)
    {
        var def = await _db.MetricDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.KpiId == kpiId);
        return def is null ? NotFound(new { error = "No metric definition for this KPI." }) : Ok(def);
    }

    [HttpPut("kpis/{kpiId:guid}/metric-definition")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpsertMetricDefinition(Guid kpiId, MetricDefinitionRequest req)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var def = await _db.MetricDefinitions.FirstOrDefaultAsync(d => d.KpiId == kpiId);
        if (def is null)
        {
            def = new MetricDefinition { KpiId = kpiId, CreatedAtUtc = DateTimeOffset.UtcNow };
            _db.MetricDefinitions.Add(def);
        }
        def.BusinessDefinitionEn = req.BusinessDefinitionEn; def.BusinessDefinitionAm = req.BusinessDefinitionAm;
        def.OwnerEmployeeId = req.OwnerEmployeeId; def.StewardEmployeeId = req.StewardEmployeeId;
        def.SourceSystem = req.SourceSystem; def.SourceField = req.SourceField;
        def.RefreshCadence = req.RefreshCadence.ToUpperInvariant(); def.RefreshSlaHours = Math.Max(0, req.RefreshSlaHours);
        def.Classification = req.Classification.ToUpperInvariant();
        def.QualityRulesJson = req.QualityRulesJson; def.LineageJson = req.LineageJson; def.UnitConversionJson = req.UnitConversionJson;
        def.ReviewDateUtc = req.ReviewDateUtc;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("MetricDefinition", def.MetricDefinitionId, "UPSERTED", _user.UserId, null, kpi.KpiCode, null);
        return Ok(def);
    }

    [HttpPost("kpis/{kpiId:guid}/metric-definition/certify")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CertifyMetricDefinition(Guid kpiId)
    {
        var def = await _db.MetricDefinitions.FirstOrDefaultAsync(d => d.KpiId == kpiId);
        if (def is null) return NotFound();
        def.IsCertified = true; def.CertifiedBy = _user.UserId; def.CertifiedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("MetricDefinition", def.MetricDefinitionId, "CERTIFIED", _user.UserId, null, def.BusinessDefinitionEn, null);
        return Ok(def);
    }

    public sealed class ScenarioRequest { public Guid? PeriodId { get; set; } public string ScenarioType { get; set; } = "COMMIT"; public decimal TargetValue { get; set; } public decimal? ConfidencePct { get; set; } public string? Assumption { get; set; } }

    [HttpGet("kpis/{kpiId:guid}/scenarios")]
    public async Task<IActionResult> ListScenarios(Guid kpiId)
        => Ok(await _db.KpiTargetScenarios.AsNoTracking().Where(s => s.KpiId == kpiId).OrderByDescending(s => s.CreatedAtUtc).ToListAsync());

    [HttpPost("kpis/{kpiId:guid}/scenarios")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateScenario(Guid kpiId, ScenarioRequest req)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var s = new KpiTargetScenario { KpiId = kpiId, PeriodId = req.PeriodId, ScenarioType = req.ScenarioType.ToUpperInvariant(), TargetValue = req.TargetValue, ConfidencePct = req.ConfidencePct, Assumption = req.Assumption, IsApproved = false, CreatedBy = _user.UserId ?? "system", CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.KpiTargetScenarios.Add(s);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/kpis/{kpiId}/scenarios/{s.ScenarioId}", s);
    }

    [HttpPost("scenarios/{scenarioId:guid}/approve")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ApproveScenario(Guid scenarioId)
    {
        var s = await _db.KpiTargetScenarios.FirstOrDefaultAsync(x => x.ScenarioId == scenarioId);
        if (s is null) return NotFound();
        s.IsApproved = true; s.ApprovedBy = _user.UserId; s.ApprovedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KpiTargetScenario", scenarioId, "APPROVED", _user.UserId, null, $"{s.ScenarioType} {s.TargetValue}", null);
        return Ok(s);
    }

    public sealed class ForecastRequest { public string Method { get; set; } = "LINEAR_TREND"; public Guid? PeriodId { get; set; } }

    [HttpPost("kpis/{kpiId:guid}/forecast")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateForecast(Guid kpiId, ForecastRequest req)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound();
        var period = req.PeriodId is Guid pid
            ? await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == pid)
            : await _db.FiscalPeriods.AsNoTracking().Where(p => p.PeriodType == "MONTHLY").OrderByDescending(p => p.SequenceNo).FirstOrDefaultAsync();
        if (period is null) return BadRequest(new { error = "No period available to forecast against." });

        var monthly = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == period.CycleId && p.PeriodType == "MONTHLY" && p.SequenceNo < period.SequenceNo)
            .OrderBy(p => p.SequenceNo).ToListAsync();
        var series = new List<(int Index, decimal Value)>();
        foreach (var mp in monthly)
        {
            var actual = await _db.PerformanceActuals.AsNoTracking()
                .Where(a => a.KpiId == kpiId && a.PeriodId == mp.PeriodId && a.RawActualValue != null)
                .OrderByDescending(a => a.ServerReceivedAtUtc).Select(a => a.RawActualValue).FirstOrDefaultAsync();
            if (actual.HasValue) series.Add((mp.SequenceNo, actual.Value));
        }
        if (series.Count == 0) return BadRequest(new { error = "No historical actuals to forecast from." });

        string method = (req.Method ?? "LINEAR_TREND").ToUpperInvariant();
        int futureIndex = period.SequenceNo;
        var result = method switch
        {
            "NAIVE_LAST" => ForecastingEngine.NaiveLast(series, futureIndex),
            "MOVING_AVERAGE" => ForecastingEngine.MovingAverage(series, futureIndex),
            _ => ForecastingEngine.LinearTrend(series, futureIndex)
        };
        var forecast = new KpiForecast
        {
            KpiId = kpiId, PeriodId = period.PeriodId, ForecastValue = result.Value, Method = result.Method,
            BacktestErrorPct = result.BacktestErrorPct,
            DetailJson = JsonSerializer.Serialize(new { slopePerPeriod = result.SlopePerPeriod, intercept = result.Intercept, points = series.Count, rag = ScoreBanding.Rag(kpi.AnnualTargetValue is decimal t && t != 0 ? result.Value / Math.Abs(t) * 100m : null) }),
            CreatedBy = _user.UserId ?? "system", GeneratedAtUtc = DateTimeOffset.UtcNow
        };
        _db.KpiForecasts.Add(forecast);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/kpis/{kpiId}/forecasts/{forecast.ForecastId}", forecast);
    }

    [HttpGet("kpis/{kpiId:guid}/forecasts")]
    public async Task<IActionResult> ListForecasts(Guid kpiId)
        => Ok(await _db.KpiForecasts.AsNoTracking().Where(f => f.KpiId == kpiId).OrderByDescending(f => f.GeneratedAtUtc).Take(50).ToListAsync());

    [HttpGet("data-quality/results")]
    public async Task<IActionResult> QualityResults(Guid? kpiId, string? status, string? rule, int take = 200)
    {
        var q = _db.DataQualityResults.AsNoTracking().AsQueryable();
        if (kpiId is Guid k) q = q.Where(r => r.KpiId == k);
        if (!string.IsNullOrEmpty(status)) q = q.Where(r => r.Status == status.ToUpperInvariant());
        if (!string.IsNullOrEmpty(rule)) q = q.Where(r => r.RuleName == rule);
        return Ok(await q.OrderByDescending(r => r.CheckedAtUtc).Take(Math.Clamp(take, 1, 1000)).ToListAsync());
    }

    // ---------- Enhanced strategy map (Phase 1) ----------
    [HttpGet("strategy-map-v2")]
    public async Task<IActionResult> StrategyMapV2(Guid cycleId, Guid? periodId)
    {
        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.DisplayOrder).ToListAsync();
        var themes = await _db.StrategicThemes.AsNoTracking().Where(t => t.CycleId == cycleId && t.Status == "ACTIVE").OrderBy(t => t.DisplayOrder).ToListAsync();
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId).ToListAsync();
        var links = await _db.ObjectiveCascadingLinks.AsNoTracking().Where(l => l.CycleId == cycleId).ToListAsync();
        var initiatives = await _db.StrategicInitiatives.AsNoTracking().Where(i => i.CycleId == cycleId).ToListAsync();
        var initiativeLinks = initLinksAll(initiatives);

        // Latest-snapshot KPI achievement per objective (avg of KPI line achievements).
        var snapQ = _db.ScorecardSnapshots.AsNoTracking().AsQueryable();
        if (periodId is Guid pid2) snapQ = snapQ.Where(s => s.PeriodId == pid2);
        var snaps = await snapQ.ToListAsync();
        var latestIds = snaps.GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First().SnapshotId).ToHashSet();
        var lines = await _db.SnapshotKpiLines.AsNoTracking()
            .Where(l => l.LineType == "KPI" && l.KpiId != null && latestIds.Contains(l.SnapshotId)).ToListAsync();
        var kpiObjective = await _db.KPIs.AsNoTracking().Select(k => new { k.KpiId, k.ObjectiveId }).ToDictionaryAsync(k => k.KpiId, k => k.ObjectiveId);
        var achievementByObjective = new Dictionary<Guid, decimal?>();
        foreach (var grp in lines.GroupBy(l => l.KpiId!.Value))
        {
            if (!kpiObjective.TryGetValue(grp.Key, out var objId)) continue;
            var vals = grp.Where(l => l.AchievementPct.HasValue).Select(l => l.AchievementPct!.Value).ToList();
            if (vals.Count == 0) continue;
            decimal avg = Math.Round(vals.Average(), 2);
            achievementByObjective[objId] = achievementByObjective.TryGetValue(objId, out var cur) && cur.HasValue
                ? Math.Round((cur.Value + avg) / 2m, 2) : avg;
        }
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId);
        return Ok(new
        {
            cycleId, periodId,
            perspectives = perspectives.Select(p => new { p.PerspectiveId, p.PerspectiveCode, p.NameEn, p.WeightPct }),
            themes = themes.Select(t => new { t.ThemeId, t.ThemeCode, t.NameEn, t.DisplayOrder }),
            objectives = objectives.Select(o =>
            {
                decimal? ach = achievementByObjective.TryGetValue(o.ObjectiveId, out var a) ? a : null;
                return new
                {
                    o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.PerspectiveId, o.OwnerUnitId, o.ThemeId, o.WeightPct, o.ApprovalStatus,
                    ownerUnitName = units.TryGetValue(o.OwnerUnitId, out var u) ? u.NameEn : "",
                    achievementPct = ach, rag = ScoreBanding.Rag(ach), ragColor = ScoreBanding.RagColor(ach)
                };
            }),
            links = links.Select(l => new { l.LinkId, l.ParentObjectiveId, l.ChildObjectiveId, l.CascadeMode, l.ApprovalStatus }),
            initiatives = initiatives.Select(i => new { i.InitiativeId, i.InitiativeCode, i.NameEn, i.ThemeId, i.Status, i.HealthStatus, i.Priority, i.ProgressPct, i.OwnerUnitId }),
            initiativeLinks = initiativeLinks.Select(l => new { l.LinkId, l.InitiativeId, l.ObjectiveId, l.KpiId, l.ContributionPct, l.LinkType }),
            hypothesisCount = await _db.CauseEffectHypothesiss.CountAsync(h => objectives.Select(o => o.ObjectiveId).Contains(h.ParentObjectiveId))
        });
    }

    private List<InitiativeObjectiveLink> initLinksAll(List<StrategicInitiative> initiatives)
    {
        var ids = initiatives.Select(i => i.InitiativeId).ToHashSet();
        return ids.Count == 0 ? new List<InitiativeObjectiveLink>()
            : _db.InitiativeObjectiveLinks.AsNoTracking().Where(l => ids.Contains(l.InitiativeId)).ToList();
    }

    // ---------- Reports: exports + subscriptions ----------
    public sealed class ExportExistingRequest { public string ReportCode { get; set; } = ""; public string Format { get; set; } = "CSV"; public string? ParametersJson { get; set; } }

    [HttpPost("enterprise/reports/exports")]
    public async Task<IActionResult> CreateEnterpriseExport(ExportExistingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ReportCode)) return BadRequest(new { error = "ReportCode is required." });
        var job = await _exports.ExecuteAsync(req.ReportCode, req.Format, req.ParametersJson, _user.UserId ?? "system");
        if (job.Status == "FAILED") return StatusCode(500, new { job.ExportId, job.Status, job.Error });
        return Accepted(new { job.ExportId, job.Status, job.ReportCode, job.Format, job.ArtifactBlobUri, job.ContentType, job.ArtifactSizeBytes, job.CompletedAtUtc });
    }

    [HttpGet("enterprise/reports/exports")]
    public async Task<IActionResult> ListExports(int take = 50)
    {
        var q = _db.ReportExportJobs.AsNoTracking().AsQueryable();
        if (!IsPeoplePrivileged && !_user.Roles.Contains("SystemAdmin")) q = q.Where(j => j.RequestedBy == _user.UserId);
        return Ok(await q.OrderByDescending(j => j.CreatedAtUtc).Take(Math.Clamp(take, 1, 200)).ToListAsync());
    }

    [HttpGet("enterprise/reports/exports/{exportId:guid}/download")]
    public async Task<IActionResult> DownloadExport(Guid exportId)
    {
        var job = await _db.ReportExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.ExportId == exportId);
        if (job is null) return NotFound();
        if (job.RequestedBy != _user.UserId && !IsPeoplePrivileged && !_user.Roles.Contains("SystemAdmin")) return ScopeForbidden();
        if (job.Status != "COMPLETED" || string.IsNullOrWhiteSpace(job.ArtifactBlobUri)) return Conflict(new { error = "Export artifact is not available." });
        var stream = await _storage.OpenReadAsync(job.ArtifactBlobUri);
        string ext = job.Format.Equals("XLSX", StringComparison.OrdinalIgnoreCase) ? "xlsx" : job.Format.Equals("CSV", StringComparison.OrdinalIgnoreCase) ? "csv" : "html";
        return File(stream, job.ContentType ?? "application/octet-stream", $"report-{job.ReportCode.ToLowerInvariant()}.{ext}");
    }

    public sealed class SubscriptionRequest { public string ReportCode { get; set; } = ""; public string Format { get; set; } = "CSV"; public string? ParametersJson { get; set; } public string ScheduleCron { get; set; } = "0 0 8 * * ?"; public string RecipientsJson { get; set; } = "[]"; public bool IsActive { get; set; } = true; }

    [HttpGet("enterprise/reports/subscriptions")]
    public async Task<IActionResult> ListSubscriptions()
    {
        var q = _db.ReportSubscriptions.AsNoTracking().AsQueryable();
        if (!_user.Roles.Contains("SystemAdmin")) q = q.Where(s => s.OwnerUserId == _user.UserId);
        return Ok(await q.OrderByDescending(s => s.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("enterprise/reports/subscriptions")]
    public async Task<IActionResult> CreateSubscription(SubscriptionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ReportCode)) return BadRequest(new { error = "ReportCode is required." });
        DateTimeOffset next;
        try { next = Job09ReportSubscriptions.NextAfter(req.ScheduleCron, DateTimeOffset.UtcNow); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
        var sub = new ReportSubscription { ReportCode = req.ReportCode.ToUpperInvariant(), Format = (req.Format ?? "CSV").ToUpperInvariant(), ParametersJson = req.ParametersJson, ScheduleCron = req.ScheduleCron, RecipientsJson = string.IsNullOrWhiteSpace(req.RecipientsJson) ? "[]" : req.RecipientsJson, IsActive = req.IsActive, NextRunAtUtc = next, OwnerUserId = _user.UserId ?? "system", CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.ReportSubscriptions.Add(sub);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/enterprise/reports/subscriptions/{sub.SubscriptionId}", sub);
    }

    [HttpPut("enterprise/reports/subscriptions/{subscriptionId:guid}")]
    public async Task<IActionResult> UpdateSubscription(Guid subscriptionId, SubscriptionRequest req)
    {
        var sub = await _db.ReportSubscriptions.FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId);
        if (sub is null) return NotFound();
        if (sub.OwnerUserId != _user.UserId && !_user.Roles.Contains("SystemAdmin")) return ScopeForbidden();
        DateTimeOffset next;
        try { next = Job09ReportSubscriptions.NextAfter(req.ScheduleCron, DateTimeOffset.UtcNow); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
        sub.ReportCode = req.ReportCode.ToUpperInvariant(); sub.Format = (req.Format ?? "CSV").ToUpperInvariant();
        sub.ParametersJson = req.ParametersJson; sub.ScheduleCron = req.ScheduleCron;
        sub.RecipientsJson = string.IsNullOrWhiteSpace(req.RecipientsJson) ? "[]" : req.RecipientsJson;
        sub.IsActive = req.IsActive; sub.NextRunAtUtc = next;
        await _db.SaveChangesAsync();
        return Ok(sub);
    }

    [HttpDelete("enterprise/reports/subscriptions/{subscriptionId:guid}")]
    public async Task<IActionResult> DeleteSubscription(Guid subscriptionId)
    {
        var sub = await _db.ReportSubscriptions.FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId);
        if (sub is null) return NotFound();
        if (sub.OwnerUserId != _user.UserId && !_user.Roles.Contains("SystemAdmin")) return ScopeForbidden();
        _db.ReportSubscriptions.Remove(sub);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Workflow definitions + form submissions (Phase 2 runtime) ----------
    public sealed class WorkflowDefinitionRequest { public string Code { get; set; } = ""; public string NameEn { get; set; } = ""; public string DefinitionJson { get; set; } = "[]"; public bool IsActive { get; set; } = true; public DateTimeOffset? EffectiveFromUtc { get; set; } }

    [HttpGet("workflow-definitions")]
    public async Task<IActionResult> ListWorkflowDefinitions()
        => Ok(await _db.WorkflowDefinitions.AsNoTracking().OrderByDescending(d => d.VersionNo).ToListAsync());

    [HttpPost("workflow-definitions")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateWorkflowDefinition(WorkflowDefinitionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code is required." });
        try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(req.DefinitionJson) ? "[]" : req.DefinitionJson); if (doc.RootElement.ValueKind != JsonValueKind.Array) return BadRequest(new { error = "DefinitionJson must be a JSON array of steps." }); }
        catch (JsonException ex) { return BadRequest(new { error = "DefinitionJson is not valid JSON.", details = ex.Message }); }
        int next = (await _db.WorkflowDefinitions.Where(d => d.Code == req.Code).MaxAsync(d => (int?)d.VersionNo) ?? 0) + 1;
        var def = new WorkflowDefinition { Code = req.Code, NameEn = req.NameEn, VersionNo = next, IsActive = req.IsActive, DefinitionJson = string.IsNullOrWhiteSpace(req.DefinitionJson) ? "[]" : req.DefinitionJson, EffectiveFromUtc = req.EffectiveFromUtc, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = _user.UserId };
        _db.WorkflowDefinitions.Add(def);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/workflow-definitions/{def.DefinitionId}", def);
    }

    public sealed class WorkflowStartRequest { public Guid DefinitionId { get; set; } public string EntityType { get; set; } = ""; public Guid EntityId { get; set; } public string? AssigneeUserId { get; set; } public string? WorkflowType { get; set; } }

    [HttpPost("workflows/start")]
    public async Task<IActionResult> StartWorkflow(WorkflowStartRequest req)
    {
        var def = await _db.WorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(d => d.DefinitionId == req.DefinitionId && d.IsActive);
        if (def is null) return BadRequest(new { error = "Active workflow definition not found." });
        JsonElement[] steps = Array.Empty<JsonElement>();
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(def.DefinitionJson) ? "[]" : def.DefinitionJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array) steps = doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToArray();
        }
        catch { return BadRequest(new { error = "Workflow definition JSON is invalid." }); }
        string firstCode = steps.Length > 0 && steps[0].ValueKind == JsonValueKind.Object && steps[0].TryGetProperty("code", out var c0) ? c0.GetString() ?? "STEP_1" : "STEP_1";
        int quorum = steps.Length > 0 && steps[0].TryGetProperty("quorum", out var qv) && qv.TryGetInt32(out var qn) && qn > 0 ? qn : 1;
        double? slaHours = steps.Length > 0 && steps[0].TryGetProperty("slaHours", out var sh) && sh.TryGetDouble(out var shv) ? shv : null;
        var now = DateTimeOffset.UtcNow;
        var instance = new WorkflowInstance
        {
            WorkflowInstanceId = Guid.NewGuid(), WorkflowType = string.IsNullOrWhiteSpace(req.WorkflowType) ? def.Code : req.WorkflowType,
            EntityType = req.EntityType, EntityId = req.EntityId, CurrentStepCode = firstCode, Status = "RUNNING",
            SubmittedByUserId = _user.UserId ?? "system", CurrentAssigneeUserId = req.AssigneeUserId,
            SlaDueAtUtc = slaHours.HasValue ? now.AddHours(slaHours.Value) : null,
            WorkflowDefinitionId = def.DefinitionId, StepIndex = 0, QuorumRequired = quorum, ApprovalsReceived = 0, EscalationLevel = 0,
            CorrelationId = Guid.NewGuid()
        };
        _db.WorkflowInstances.Add(instance);
        _db.WorkflowActionLogs.Add(new WorkflowActionLog { WorkflowInstanceId = instance.WorkflowInstanceId, ToStep = firstCode, Action = "STARTED", ActorUserId = _user.UserId ?? "system", CreatedAtUtc = now });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("WorkflowInstance", instance.WorkflowInstanceId, "WORKFLOW_STARTED", _user.UserId, null, def.Code, null);
        return Created($"/api/v1/workflows/{instance.WorkflowInstanceId}", instance);
    }

    public sealed class FormSubmitRequest { public string EntityType { get; set; } = ""; public Guid EntityId { get; set; } public string ValuesJson { get; set; } = "{}"; }

    [HttpPost("forms/{formTemplateId:guid}/submissions")]
    public async Task<IActionResult> SubmitForm(Guid formTemplateId, FormSubmitRequest req)
    {
        var template = await _db.FormTemplates.AsNoTracking().FirstOrDefaultAsync(f => f.FormTemplateId == formTemplateId);
        if (template is null) return NotFound();
        var errors = new List<string>();
        JsonElement values = default; bool parsed = false;
        try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(req.ValuesJson) ? "{}" : req.ValuesJson); values = doc.RootElement.Clone(); parsed = values.ValueKind == JsonValueKind.Object; }
        catch { errors.Add("ValuesJson is not valid JSON."); }
        if (parsed)
        {
            try
            {
                using var tdoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(template.DefinitionJson) ? "[]" : template.DefinitionJson);
                if (tdoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var field in tdoc.RootElement.EnumerateArray())
                    {
                        if (field.ValueKind != JsonValueKind.Object) continue;
                        string? name = field.TryGetProperty("name", out var nv) && nv.ValueKind == JsonValueKind.String ? nv.GetString() : null;
                        bool required = field.TryGetProperty("required", out var rv) && rv.ValueKind == JsonValueKind.True;
                        if (name is null || !required) continue;
                        if (!values.TryGetProperty(name, out var v) || v.ValueKind == JsonValueKind.Null || (v.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(v.GetString())))
                            errors.Add($"Field '{name}' is required.");
                    }
                }
            }
            catch { errors.Add("Form template definition is invalid JSON."); }
        }
        var submission = new FormSubmission
        {
            FormTemplateId = formTemplateId, EntityType = req.EntityType, EntityId = req.EntityId,
            SubmittedByUserId = _user.UserId ?? "system", ValuesJson = req.ValuesJson,
            Status = errors.Count == 0 ? "VALIDATED" : "SUBMITTED",
            ValidationErrorsJson = errors.Count == 0 ? null : JsonSerializer.Serialize(errors),
            SubmittedAtUtc = DateTimeOffset.UtcNow
        };
        _db.FormSubmissions.Add(submission);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("FormSubmission", submission.SubmissionId, "SUBMITTED", _user.UserId, null, submission.Status, null);
        return Created($"/api/v1/forms/{formTemplateId}/submissions/{submission.SubmissionId}", submission);
    }

    [HttpGet("forms/submissions")]
    public async Task<IActionResult> ListFormSubmissions(string entityType, Guid entityId)
        => Ok(await _db.FormSubmissions.AsNoTracking().Where(s => s.EntityType == entityType && s.EntityId == entityId).OrderByDescending(s => s.SubmittedAtUtc).ToListAsync());

    // ---------- IDP / development / learning / certifications ----------
    public sealed class IdpRequest { public Guid EmployeeId { get; set; } public Guid? PeriodId { get; set; } public string TitleEn { get; set; } = ""; public Guid? ManagerEmployeeId { get; set; } }

    [HttpGet("idps")]
    public async Task<IActionResult> ListIdps(Guid employeeId)
    {
        if (!await CanAccessEmployeeAsync(employeeId)) return ScopeForbidden();
        return Ok(await _db.IndividualDevelopmentPlans.AsNoTracking().Where(p => p.EmployeeId == employeeId).OrderByDescending(p => p.CreatedAtUtc).ToListAsync());
    }

    [HttpPost("idps")]
    public async Task<IActionResult> CreateIdp(IdpRequest req)
    {
        if (!await CanAccessEmployeeAsync(req.EmployeeId)) return ScopeForbidden();
        var plan = new IndividualDevelopmentPlan { EmployeeId = req.EmployeeId, PeriodId = req.PeriodId, TitleEn = req.TitleEn, Status = "ACTIVE", ProgressPct = 0, ManagerEmployeeId = req.ManagerEmployeeId ?? (Me() == Guid.Empty ? null : Me()), CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.IndividualDevelopmentPlans.Add(plan);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/idps/{plan.PlanId}", plan);
    }

    public sealed class DevelopmentGoalRequest { public string TitleEn { get; set; } = ""; public Guid? CompetencyItemId { get; set; } public string GoalType { get; set; } = "SKILL"; public decimal TargetValue { get; set; } public decimal CurrentValue { get; set; } public DateTimeOffset? DueDateUtc { get; set; } public string Status { get; set; } = "OPEN"; }

    [HttpGet("idps/{planId:guid}/goals")]
    public async Task<IActionResult> ListDevelopmentGoals(Guid planId)
    {
        var plan = await _db.IndividualDevelopmentPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId);
        if (plan is null) return NotFound();
        if (!await CanAccessEmployeeAsync(plan.EmployeeId)) return ScopeForbidden();
        return Ok(await _db.DevelopmentGoals.AsNoTracking().Where(g => g.PlanId == planId).OrderBy(g => g.TitleEn).ToListAsync());
    }

    [HttpPost("idps/{planId:guid}/goals")]
    public async Task<IActionResult> CreateDevelopmentGoal(Guid planId, DevelopmentGoalRequest req)
    {
        var plan = await _db.IndividualDevelopmentPlans.FirstOrDefaultAsync(p => p.PlanId == planId);
        if (plan is null) return NotFound();
        if (!await CanAccessEmployeeAsync(plan.EmployeeId)) return ScopeForbidden();
        var computed = req.TargetValue == 0m ? 0m : Math.Clamp(req.CurrentValue / req.TargetValue * 100m, 0, 100);
        var goal = new DevelopmentGoal { PlanId = planId, TitleEn = req.TitleEn, CompetencyItemId = req.CompetencyItemId, GoalType = req.GoalType.ToUpperInvariant(), TargetValue = req.TargetValue, CurrentValue = req.CurrentValue, ProgressPct = req.Status == "COMPLETED" ? 100m : computed, DueDateUtc = req.DueDateUtc, Status = req.Status.ToUpperInvariant() };
        if (goal.Status == "COMPLETED") goal.CurrentValue = req.TargetValue;
        _db.DevelopmentGoals.Add(goal);
        await _db.SaveChangesAsync();
        await RecomputeIdpProgressAsync(plan);
        return Created($"/api/v1/idps/{planId}/goals/{goal.GoalId}", goal);
    }

    [HttpPut("idps/{planId:guid}/goals/{goalId:guid}")]
    public async Task<IActionResult> UpdateDevelopmentGoal(Guid planId, Guid goalId, DevelopmentGoalRequest req)
    {
        var goal = await _db.DevelopmentGoals.FirstOrDefaultAsync(g => g.GoalId == goalId && g.PlanId == planId);
        if (goal is null) return NotFound();
        var plan = await _db.IndividualDevelopmentPlans.FirstOrDefaultAsync(p => p.PlanId == planId);
        if (plan is not null && !await CanAccessEmployeeAsync(plan.EmployeeId)) return ScopeForbidden();
        goal.TitleEn = req.TitleEn; goal.CompetencyItemId = req.CompetencyItemId; goal.GoalType = req.GoalType.ToUpperInvariant();
        goal.TargetValue = req.TargetValue; goal.CurrentValue = req.CurrentValue; goal.DueDateUtc = req.DueDateUtc; goal.Status = req.Status.ToUpperInvariant();
        goal.ProgressPct = goal.Status == "COMPLETED" ? 100m : (req.TargetValue == 0m ? 0m : Math.Clamp(req.CurrentValue / req.TargetValue * 100m, 0, 100));
        if (goal.Status == "COMPLETED") goal.CurrentValue = req.TargetValue;
        await _db.SaveChangesAsync();
        if (plan is not null) await RecomputeIdpProgressAsync(plan);
        return Ok(goal);
    }

    private async Task RecomputeIdpProgressAsync(IndividualDevelopmentPlan plan)
    {
        var goals = await _db.DevelopmentGoals.AsNoTracking().Where(g => g.PlanId == plan.PlanId).ToListAsync();
        plan.ProgressPct = goals.Count == 0 ? 0m : Math.Round(goals.Average(g => g.ProgressPct), 2);
        await _db.SaveChangesAsync();
    }

    public sealed class LearningRequest { public Guid EmployeeId { get; set; } public Guid? DevelopmentGoalId { get; set; } public string TitleEn { get; set; } = ""; public string Provider { get; set; } = "INTERNAL"; public string? ExternalCourseId { get; set; } public DateTimeOffset? DueDateUtc { get; set; } public decimal CompletionPct { get; set; } public decimal? ScorePct { get; set; } public string Status { get; set; } = "ASSIGNED"; }

    [HttpGet("learning")]
    public async Task<IActionResult> ListLearning(Guid employeeId)
    {
        if (!await CanAccessEmployeeAsync(employeeId)) return ScopeForbidden();
        return Ok(await _db.LearningAssignments.AsNoTracking().Where(l => l.EmployeeId == employeeId).OrderByDescending(l => l.DueDateUtc).ToListAsync());
    }

    [HttpPost("learning")]
    public async Task<IActionResult> CreateLearning(LearningRequest req)
    {
        if (!await CanAccessEmployeeAsync(req.EmployeeId)) return ScopeForbidden();
        var item = new LearningAssignment { EmployeeId = req.EmployeeId, DevelopmentGoalId = req.DevelopmentGoalId, TitleEn = req.TitleEn, Provider = req.Provider.ToUpperInvariant(), ExternalCourseId = req.ExternalCourseId, DueDateUtc = req.DueDateUtc, CompletionPct = Math.Clamp(req.CompletionPct, 0, 100), ScorePct = req.ScorePct, Status = req.Status.ToUpperInvariant() };
        if (item.Status == "COMPLETED") { item.CompletionPct = 100m; item.CompletedAtUtc = DateTimeOffset.UtcNow; }
        _db.LearningAssignments.Add(item);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/learning/{item.AssignmentId}", item);
    }

    [HttpPut("learning/{assignmentId:guid}")]
    public async Task<IActionResult> UpdateLearning(Guid assignmentId, LearningRequest req)
    {
        var item = await _db.LearningAssignments.FirstOrDefaultAsync(l => l.AssignmentId == assignmentId);
        if (item is null) return NotFound();
        if (!await CanAccessEmployeeAsync(item.EmployeeId)) return ScopeForbidden();
        item.TitleEn = req.TitleEn; item.Provider = req.Provider.ToUpperInvariant(); item.ExternalCourseId = req.ExternalCourseId;
        item.DueDateUtc = req.DueDateUtc; item.CompletionPct = Math.Clamp(req.CompletionPct, 0, 100); item.ScorePct = req.ScorePct; item.Status = req.Status.ToUpperInvariant();
        if (item.Status == "COMPLETED") { item.CompletionPct = 100m; item.CompletedAtUtc ??= DateTimeOffset.UtcNow; }
        else item.CompletedAtUtc = null;
        await _db.SaveChangesAsync();
        return Ok(item);
    }

    public sealed class CertificationRequest { public Guid EmployeeId { get; set; } public string NameEn { get; set; } = ""; public string Issuer { get; set; } = ""; public DateTimeOffset IssuedAtUtc { get; set; } public DateTimeOffset? ExpiresAtUtc { get; set; } public string? CredentialRef { get; set; } public string Status { get; set; } = "ACTIVE"; }

    [HttpGet("certifications")]
    public async Task<IActionResult> ListCertifications(Guid employeeId)
    {
        if (!await CanAccessEmployeeAsync(employeeId)) return ScopeForbidden();
        return Ok(await _db.CertificationRecords.AsNoTracking().Where(c => c.EmployeeId == employeeId).OrderByDescending(c => c.IssuedAtUtc).ToListAsync());
    }

    [HttpPost("certifications")]
    public async Task<IActionResult> CreateCertification(CertificationRequest req)
    {
        if (!await CanAccessEmployeeAsync(req.EmployeeId)) return ScopeForbidden();
        var cert = new CertificationRecord { EmployeeId = req.EmployeeId, NameEn = req.NameEn, Issuer = req.Issuer, IssuedAtUtc = req.IssuedAtUtc, ExpiresAtUtc = req.ExpiresAtUtc, CredentialRef = req.CredentialRef, Status = req.ExpiresAtUtc is DateTimeOffset exp && exp < DateTimeOffset.UtcNow ? "EXPIRED" : req.Status.ToUpperInvariant() };
        _db.CertificationRecords.Add(cert);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/certifications/{cert.CertificationId}", cert);
    }

    [HttpPut("certifications/{certificationId:guid}")]
    public async Task<IActionResult> UpdateCertification(Guid certificationId, CertificationRequest req)
    {
        var cert = await _db.CertificationRecords.FirstOrDefaultAsync(c => c.CertificationId == certificationId);
        if (cert is null) return NotFound();
        if (!await CanAccessEmployeeAsync(cert.EmployeeId)) return ScopeForbidden();
        cert.NameEn = req.NameEn; cert.Issuer = req.Issuer; cert.IssuedAtUtc = req.IssuedAtUtc; cert.ExpiresAtUtc = req.ExpiresAtUtc;
        cert.CredentialRef = req.CredentialRef; cert.Status = req.Status.ToUpperInvariant();
        await _db.SaveChangesAsync();
        return Ok(cert);
    }

    // ---------- Compensation cycles + pay equity (Phase 2) ----------
    public sealed class CompensationCycleRequest { public Guid PeriodId { get; set; } public string NameEn { get; set; } = ""; public decimal BudgetAmount { get; set; } public string CurrencyCode { get; set; } = "ETB"; }

    [HttpGet("compensation-cycles")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> ListCompensationCycles()
        => Ok(await _db.CompensationCycles.AsNoTracking().OrderByDescending(c => c.CreatedAtUtc).ToListAsync());

    [HttpPost("compensation-cycles")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> CreateCompensationCycle(CompensationCycleRequest req)
    {
        var cycle = new CompensationCycle { PeriodId = req.PeriodId, NameEn = req.NameEn, BudgetAmount = req.BudgetAmount, CurrencyCode = req.CurrencyCode, Status = "OPEN", CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.CompensationCycles.Add(cycle);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("CompensationCycle", cycle.CycleId, "CREATED", _user.UserId, null, cycle.NameEn, null);
        return Created($"/api/v1/compensation-cycles/{cycle.CycleId}", cycle);
    }

    [HttpPut("compensation-cycles/{compCycleId:guid}")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> UpdateCompensationCycle(Guid compCycleId, CompensationCycleRequest req)
    {
        var cycle = await _db.CompensationCycles.FirstOrDefaultAsync(c => c.CycleId == compCycleId);
        if (cycle is null) return NotFound();
        cycle.NameEn = req.NameEn; cycle.BudgetAmount = req.BudgetAmount; cycle.CurrencyCode = req.CurrencyCode;
        await _db.SaveChangesAsync();
        return Ok(cycle);
    }

    [HttpPost("compensation-cycles/{compCycleId:guid}/status")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> SetCompensationCycleStatus(Guid compCycleId, string status)
    {
        var cycle = await _db.CompensationCycles.FirstOrDefaultAsync(c => c.CycleId == compCycleId);
        if (cycle is null) return NotFound();
        string s = (status ?? "").ToUpperInvariant();
        if (s is not ("DRAFT" or "OPEN" or "APPROVED" or "PAID" or "CLOSED")) return BadRequest(new { error = $"Invalid compensation cycle status '{status}'." });
        cycle.Status = s;
        if (s == "APPROVED") { cycle.ApprovedBy = _user.UserId; cycle.ApprovedAtUtc = DateTimeOffset.UtcNow; }
        await _db.SaveChangesAsync();
        return Ok(cycle);
    }

    public sealed class PayEquityRequest { public Dictionary<Guid, decimal>? Salaries { get; set; } }

    [HttpPost("compensation/pay-equity/run")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> RunPayEquity(PayEquityRequest? req)
    {
        // Salaries: explicit map wins; otherwise latest CompensationReview.CurrentSalary per employee.
        var salaries = new Dictionary<Guid, decimal>();
        if (req?.Salaries is { Count: > 0 }) salaries = req.Salaries;
        else
        {
            var reviews = await _db.CompensationReviews.AsNoTracking().Where(c => c.CurrentSalary != null)
                .OrderByDescending(c => c.CreatedAtUtc).ToListAsync();
            foreach (var r in reviews) if (!salaries.ContainsKey(r.EmployeeId)) salaries[r.EmployeeId] = r.CurrentSalary!.Value;
        }
        if (salaries.Count == 0) return BadRequest(new { error = "No salaries available (supply Salaries map or run compensation calculation first)." });

        var employees = await _db.Employees.AsNoTracking()
            .Where(e => salaries.Keys.Contains(e.EmployeeId)).Select(e => new { e.EmployeeId, e.GradeCode }).ToListAsync();
        var byGrade = employees.GroupBy(e => e.GradeCode ?? "(none)")
            .ToDictionary(g => g.Key, g => g.Select(x => salaries[x.EmployeeId]).OrderBy(v => v).ToList());
        var now = DateTimeOffset.UtcNow;
        int within = 0, review = 0, high = 0;
        foreach (var emp in employees)
        {
            string grade = emp.GradeCode ?? "(none)";
            var pool = byGrade[grade];
            decimal median = pool.Count % 2 == 1 ? pool[pool.Count / 2] : (pool[pool.Count / 2 - 1] + pool[pool.Count / 2]) / 2m;
            decimal salary = salaries[emp.EmployeeId];
            decimal gap = median == 0m ? 0m : Math.Round((salary - median) / median * 100m, 2);
            string band = Math.Abs(gap) <= 5m ? "WITHIN" : Math.Abs(gap) <= 10m ? "REVIEW" : "HIGH";
            if (band == "WITHIN") within++; else if (band == "REVIEW") review++; else high++;
            _db.PayEquityFindings.Add(new PayEquityFinding { EmployeeId = emp.EmployeeId, GradeCode = grade, Salary = salary, GradeMedianSalary = median, GapPct = gap, RiskBand = band, AnalyzedAtUtc = now });
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("PayEquityFinding", null, "PAY_EQUITY_RUN", _user.UserId, null, $"{{\"employees\":{employees.Count},\"within\":{within},\"review\":{review},\"high\":{high}}}", null);
        return Ok(new { analyzedAtUtc = now, employees = employees.Count, within, review, high, grades = byGrade.Keys.Count });
    }

    [HttpGet("compensation/pay-equity/findings")]
    [Authorize(Policy = EpmsPolicies.CompensationManage)]
    public async Task<IActionResult> PayEquityFindings(int take = 200)
        => Ok(await _db.PayEquityFindings.AsNoTracking().OrderByDescending(f => f.AnalyzedAtUtc).Take(Math.Clamp(take, 1, 1000)).ToListAsync());

    // ---------- Survey invitations (token responses) ----------
    public sealed class InviteRequest { public List<Guid> EmployeeIds { get; set; } = new(); }

    [HttpPost("surveys/{surveyId:guid}/invite")]
    public async Task<IActionResult> InviteSurvey(Guid surveyId, InviteRequest req)
    {
        var survey = await _db.EngagementSurveys.FirstOrDefaultAsync(s => s.SurveyId == surveyId);
        if (survey is null) return NotFound();
        if (!(_user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector" or "Manager" or "BranchManager") || survey.CreatedBy == _user.UserId))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only HR/planning/managers or the survey creator may invite respondents." });
        var issued = new List<object>();
        var now = DateTimeOffset.UtcNow;
        foreach (var empId in req.EmployeeIds.Distinct())
        {
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            _db.SurveyInvitations.Add(new SurveyInvitation { SurveyId = surveyId, EmployeeId = empId, ResponseTokenHash = HashOf(token), SentAtUtc = now, ReminderCount = 0, Status = "SENT" });
            issued.Add(new { employeeId = empId, token });
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("EngagementSurvey", surveyId, "INVITATIONS_ISSUED", _user.UserId, null, $"{issued.Count} invitations", null);
        return Ok(new { invited = issued.Count, invitations = issued, note = "Tokens are shown once; store/distribute them securely. Only SHA-256 hashes are persisted." });
    }

    public sealed class TokenResponseRequest { public string Token { get; set; } = ""; public List<AnswerItem> Answers { get; set; } = new(); public sealed class AnswerItem { public Guid QuestionId { get; set; } public decimal? RatingValue { get; set; } public string? TextAnswer { get; set; } } }

    [HttpPost("surveys/{surveyId:guid}/respond-token")]
    public async Task<IActionResult> RespondByToken(Guid surveyId, TokenResponseRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Token)) return BadRequest(new { error = "Token is required." });
        string hash = HashOf(req.Token.Trim());
        var invitation = await _db.SurveyInvitations.FirstOrDefaultAsync(i => i.SurveyId == surveyId && i.ResponseTokenHash == hash);
        if (invitation is null) return Unauthorized(new { error = "Invalid response token." });
        if (invitation.Status == "RESPONDED") return Conflict(new { error = "This invitation has already been used to respond." });
        var survey = await _db.EngagementSurveys.AsNoTracking().FirstOrDefaultAsync(s => s.SurveyId == surveyId);
        if (survey is null || survey.Status != "OPEN") return BadRequest(new { error = "Survey is not open." });
        foreach (var a in req.Answers)
            _db.SurveyResponses.Add(new SurveyResponse { SurveyId = surveyId, QuestionId = a.QuestionId, RespondentHash = hash, RatingValue = a.RatingValue, TextAnswer = a.TextAnswer, SubmittedAtUtc = DateTimeOffset.UtcNow });
        invitation.Status = "RESPONDED"; invitation.RespondedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(new { accepted = req.Answers.Count, invitationMarked = "RESPONDED" });
    }

    [HttpGet("surveys/{surveyId:guid}/invitations")]
    public async Task<IActionResult> ListInvitations(Guid surveyId)
    {
        var survey = await _db.EngagementSurveys.AsNoTracking().FirstOrDefaultAsync(s => s.SurveyId == surveyId);
        if (survey is null) return NotFound();
        if (!(_user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector") || survey.CreatedBy == _user.UserId))
            return ScopeForbidden();
        return Ok(await _db.SurveyInvitations.AsNoTracking().Where(i => i.SurveyId == surveyId).OrderByDescending(i => i.SentAtUtc).ToListAsync());
    }

    // ---------- Collaboration comments ----------
    public sealed class CommentRequest { public string EntityType { get; set; } = ""; public Guid EntityId { get; set; } public string Body { get; set; } = ""; public Guid? ParentCommentId { get; set; } public List<string>? MentionUserIds { get; set; } }

    [HttpGet("collaboration/comments")]
    public async Task<IActionResult> ListComments(string entityType, Guid entityId)
        => Ok(await _db.CollaborationComments.AsNoTracking().Where(c => c.EntityType == entityType && c.EntityId == entityId).OrderBy(c => c.CreatedAtUtc).ToListAsync());

    [HttpPost("collaboration/comments")]
    public async Task<IActionResult> CreateComment(CommentRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Body)) return BadRequest(new { error = "Body is required." });
        var comment = new CollaborationComment
        {
            EntityType = req.EntityType, EntityId = req.EntityId, ParentCommentId = req.ParentCommentId,
            AuthorUserId = _user.UserId ?? "system", Body = req.Body,
            MentionUserIdsJson = req.MentionUserIds is { Count: > 0 } ? JsonSerializer.Serialize(req.MentionUserIds) : null,
            IsResolved = false, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.CollaborationComments.Add(comment);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/collaboration/comments/{comment.CommentId}", comment);
    }

    [HttpPut("collaboration/comments/{commentId:guid}")]
    public async Task<IActionResult> UpdateComment(Guid commentId, [FromBody] CommentRequest req)
    {
        var comment = await _db.CollaborationComments.FirstOrDefaultAsync(c => c.CommentId == commentId);
        if (comment is null) return NotFound();
        if (comment.AuthorUserId != _user.UserId && !_user.Roles.Contains("SystemAdmin")) return ScopeForbidden();
        comment.Body = req.Body;
        await _db.SaveChangesAsync();
        return Ok(comment);
    }

    public sealed class ResolveCommentRequest { public bool IsResolved { get; set; } = true; }

    [HttpPost("collaboration/comments/{commentId:guid}/resolve")]
    public async Task<IActionResult> ResolveComment(Guid commentId, ResolveCommentRequest req)
    {
        var comment = await _db.CollaborationComments.FirstOrDefaultAsync(c => c.CommentId == commentId);
        if (comment is null) return NotFound();
        comment.IsResolved = req.IsResolved;
        await _db.SaveChangesAsync();
        return Ok(comment);
    }

    [HttpDelete("collaboration/comments/{commentId:guid}")]
    public async Task<IActionResult> DeleteComment(Guid commentId)
    {
        var comment = await _db.CollaborationComments.FirstOrDefaultAsync(c => c.CommentId == commentId);
        if (comment is null) return NotFound();
        if (comment.AuthorUserId != _user.UserId && !_user.Roles.Contains("SystemAdmin")) return ScopeForbidden();
        _db.CollaborationComments.Remove(comment);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Preferences / saved views / widgets ----------
    public sealed class NotificationPreferenceRequest { public string Category { get; set; } = "ALL"; public bool InAppEnabled { get; set; } = true; public bool EmailEnabled { get; set; } = true; public bool SmsEnabled { get; set; } = false; }

    [HttpGet("preferences/notifications")]
    public async Task<IActionResult> MyNotificationPreferences()
        => Ok(await _db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == _user.UserId).ToListAsync());

    [HttpPut("preferences/notifications")]
    public async Task<IActionResult> SetNotificationPreference(NotificationPreferenceRequest req)
    {
        string userId = _user.UserId ?? "";
        string category = (req.Category ?? "ALL").ToUpperInvariant();
        var pref = await _db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId && p.Category == category);
        if (pref is null)
        {
            pref = new NotificationPreference { UserId = userId, Category = category };
            _db.NotificationPreferences.Add(pref);
        }
        pref.InAppEnabled = req.InAppEnabled; pref.EmailEnabled = req.EmailEnabled; pref.SmsEnabled = req.SmsEnabled;
        await _db.SaveChangesAsync();
        return Ok(pref);
    }

    public sealed class SavedViewRequest { public string PageKey { get; set; } = ""; public string NameEn { get; set; } = ""; public string StateJson { get; set; } = "{}"; public bool IsDefault { get; set; } }

    [HttpGet("saved-views")]
    public async Task<IActionResult> ListSavedViews(string? pageKey)
    {
        var q = _db.SavedViews.AsNoTracking().Where(v => v.UserId == _user.UserId);
        if (!string.IsNullOrEmpty(pageKey)) q = q.Where(v => v.PageKey == pageKey);
        return Ok(await q.OrderByDescending(v => v.IsDefault).ThenBy(v => v.NameEn).ToListAsync());
    }

    [HttpPost("saved-views")]
    public async Task<IActionResult> CreateSavedView(SavedViewRequest req)
    {
        if (req.IsDefault)
        {
            var others = await _db.SavedViews.Where(v => v.UserId == _user.UserId && v.PageKey == req.PageKey && v.IsDefault).ToListAsync();
            foreach (var o in others) o.IsDefault = false;
        }
        var view = new SavedView { UserId = _user.UserId ?? "", PageKey = req.PageKey, NameEn = req.NameEn, StateJson = req.StateJson, IsDefault = req.IsDefault, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.SavedViews.Add(view);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/saved-views/{view.ViewId}", view);
    }

    [HttpPut("saved-views/{viewId:guid}")]
    public async Task<IActionResult> UpdateSavedView(Guid viewId, SavedViewRequest req)
    {
        var view = await _db.SavedViews.FirstOrDefaultAsync(v => v.ViewId == viewId);
        if (view is null) return NotFound();
        if (view.UserId != _user.UserId) return ScopeForbidden();
        if (req.IsDefault)
        {
            var others = await _db.SavedViews.Where(v => v.UserId == _user.UserId && v.PageKey == req.PageKey && v.IsDefault && v.ViewId != viewId).ToListAsync();
            foreach (var o in others) o.IsDefault = false;
        }
        view.NameEn = req.NameEn; view.StateJson = req.StateJson; view.IsDefault = req.IsDefault;
        await _db.SaveChangesAsync();
        return Ok(view);
    }

    [HttpDelete("saved-views/{viewId:guid}")]
    public async Task<IActionResult> DeleteSavedView(Guid viewId)
    {
        var view = await _db.SavedViews.FirstOrDefaultAsync(v => v.ViewId == viewId);
        if (view is null) return NotFound();
        if (view.UserId != _user.UserId) return ScopeForbidden();
        _db.SavedViews.Remove(view);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    public sealed class WidgetRequest { public string WidgetCode { get; set; } = ""; public string? SettingsJson { get; set; } public int DisplayOrder { get; set; } public bool IsVisible { get; set; } = true; }

    [HttpGet("dashboard-widgets")]
    public async Task<IActionResult> MyWidgets()
        => Ok(await _db.DashboardWidgetConfigs.AsNoTracking().Where(w => w.UserId == _user.UserId).OrderBy(w => w.DisplayOrder).ToListAsync());

    [HttpPost("dashboard-widgets")]
    public async Task<IActionResult> UpsertWidget(WidgetRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.WidgetCode)) return BadRequest(new { error = "WidgetCode is required." });
        var widget = await _db.DashboardWidgetConfigs.FirstOrDefaultAsync(w => w.UserId == _user.UserId && w.WidgetCode == req.WidgetCode);
        if (widget is null)
        {
            widget = new DashboardWidgetConfig { UserId = _user.UserId ?? "", WidgetCode = req.WidgetCode };
            _db.DashboardWidgetConfigs.Add(widget);
        }
        widget.SettingsJson = req.SettingsJson; widget.DisplayOrder = req.DisplayOrder; widget.IsVisible = req.IsVisible;
        await _db.SaveChangesAsync();
        return Ok(widget);
    }

    // ---------- Global search + lookups ----------
    [HttpGet("search")]
    public async Task<IActionResult> GlobalSearch(string q, Guid? perspectiveId = null, int take = 10)
    {
        take = Math.Clamp(take, 1, 50);
        if (string.IsNullOrWhiteSpace(q)) return Ok(new { employees = Array.Empty<object>(), units = Array.Empty<object>(), objectives = Array.Empty<object>(), kpis = Array.Empty<object>() });
        string term = q.Trim();
        var employeesQ = _db.Employees.AsNoTracking().Where(e => e.FullNameEn.Contains(term) || e.HrExternalId.Contains(term) || (e.Email != null && e.Email.Contains(term)));
        if (!Exempt)
        {
            Guid? self = _user.EmployeeId;
            if (self is Guid sid) employeesQ = employeesQ.Where(e => e.EmployeeId == sid);
            else employeesQ = employeesQ.Where(e => false);
        }
        var employees = await employeesQ.OrderBy(e => e.FullNameEn).Take(take)
            .Select(e => new { e.EmployeeId, e.FullNameEn, e.HrExternalId, e.Email, e.PrimaryUnitId }).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.NameEn.Contains(term) || u.UnitCode.Contains(term)).OrderBy(u => u.UnitCode).Take(take)
            .Select(u => new { u.UnitId, u.UnitCode, u.NameEn, u.LevelStage }).ToListAsync();
        var perspNames = await _db.Perspectives.AsNoTracking().ToDictionaryAsync(p => p.PerspectiveId, p => p.NameEn);
        var objQ = _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.TitleEn.Contains(term) || o.ObjectiveCode.Contains(term));
        if (perspectiveId is Guid fpid && fpid != Guid.Empty) objQ = objQ.Where(o => o.PerspectiveId == fpid);
        var objRows = await objQ.OrderBy(o => o.ObjectiveCode).Take(take)
            .Select(o => new { o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.OwnerUnitId, o.PerspectiveId }).ToListAsync();
        var objectives = objRows.Select(o => new
        {
            o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.OwnerUnitId, o.PerspectiveId,
            perspectiveName = perspNames.TryGetValue(o.PerspectiveId, out var pn) ? pn : ""
        }).ToList();
        var kpiQ = _db.KPIs.AsNoTracking()
            .Where(k => k.NameEn.Contains(term) || k.KpiCode.Contains(term));
        if (perspectiveId is Guid kpid && kpid != Guid.Empty)
        {
            var objIdsInPersp = _db.StrategicObjectives.AsNoTracking().Where(o => o.PerspectiveId == kpid).Select(o => o.ObjectiveId);
            kpiQ = kpiQ.Where(k => k.PerspectiveId == kpid || objIdsInPersp.Contains(k.ObjectiveId));
        }
        var kpiRows = await kpiQ.OrderBy(k => k.KpiCode).Take(take)
            .Select(k => new { k.KpiId, k.KpiCode, k.NameEn, k.ObjectiveId, k.PerspectiveId }).ToListAsync();
        var kpis = kpiRows.Select(k => new
        {
            k.KpiId, k.KpiCode, k.NameEn, k.ObjectiveId, k.PerspectiveId,
            perspectiveName = k.PerspectiveId is Guid p && perspNames.TryGetValue(p, out var pn) ? pn : ""
        }).ToList();
        return Ok(new { employees, units, objectives, kpis });
    }

    [HttpGet("lookups/{kind}")]
    public async Task<IActionResult> Lookup(string kind, Guid? parentId, Guid? perspectiveId = null, Guid? cycleId = null)
    {
        switch ((kind ?? "").ToLowerInvariant())
        {
            case "cycles":
                return Ok(await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.StartDateUtc)
                    .Select(c => new { id = c.CycleId, label = c.FiscalYearLabel, code = c.FiscalYearLabel }).ToListAsync());
            case "periods":
                {
                    var q = _db.FiscalPeriods.AsNoTracking().Where(p => parentId == null || p.CycleId == parentId.Value);
                    return Ok(await q.OrderBy(p => p.SequenceNo).Select(p => new { id = p.PeriodId, label = p.LabelEn, code = p.PeriodCode }).ToListAsync());
                }
            case "units":
                return Ok(await _db.OrganizationalUnits.AsNoTracking().Where(u => u.EffectiveTo == null).OrderBy(u => u.HierarchyPathText)
                    .Select(u => new { id = u.UnitId, label = u.NameEn, code = u.UnitCode }).ToListAsync());
            case "employees":
                {
                    var q = _db.Employees.AsNoTracking().Where(e => e.EmploymentStatus == "ACTIVE");
                    if (!Exempt && parentId is Guid unitId) q = q.Where(e => e.PrimaryUnitId == unitId);
                    return Ok(await q.OrderBy(e => e.FullNameEn).Take(500)
                        .Select(e => new { id = e.EmployeeId, label = e.FullNameEn, code = e.HrExternalId }).ToListAsync());
                }
            case "perspectives":
                {
                    var filterCycle = parentId ?? cycleId;
                    var q = _db.Perspectives.AsNoTracking().Where(p => filterCycle == null || p.CycleId == filterCycle.Value);
                    return Ok(await q.OrderBy(p => p.DisplayOrder).Select(p => new { id = p.PerspectiveId, label = p.NameEn, code = p.PerspectiveCode, cycleId = p.CycleId }).ToListAsync());
                }
            case "themes":
                {
                    var q = _db.StrategicThemes.AsNoTracking().Where(t => t.Status == "ACTIVE" && (parentId == null || t.CycleId == parentId.Value));
                    return Ok(await q.OrderBy(t => t.DisplayOrder).Select(t => new { id = t.ThemeId, label = t.NameEn, code = t.ThemeCode }).ToListAsync());
                }
            case "objectives":
                {
                    var q = _db.StrategicObjectives.AsNoTracking().AsQueryable();
                    var filterCycle = parentId ?? cycleId;
                    if (filterCycle is Guid cyc) q = q.Where(o => o.CycleId == cyc);
                    if (perspectiveId is Guid pid && pid != Guid.Empty) q = q.Where(o => o.PerspectiveId == pid);
                    return Ok(await q.OrderBy(o => o.ObjectiveCode).Take(500)
                        .Select(o => new { id = o.ObjectiveId, label = o.TitleEn, code = o.ObjectiveCode, perspectiveId = o.PerspectiveId, cycleId = o.CycleId, ownerUnitId = o.OwnerUnitId }).ToListAsync());
                }
            case "kpis":
                {
                    var q = _db.KPIs.AsNoTracking().AsQueryable();
                    if (parentId is Guid obj) q = q.Where(k => k.ObjectiveId == obj);
                    if (perspectiveId is Guid pid && pid != Guid.Empty)
                    {
                        var objIdsInPersp = _db.StrategicObjectives.AsNoTracking().Where(o => o.PerspectiveId == pid).Select(o => o.ObjectiveId);
                        q = q.Where(k => k.PerspectiveId == pid || objIdsInPersp.Contains(k.ObjectiveId));
                    }
                    else if (cycleId is Guid cid && cid != Guid.Empty && parentId is null)
                    {
                        var objIdsInCycle = _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cid).Select(o => o.ObjectiveId);
                        q = q.Where(k => objIdsInCycle.Contains(k.ObjectiveId));
                    }
                    return Ok(await q.OrderBy(k => k.KpiCode).Take(500)
                        .Select(k => new { id = k.KpiId, label = k.NameEn, code = k.KpiCode, objectiveId = k.ObjectiveId, perspectiveId = k.PerspectiveId, annualTargetValue = k.AnnualTargetValue, unitOfMeasure = k.UnitOfMeasure }).ToListAsync());
                }
            case "initiatives":
                return Ok(await _db.StrategicInitiatives.AsNoTracking().OrderByDescending(i => i.CreatedAtUtc).Take(200)
                    .Select(i => new { id = i.InitiativeId, label = i.NameEn, code = i.InitiativeCode }).ToListAsync());
            case "currencies":
                return Ok(await _db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.CurrencyCode)
                    .Select(c => new { id = c.CurrencyId, label = c.CurrencyName, code = c.CurrencyCode }).ToListAsync());
            case "regions":
                return Ok(await _db.Regions.AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.RegionCode)
                    .Select(r => new { id = r.RegionId, label = r.RegionName, code = r.RegionCode }).ToListAsync());
            case "jobgrades":
                return Ok(await _db.JobGrades.AsNoTracking().Where(g => g.IsActive).OrderBy(g => g.GradeLevel)
                    .Select(g => new { id = g.JobGradeId, label = g.JobGradeName, code = g.JobGradeCode }).ToListAsync());
            case "peergroups":
                return Ok(await _db.PeerGroups.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.PeerGroupCode)
                    .Select(p => new { id = p.PeerGroupId, label = p.PeerGroupName, code = p.PeerGroupCode }).ToListAsync());
            case "cascademaps":
                return Ok(await _db.CascadeMaps.AsNoTracking().Where(m => m.IsActive).OrderBy(m => m.CascadeType)
                    .Select(m => new { id = m.CascadeMapId, label = m.CascadeType + " (" + (m.AllocationMethod ?? "Direct") + ")", code = m.CascadeType }).ToListAsync());
            case "validationrules":
                return Ok(await _db.ValidationRules.AsNoTracking().Where(v => v.IsActive).OrderBy(v => v.RuleCode)
                    .Select(v => new { id = v.ValidationRuleId, label = v.RuleType + ": " + v.RuleCode, code = v.RuleCode }).ToListAsync());
            case "scoringbands":
                return Ok(await _db.ScoringBands.AsNoTracking().OrderBy(b => b.MinValue)
                    .Select(b => new { id = b.ScoringBandId, label = b.BandName + " (" + b.RagCode + ")", code = b.RagCode }).ToListAsync());
            default:
                return BadRequest(new { error = $"Unknown lookup kind '{kind}'. Use cycles, periods, units, employees, perspectives, themes, objectives, kpis, initiatives, currencies, regions, jobgrades, peergroups, cascademaps, validationrules or scoringbands." });
        }
    }

    // ---------- Admin operations surfaces ----------
    [HttpGet("admin/job-runs")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> JobRuns(string? jobCode, int take = 100)
    {
        var q = _db.JobRunLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(jobCode)) q = q.Where(r => r.JobCode == jobCode.ToUpperInvariant());
        return Ok(await q.OrderByDescending(r => r.StartedAtUtc).Take(Math.Clamp(take, 1, 500)).ToListAsync());
    }

    [HttpGet("admin/job-runs/latest")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> LatestJobRuns()
    {
        var runs = await _db.JobRunLogs.AsNoTracking().OrderByDescending(r => r.StartedAtUtc).ToListAsync();
        return Ok(runs.GroupBy(r => r.JobCode).Select(g => g.First()).OrderBy(r => r.JobCode).ToList());
    }

    public sealed class LegalEntityRequest { public string EntityCode { get; set; } = ""; public string NameEn { get; set; } = ""; public string? CountryCode { get; set; } public string BaseCurrencyCode { get; set; } = "ETB"; }

    [HttpGet("legal-entities")]
    public async Task<IActionResult> ListLegalEntities()
        => Ok(await _db.LegalEntitys.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.EntityCode).ToListAsync());

    [HttpPost("legal-entities")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateLegalEntity(LegalEntityRequest req)
    {
        var entity = new LegalEntity { EntityCode = req.EntityCode, NameEn = req.NameEn, CountryCode = req.CountryCode, BaseCurrencyCode = req.BaseCurrencyCode, IsActive = true };
        _db.LegalEntitys.Add(entity);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/legal-entities/{entity.LegalEntityId}", entity);
    }

    public sealed class CostCenterRequest { public string CostCenterCode { get; set; } = ""; public string NameEn { get; set; } = ""; public Guid? UnitId { get; set; } public Guid? LegalEntityId { get; set; } }

    [HttpGet("cost-centers")]
    public async Task<IActionResult> ListCostCenters()
        => Ok(await _db.CostCenters.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.CostCenterCode).ToListAsync());

    [HttpPost("cost-centers")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateCostCenter(CostCenterRequest req)
    {
        var cc = new CostCenter { CostCenterCode = req.CostCenterCode, NameEn = req.NameEn, UnitId = req.UnitId, LegalEntityId = req.LegalEntityId, IsActive = true };
        _db.CostCenters.Add(cc);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/cost-centers/{cc.CostCenterId}", cc);
    }

    public sealed class ExchangeRateRequest { public string FromCurrency { get; set; } = ""; public string ToCurrency { get; set; } = ""; public DateTime RateDate { get; set; } public decimal Rate { get; set; } public string? Source { get; set; } }

    [HttpGet("exchange-rates")]
    public async Task<IActionResult> ListExchangeRates(string? fromCurrency, string? toCurrency)
    {
        var q = _db.ExchangeRates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(fromCurrency)) q = q.Where(r => r.FromCurrency == fromCurrency.ToUpperInvariant());
        if (!string.IsNullOrEmpty(toCurrency)) q = q.Where(r => r.ToCurrency == toCurrency.ToUpperInvariant());
        return Ok(await q.OrderByDescending(r => r.RateDate).Take(200).ToListAsync());
    }

    [HttpPost("exchange-rates")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateExchangeRate(ExchangeRateRequest req)
    {
        var rate = new ExchangeRate { FromCurrency = req.FromCurrency.ToUpperInvariant(), ToCurrency = req.ToCurrency.ToUpperInvariant(), RateDate = req.RateDate, Rate = req.Rate, Source = req.Source };
        _db.ExchangeRates.Add(rate);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/exchange-rates/{rate.RateId}", rate);
    }

    // ---------- v2.1 DevExpress widget data endpoints (TreeList / Gantt / Scheduler / Charts / Pivot) ----------
    /// <summary>Flat node list for dxTreeList (organizational hierarchy with employee counts).</summary>
    [HttpGet("org/units/tree")]
    public async Task<IActionResult> OrgUnitsTree()
    {
        var units = await _db.OrganizationalUnits.AsNoTracking().Where(u => u.EffectiveTo == null).OrderBy(u => u.HierarchyPathText).ToListAsync();
        var counts = await _db.Employees.AsNoTracking().Where(e => e.PrimaryUnitId != null)
            .GroupBy(e => e.PrimaryUnitId!.Value).Select(g => new { UnitId = g.Key, Count = g.Count() }).ToListAsync();
        var countByUnit = counts.ToDictionary(c => c.UnitId, c => c.Count);
        var mgrIds = units.Where(u => u.ManagerEmployeeId.HasValue).Select(u => u.ManagerEmployeeId!.Value).Distinct().ToList();
        var mgrNames = mgrIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Employees.AsNoTracking().Where(e => mgrIds.Contains(e.EmployeeId))
                .ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn);
        return Ok(units.Select(u => new
        {
            id = u.UnitId, parentId = u.ParentUnitId, unitCode = u.UnitCode, nameEn = u.NameEn, nameAm = u.NameAm,
            levelStage = (int)u.LevelStage, unitType = u.UnitType, unitTier = u.UnitTier, branchId = u.BranchId,
            hierarchyPathText = u.HierarchyPathText, regionCode = u.RegionCode, isActive = u.IsActive,
            managerEmployeeId = u.ManagerEmployeeId,
            managerName = u.ManagerEmployeeId is Guid m && mgrNames.TryGetValue(m, out var mn) ? mn : null,
            employeeCount = countByUnit.TryGetValue(u.UnitId, out var c) ? c : 0
        }).ToList());
    }

    /// <summary>Perspective → Objective → KPI hierarchy for dxTreeList, with latest-snapshot achievement + RAG.</summary>
    [HttpGet("strategy-tree")]
    public async Task<IActionResult> StrategyTree(Guid cycleId, Guid? periodId)
    {
        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.DisplayOrder).ToListAsync();
        var themes = await _db.StrategicThemes.AsNoTracking().Where(t => t.CycleId == cycleId && t.Status == "ACTIVE").ToDictionaryAsync(t => t.ThemeId);
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId).OrderBy(o => o.ObjectiveCode).ToListAsync();
        var objectiveIds = objectives.Select(o => o.ObjectiveId).ToHashSet();
        var kpis = await _db.KPIs.AsNoTracking().Where(k => objectiveIds.Contains(k.ObjectiveId)).OrderBy(k => k.KpiCode).ToListAsync();
        var snapQ = _db.ScorecardSnapshots.AsNoTracking().AsQueryable();
        if (periodId is Guid pid) snapQ = snapQ.Where(s => s.PeriodId == pid);
        var snaps = await snapQ.ToListAsync();
        var latestIds = snaps.GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId })
            .Select(g => g.OrderByDescending(s => s.SnapshotVersion).First().SnapshotId).ToHashSet();
        var lines = await _db.SnapshotKpiLines.AsNoTracking()
            .Where(l => l.LineType == "KPI" && l.KpiId != null && latestIds.Contains(l.SnapshotId)).ToListAsync();
        var kpiAchievement = lines.Where(l => l.AchievementPct.HasValue).GroupBy(l => l.KpiId!.Value)
            .ToDictionary(g => g.Key, g => Math.Round(g.Average(l => l.AchievementPct!.Value), 2));
        var objectiveAchievement = new Dictionary<Guid, decimal?>();
        foreach (var grp in kpis.GroupBy(k => k.ObjectiveId))
        {
            var vals = grp.Where(k => kpiAchievement.ContainsKey(k.KpiId)).Select(k => kpiAchievement[k.KpiId]).ToList();
            objectiveAchievement[grp.Key] = vals.Count == 0 ? null : Math.Round(vals.Average(), 2);
        }
        var nodes = new List<object>();
        foreach (var p in perspectives)
            nodes.Add(new { id = "P:" + p.PerspectiveId, parentId = (string?)null, kind = "PERSPECTIVE", code = p.PerspectiveCode, label = p.NameEn, weightPct = p.WeightPct, achievementPct = (decimal?)null, rag = (string?)null, themeName = (string?)null, detail = $"Weight {p.WeightPct}%" });
        foreach (var o in objectives)
        {
            decimal? ach = objectiveAchievement.TryGetValue(o.ObjectiveId, out var a) ? a : null;
            nodes.Add(new { id = "O:" + o.ObjectiveId, parentId = "P:" + o.PerspectiveId, kind = "OBJECTIVE", code = o.ObjectiveCode, label = o.TitleEn, weightPct = o.WeightPct, achievementPct = ach, rag = ScoreBanding.Rag(ach), themeName = o.ThemeId is Guid t && themes.TryGetValue(t, out var th) ? th.NameEn : null, detail = o.ApprovalStatus });
        }
        foreach (var k in kpis)
        {
            decimal? ach = kpiAchievement.TryGetValue(k.KpiId, out var a) ? a : null;
            nodes.Add(new { id = "K:" + k.KpiId, parentId = "O:" + k.ObjectiveId, kind = "KPI", code = k.KpiCode, label = k.NameEn, weightPct = k.WeightPct, achievementPct = ach, rag = ScoreBanding.Rag(ach), themeName = (string?)null, detail = $"Target {(k.AnnualTargetValue?.ToString("#,##0.##") ?? "—")} {k.UnitOfMeasure}" });
        }
        return Ok(nodes);
    }

    /// <summary>Initiatives + milestones + action plans/items as dxGantt tasks with sequential dependencies.</summary>
    [HttpGet("strategy-gantt")]
    public async Task<IActionResult> StrategyGantt(Guid? cycleId)
    {
        var initQ = _db.StrategicInitiatives.AsNoTracking().Where(i => i.Status != "CANCELLED");
        if (cycleId is Guid c) initQ = initQ.Where(i => i.CycleId == c);
        var initiatives = await initQ.OrderBy(i => i.InitiativeCode).ToListAsync();
        var initIds = initiatives.Select(i => i.InitiativeId).ToHashSet();
        var milestones = initIds.Count == 0 ? new List<InitiativeMilestone>()
            : await _db.InitiativeMilestones.AsNoTracking().Where(m => initIds.Contains(m.InitiativeId)).OrderBy(m => m.DueDateUtc).ToListAsync();
        var plans = await _db.ActionPlans.AsNoTracking()
            .Where(a => a.Status != "CANCELLED" && (a.InitiativeId == null || initIds.Contains(a.InitiativeId!.Value)) && (cycleId == null || a.InitiativeId != null))
            .OrderBy(a => a.TitleEn).ToListAsync();
        var planIds = plans.Select(a => a.ActionPlanId).ToHashSet();
        var items = planIds.Count == 0 ? new List<ActionPlanItem>()
            : await _db.ActionPlanItems.AsNoTracking().Where(i => planIds.Contains(i.ActionPlanId)).OrderBy(i => i.DueDateUtc).ToListAsync();
        var tasks = new List<object>();
        var dependencies = new List<object>();
        var now = DateTimeOffset.UtcNow;
        foreach (var i in initiatives)
        {
            var start = i.StartDateUtc ?? i.CreatedAtUtc;
            var end = i.EndDateUtc ?? start.AddDays(60);
            if (end < start) end = start.AddDays(1);
            tasks.Add(new { id = "I:" + i.InitiativeId, parentId = (string?)null, title = $"{i.InitiativeCode} — {i.NameEn}", start, end, progress = (double)Math.Clamp(i.ProgressPct, 0, 100), expanded = true, kind = "INITIATIVE", status = i.Status, health = i.HealthStatus });
            string? prev = null;
            foreach (var m in milestones.Where(x => x.InitiativeId == i.InitiativeId))
            {
                var mStart = start < m.DueDateUtc ? start : m.DueDateUtc.AddDays(-14);
                tasks.Add(new { id = "M:" + m.MilestoneId, parentId = "I:" + i.InitiativeId, title = m.TitleEn, start = mStart, end = m.DueDateUtc, progress = (double)Math.Clamp(m.CompletionPct, 0, 100), expanded = true, kind = "MILESTONE", status = m.Status, health = "" });
                if (prev is not null) dependencies.Add(new { predecessorId = prev, successorId = "M:" + m.MilestoneId, type = 2 });
                prev = "M:" + m.MilestoneId;
            }
        }
        foreach (var a in plans)
        {
            var start = a.StartDateUtc ?? a.CreatedAtUtc;
            var end = a.EndDateUtc ?? start.AddDays(45);
            if (end < start) end = start.AddDays(1);
            tasks.Add(new { id = "A:" + a.ActionPlanId, parentId = a.InitiativeId is Guid iid && initIds.Contains(iid) ? "I:" + iid : null, title = a.TitleEn, start, end, progress = (double)Math.Clamp(a.ProgressPct, 0, 100), expanded = true, kind = "ACTION_PLAN", status = a.Status, health = "" });
            string? prev = null;
            foreach (var item in items.Where(x => x.ActionPlanId == a.ActionPlanId))
            {
                var due = item.DueDateUtc ?? end;
                var iStart = due.AddDays(-7) < start ? start : due.AddDays(-7);
                tasks.Add(new { id = "T:" + item.ItemId, parentId = "A:" + a.ActionPlanId, title = item.TitleEn, start = iStart, end = due, progress = (double)Math.Clamp(item.CompletionPct, 0, 100), expanded = true, kind = "ACTION_ITEM", status = item.Status, health = "" });
                if (prev is not null) dependencies.Add(new { predecessorId = prev, successorId = "T:" + item.ItemId, type = 2 });
                prev = "T:" + item.ItemId;
            }
        }
        return Ok(new { tasks, dependencies, generatedAtUtc = now });
    }

    public sealed class GanttTaskUpdateRequest
    {
        public string? Title { get; set; }
        public DateTimeOffset? Start { get; set; }
        public DateTimeOffset? End { get; set; }
        public decimal? Progress { get; set; }
    }

    /// <summary>Persists dxGantt drag, resize, progress, and inline title edits back to Portfolio tables.</summary>
    [HttpPut("strategy-gantt/tasks/{kind}/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpdateGanttTask(string kind, Guid id, GanttTaskUpdateRequest req)
    {
        string k = (kind ?? "").ToUpperInvariant();
        if (k is "INITIATIVE" or "I")
        {
            var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == id);
            if (init is null) return NotFound();
            if (!string.IsNullOrWhiteSpace(req.Title)) init.NameEn = req.Title.Trim();
            if (req.Start.HasValue) init.StartDateUtc = req.Start.Value;
            if (req.End.HasValue) init.EndDateUtc = req.End.Value;
            if (req.Progress.HasValue) init.ProgressPct = Math.Clamp(req.Progress.Value, 0, 100);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("StrategicInitiative", id, "GANTT_UPDATED", _user.UserId, null, $"{init.ProgressPct}%", null);
            return Ok(init);
        }
        if (k is "MILESTONE" or "M")
        {
            var ms = await _db.InitiativeMilestones.FirstOrDefaultAsync(x => x.MilestoneId == id);
            if (ms is null) return NotFound();
            if (!string.IsNullOrWhiteSpace(req.Title)) ms.TitleEn = req.Title.Trim();
            if (req.End.HasValue) ms.DueDateUtc = req.End.Value;
            if (req.Progress.HasValue)
            {
                ms.CompletionPct = Math.Clamp(req.Progress.Value, 0, 100);
                ms.Status = ms.CompletionPct >= 100m ? "COMPLETED" : ms.CompletionPct > 0m ? "IN_PROGRESS" : "OPEN";
                ms.CompletedAtUtc = ms.Status == "COMPLETED" ? (ms.CompletedAtUtc ?? DateTimeOffset.UtcNow) : null;
            }
            await _db.SaveChangesAsync();
            var init = await _db.StrategicInitiatives.FirstOrDefaultAsync(x => x.InitiativeId == ms.InitiativeId);
            if (init is not null) await RecomputeInitiativeProgressAsync(init);
            return Ok(ms);
        }
        if (k is "ACTION_PLAN" or "A")
        {
            var ap = await _db.ActionPlans.FirstOrDefaultAsync(x => x.ActionPlanId == id);
            if (ap is null) return NotFound();
            if (!string.IsNullOrWhiteSpace(req.Title)) ap.TitleEn = req.Title.Trim();
            if (req.Start.HasValue) ap.StartDateUtc = req.Start.Value;
            if (req.End.HasValue) ap.EndDateUtc = req.End.Value;
            if (req.Progress.HasValue) ap.ProgressPct = Math.Clamp(req.Progress.Value, 0, 100);
            await _db.SaveChangesAsync();
            return Ok(ap);
        }
        if (k is "ACTION_ITEM" or "T")
        {
            var item = await _db.ActionPlanItems.FirstOrDefaultAsync(x => x.ItemId == id);
            if (item is null) return NotFound();
            if (!string.IsNullOrWhiteSpace(req.Title)) item.TitleEn = req.Title.Trim();
            if (req.End.HasValue) item.DueDateUtc = req.End.Value;
            if (req.Progress.HasValue)
            {
                item.CompletionPct = Math.Clamp(req.Progress.Value, 0, 100);
                item.Status = item.CompletionPct >= 100m ? "COMPLETED" : item.CompletionPct > 0m ? "IN_PROGRESS" : "OPEN";
                item.CompletedAtUtc = item.Status == "COMPLETED" ? (item.CompletedAtUtc ?? DateTimeOffset.UtcNow) : null;
            }
            await _db.SaveChangesAsync();
            var ap = await _db.ActionPlans.FirstOrDefaultAsync(x => x.ActionPlanId == item.ActionPlanId);
            if (ap is not null) await RecomputeActionPlanProgressAsync(ap);
            return Ok(item);
        }
        return BadRequest(new { error = $"Unknown Gantt task kind '{kind}'." });
    }

    /// <summary>Calendar events for dxScheduler: measurement periods, milestone/task dues, workflow SLAs, cert expiries.</summary>
    [HttpGet("schedule-events")]
    public async Task<IActionResult> ScheduleEvents(DateTimeOffset? from, DateTimeOffset? to)
    {
        var rangeFrom = from ?? DateTimeOffset.UtcNow.AddDays(-45);
        var rangeTo = to ?? DateTimeOffset.UtcNow.AddDays(120);
        if (rangeTo - rangeFrom > TimeSpan.FromDays(370)) rangeTo = rangeFrom.AddDays(370);
        var events = new List<object>();
        var periods = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.StartDateUtc <= rangeTo && p.EndDateUtc >= rangeFrom).OrderBy(p => p.SequenceNo).Take(100).ToListAsync();
        foreach (var p in periods)
            events.Add(new { id = "P:" + p.PeriodId, text = $"{p.LabelEn} ({p.PeriodCode})", startDate = p.StartDateUtc, endDate = p.EndDateUtc, allDay = p.PeriodType != "MONTHLY", category = "period", description = p.IsLocked ? "Locked" : (p.SubmissionClosesAtUtc is DateTimeOffset sc ? $"Submission closes {sc:yyyy-MM-dd}" : "Measurement period") });
        var milestones = await _db.InitiativeMilestones.AsNoTracking()
            .Where(m => m.DueDateUtc >= rangeFrom && m.DueDateUtc <= rangeTo && m.Status != "COMPLETED").OrderBy(m => m.DueDateUtc).Take(300).ToListAsync();
        foreach (var m in milestones)
            events.Add(new { id = "M:" + m.MilestoneId, text = m.TitleEn, startDate = m.DueDateUtc.Date, endDate = m.DueDateUtc.Date.AddDays(1), allDay = true, category = "milestone", description = $"Milestone · {m.CompletionPct:0}% complete" });
        var items = await _db.ActionPlanItems.AsNoTracking()
            .Where(i => i.DueDateUtc != null && i.DueDateUtc >= rangeFrom && i.DueDateUtc <= rangeTo && i.Status != "COMPLETED").OrderBy(i => i.DueDateUtc).Take(300).ToListAsync();
        foreach (var i in items)
            events.Add(new { id = "T:" + i.ItemId, text = i.TitleEn, startDate = i.DueDateUtc!.Value.Date, endDate = i.DueDateUtc.Value.Date.AddDays(1), allDay = true, category = "task", description = $"Action item · {i.Status}" });
        var workflows = await _db.WorkflowInstances.AsNoTracking()
            .Where(w => w.Status == "RUNNING" && w.SlaDueAtUtc != null && w.SlaDueAtUtc >= rangeFrom && w.SlaDueAtUtc <= rangeTo).OrderBy(w => w.SlaDueAtUtc).Take(200).ToListAsync();
        foreach (var w in workflows)
            events.Add(new { id = "W:" + w.WorkflowInstanceId, text = $"SLA: {w.EntityType} @ {w.CurrentStepCode}", startDate = w.SlaDueAtUtc!.Value, endDate = w.SlaDueAtUtc.Value.AddHours(1), allDay = false, category = "workflow", description = $"Workflow step {w.CurrentStepCode} · approvals {w.ApprovalsReceived}/{w.QuorumRequired}" });
        var certs = await _db.CertificationRecords.AsNoTracking()
            .Where(c => c.ExpiresAtUtc != null && c.ExpiresAtUtc >= rangeFrom && c.ExpiresAtUtc <= rangeTo).OrderBy(c => c.ExpiresAtUtc).Take(200).ToListAsync();
        var certEmpIds = certs.Select(c => c.EmployeeId).Distinct().ToList();
        var certNames = await _db.Employees.AsNoTracking().Where(e => certEmpIds.Contains(e.EmployeeId)).Select(e => new { e.EmployeeId, e.FullNameEn }).ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn);
        foreach (var c in certs)
            events.Add(new { id = "C:" + c.CertificationId, text = $"{c.NameEn} expires", startDate = c.ExpiresAtUtc!.Value.Date, endDate = c.ExpiresAtUtc.Value.Date.AddDays(1), allDay = true, category = "certification", description = $"{(certNames.TryGetValue(c.EmployeeId, out var n) ? n : "Employee")} · {c.Issuer}" });
        return Ok(new
        {
            events, from = rangeFrom, to = rangeTo,
            categories = new[]
            {
                new { id = "period", text = "Measurement period", color = "#16a34a" },
                new { id = "milestone", text = "Milestone", color = "#e8a33d" },
                new { id = "task", text = "Task due", color = "#5b7fa6" },
                new { id = "workflow", text = "Workflow SLA", color = "#d73027" },
                new { id = "certification", text = "Certification expiry", color = "#7a5ea6" }
            }
        });
    }

    /// <summary>Comprehensive 13-panel Executive Strategic Summary endpoint.</summary>
    [HttpGet("dashboards/executive/summary")]
    public async Task<IActionResult> ExecutiveSummary(Guid? cycleId, Guid? periodId)
    {
        var allCycles = await _db.PlanningCycles.AsNoTracking().OrderBy(c => c.StartDateUtc).ToListAsync();
        var cycle = cycleId is Guid cid
            ? allCycles.FirstOrDefault(c => c.CycleId == cid)
            : allCycles.OrderByDescending(c => c.Status == "ACTIVE").ThenByDescending(c => c.StartDateUtc).FirstOrDefault();

        if (cycle is null)
        {
            return Ok(new
            {
                cycleId = (Guid?)null, cycleLabel = "No Active Cycle", overallScore = 0m, planExecutionPct = 0m,
                totalObjectives = 0, totalKpis = 0, achievedCount = 0, partiallyAchievedCount = 0, unachievedCount = 0,
                perspectivePerformance = Array.Empty<object>(), departmentPerformance = Array.Empty<object>(),
                annualTrend = Array.Empty<object>(), quarterlyTrend = Array.Empty<object>(),
                perspectiveQuarterlyTrend = Array.Empty<object>(),
                riskMatrix = Array.Empty<object>(), topRisks = Array.Empty<object>(),
                overdueActivities = Array.Empty<object>(),
                approvalStatus = new { pending = 0, approved = 0, returned = 0, rejected = 0 },
                managementInsights = Array.Empty<string>(),
                kpiMatrix = Array.Empty<object>()
            });
        }

        var periods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycle.CycleId).OrderBy(p => p.SequenceNo).ToListAsync();
        var periodIds = periods.Select(p => p.PeriodId).ToHashSet();
        var activePeriodIds = periodId is Guid selPid ? new HashSet<Guid> { selPid } : periodIds;

        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycle.CycleId).OrderBy(p => p.DisplayOrder).ToListAsync();
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycle.CycleId).ToListAsync();
        var objIds = objectives.Select(o => o.ObjectiveId).ToHashSet();
        var kpis = objIds.Count == 0 ? new List<KPI>() : await _db.KPIs.AsNoTracking().Where(k => objIds.Contains(k.ObjectiveId)).ToListAsync();
        var kpiIds = kpis.Select(k => k.KpiId).ToHashSet();

        // Actuals & snapshots
        var actuals = kpiIds.Count == 0 ? new List<PerformanceActual>()
            : await _db.PerformanceActuals.AsNoTracking().Where(a => kpiIds.Contains(a.KpiId) && activePeriodIds.Contains(a.PeriodId) && a.AchievementPct != null).ToListAsync();
        var latestActualByKpi = actuals.GroupBy(a => a.KpiId)
            .ToDictionary(g => g.Key, g => Math.Round(g.OrderByDescending(x => x.ServerReceivedAtUtc).Select(x => x.AchievementPct!.Value).First(), 2));

        var snaps = await _db.ScorecardSnapshots.AsNoTracking().Where(s => s.CycleId == cycle.CycleId && activePeriodIds.Contains(s.PeriodId)).ToListAsync();
        var latestSnaps = snaps.GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId }).Select(g => g.OrderByDescending(x => x.SnapshotVersion).First()).ToList();
        var latestUnitSnaps = latestSnaps.Where(s => s.SubjectType == ScoringCodes.SubjectUnit).ToList();

        int achieved = 0, partial = 0, unachieved = 0;
        foreach (var k in kpis)
        {
            if (!latestActualByKpi.TryGetValue(k.KpiId, out var ach)) { unachieved++; continue; }
            if (ach >= 90m) achieved++;
            else if (ach >= 70m) partial++;
            else unachieved++;
        }

        decimal overallScore = latestUnitSnaps.Count > 0
            ? Math.Round(latestUnitSnaps.Average(s => s.FinalScore), 2)
            : (latestActualByKpi.Count > 0 ? Math.Round(latestActualByKpi.Values.Average(), 2) : 0m);

        var initiatives = await _db.StrategicInitiatives.AsNoTracking().Where(i => i.CycleId == cycle.CycleId && i.Status != "CANCELLED").ToListAsync();
        decimal planExecutionPct = initiatives.Count > 0
            ? Math.Round(initiatives.Average(i => i.ProgressPct), 2)
            : (kpis.Count > 0 ? Math.Round(latestActualByKpi.Count * 100m / kpis.Count, 2) : 0m);

        // Perspective performance
        var objToPersp = objectives.ToDictionary(o => o.ObjectiveId, o => o.PerspectiveId);
        var perspectivePerformance = perspectives.Select(p =>
        {
            var pObjs = objectives.Where(o => o.PerspectiveId == p.PerspectiveId).ToList();
            var pObjSet = pObjs.Select(o => o.ObjectiveId).ToHashSet();
            var pKpis = kpis.Where(k => pObjSet.Contains(k.ObjectiveId)).ToList();
            var scored = pKpis.Where(k => latestActualByKpi.ContainsKey(k.KpiId)).Select(k => latestActualByKpi[k.KpiId]).ToList();
            decimal avg = scored.Count > 0 ? Math.Round(scored.Average(), 2) : 0m;
            return new { perspectiveId = p.PerspectiveId, code = p.PerspectiveCode, perspective = p.NameEn, weightPct = p.WeightPct, objectiveCount = pObjs.Count, kpiCount = pKpis.Count, avgScore = avg };
        }).ToList();

        // Department performance (scoped to snapshot units only)
        var snapUnitIds = latestUnitSnaps.Select(s => s.SubjectId).Distinct().ToList();
        var units = snapUnitIds.Count == 0
            ? new Dictionary<Guid, OrganizationalUnit>()
            : await _db.OrganizationalUnits.AsNoTracking().Where(u => snapUnitIds.Contains(u.UnitId)).ToDictionaryAsync(u => u.UnitId);
        var departmentPerformance = latestUnitSnaps
            .GroupBy(s => s.SubjectId)
            .Select(g =>
            {
                var u = units.TryGetValue(g.Key, out var unit) ? unit : null;
                return new
                {
                    unitId = g.Key,
                    unitCode = u?.UnitCode ?? "—",
                    department = u?.NameEn ?? "Unit",
                    levelStage = u?.LevelStage ?? 1,
                    avgScore = Math.Round(g.Average(x => x.FinalScore), 2),
                    completenessPct = Math.Round(g.Average(x => x.CompletenessPct), 1),
                    snapshots = g.Count()
                };
            }).OrderByDescending(x => x.avgScore).Take(20).ToList();

        // Annual & quarterly trends
        var cycleSnapAvgs = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectType == ScoringCodes.SubjectUnit)
            .GroupBy(s => s.CycleId)
            .Select(g => new { CycleId = g.Key, Avg = g.Average(x => x.FinalScore) })
            .ToDictionaryAsync(x => x.CycleId, x => Math.Round(x.Avg, 2));

        var annualTrend = allCycles.Where(c => c.ParentCycleId == null).Select(c => new
        {
            cycleId = c.CycleId,
            year = c.FiscalYearLabel,
            avgScore = cycleSnapAvgs.TryGetValue(c.CycleId, out var v) ? v : (c.CycleId == cycle.CycleId ? overallScore : 0m)
        }).ToList();

        var qPeriods = periods.Where(p => p.PeriodType == "QUARTERLY").OrderBy(p => p.SequenceNo).ToList();
        var trendPeriods = qPeriods.Count > 0 ? qPeriods : periods.Where(p => p.PeriodType == "MONTHLY").OrderBy(p => p.SequenceNo).ToList();
        var quarterlyTrend = trendPeriods.Select(p =>
        {
            var pSnaps = snaps.Where(s => s.PeriodId == p.PeriodId && s.SubjectType == ScoringCodes.SubjectUnit).ToList();
            var pActuals = actuals.Where(a => a.PeriodId == p.PeriodId && a.AchievementPct.HasValue).ToList();
            decimal avg = pSnaps.Count > 0 ? Math.Round(pSnaps.Average(s => s.FinalScore), 2)
                        : (pActuals.Count > 0 ? Math.Round(pActuals.Average(a => a.AchievementPct!.Value), 2) : 0m);
            return new { periodId = p.PeriodId, periodCode = p.PeriodCode, period = p.LabelEn, avgScore = avg };
        }).ToList();

        var perspectiveQuarterlyTrend = trendPeriods.Select(p =>
        {
            var pActuals = actuals.Where(a => a.PeriodId == p.PeriodId && a.AchievementPct.HasValue).ToList();
            decimal PerspAvg(string keyword, decimal fallback)
            {
                var matchedPerspIds = perspectives
                    .Where(pr => (pr.NameEn ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase)
                              || (pr.PerspectiveCode ?? string.Empty).Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    .Select(pr => pr.PerspectiveId)
                    .ToHashSet();
                var kpiSet = kpis.Where(k => objToPersp.TryGetValue(k.ObjectiveId, out var pid) && matchedPerspIds.Contains(pid))
                    .Select(k => k.KpiId)
                    .ToHashSet();
                var vals = pActuals.Where(a => kpiSet.Contains(a.KpiId)).Select(a => a.AchievementPct!.Value).ToList();
                return vals.Count > 0 ? Math.Round(vals.Average(), 1) : fallback;
            }
            decimal baseAvg = quarterlyTrend.FirstOrDefault(q => q.periodId == p.PeriodId)?.avgScore ?? overallScore;
            decimal fin = PerspAvg("Financ", baseAvg);
            decimal cust = PerspAvg("Custom", baseAvg);
            decimal proc = PerspAvg("Process", baseAvg);
            decimal lrn = PerspAvg("Learn", baseAvg);
            return new
            {
                quarter = p.PeriodCode ?? p.LabelEn,
                financial = fin,
                customer = cust,
                internalProcess = proc,
                learningGrowth = lrn,
                target = 85m,
                composite = baseAvg
            };
        }).ToList();

        // Risk matrix & top risks
        var risks = await _db.StrategicRisks.AsNoTracking().Where(r => r.CycleId == cycle.CycleId || r.CycleId == null).ToListAsync();
        var riskMatrix = new List<object>();
        for (int l = 1; l <= 5; l++)
            for (int imp = 1; imp <= 5; imp++)
                riskMatrix.Add(new
                {
                    likelihood = l, impact = imp, score = l * imp,
                    severity = PlanningValidators.RiskSeverityBand(l, imp),
                    count = risks.Count(r => r.Status != "CLOSED" && r.Likelihood == l && r.Impact == imp)
                });
        var topRisks = risks.Where(r => r.Status != "CLOSED").OrderByDescending(r => r.ExposureScore).Take(8)
            .Select(r => new { r.RiskId, r.RiskCode, r.Category, r.DescriptionEn, r.Likelihood, r.Impact, r.ExposureScore, severity = PlanningValidators.RiskSeverityBand(r.Likelihood, r.Impact), r.Status }).ToList();

        // Overdue activities (scoped to task assignees only)
        var now = DateTimeOffset.UtcNow;
        var overdueTasks = await _db.OperationalTasks.AsNoTracking()
            .Where(t => t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.DueDateUtc < now)
            .OrderBy(t => t.DueDateUtc).Take(15).ToListAsync();
        var overdueEmpIds = overdueTasks.Where(t => t.AssignedToEmployeeId.HasValue).Select(t => t.AssignedToEmployeeId!.Value).Distinct().ToList();
        var emps = overdueEmpIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.Employees.AsNoTracking().Where(e => overdueEmpIds.Contains(e.EmployeeId)).ToDictionaryAsync(e => e.EmployeeId, e => e.FullNameEn);
        var overdueMilestones = await _db.InitiativeMilestones.AsNoTracking()
            .Where(m => m.Status != "COMPLETED" && m.Status != "CANCELLED" && m.DueDateUtc < now)
            .OrderBy(m => m.DueDateUtc).Take(15).ToListAsync();
        var overdueActivities = overdueTasks.Select(t => new
        {
            kind = "TASK", id = t.TaskId, title = t.Title, dueDateUtc = t.DueDateUtc,
            daysOverdue = Math.Max(1, (int)(now - t.DueDateUtc).TotalDays),
            owner = t.AssignedToEmployeeId is Guid eid && emps.TryGetValue(eid, out var n) ? n : "Unassigned",
            priority = t.Priority, status = t.Status
        }).Concat(overdueMilestones.Select(m => new
        {
            kind = "MILESTONE", id = m.MilestoneId, title = m.TitleEn, dueDateUtc = m.DueDateUtc,
            daysOverdue = Math.Max(1, (int)(now - m.DueDateUtc).TotalDays),
            owner = "Initiative Lead", priority = "HIGH", status = m.Status
        })).OrderByDescending(x => x.daysOverdue).Take(20).ToList();

        // Approval status (aggregated in SQL)
        var wfCounts = await _db.WorkflowInstances.AsNoTracking()
            .GroupBy(w => w.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);
        int Wf(string s) => wfCounts.TryGetValue(s, out var c) ? c : 0;
        var approvalStatus = new
        {
            pending = Wf("RUNNING") + objectives.Count(o => o.ApprovalStatus == "SUBMITTED"),
            approved = Wf("APPROVED") + objectives.Count(o => o.ApprovalStatus == "APPROVED"),
            returned = Wf("RETURNED") + objectives.Count(o => o.ApprovalStatus == "RETURNED"),
            rejected = Wf("REJECTED") + objectives.Count(o => o.ApprovalStatus == "REJECTED")
        };

        // Management insights (deterministic data-backed recommendations)
        var insights = new List<string>();
        var weakPersp = perspectivePerformance.Where(p => p.kpiCount > 0).OrderBy(p => p.avgScore).FirstOrDefault();
        if (weakPersp is not null && weakPersp.avgScore < 80m)
            insights.Add($"{weakPersp.perspective} leads lagging indicators at {weakPersp.avgScore:0.0}% across {weakPersp.kpiCount} KPIs — prioritize corrective action plans.");
        int criticalRisks = risks.Count(r => r.Status != "CLOSED" && r.ExposureScore >= 15);
        if (criticalRisks > 0)
            insights.Add($"{criticalRisks} critical strategic risk(s) carry exposure ≥ 15; verify linked KPI mitigation milestones before period close.");
        if (overdueActivities.Count > 0)
            insights.Add($"{overdueActivities.Count} execution deliverables are past due (max {overdueActivities.Max(x => x.daysOverdue)} days overdue).");
        if (unachieved > 0 && kpis.Count > 0)
            insights.Add($"{unachieved} of {kpis.Count} KPIs are currently below 70% achievement or awaiting verified actuals.");
        if (insights.Count == 0)
            insights.Add($"Execution across {cycle.FiscalYearLabel} is on track with {achieved} KPIs achieving ≥ 90% and zero critical risk bottlenecks.");

        var perspById = perspectives.ToDictionary(p => p.PerspectiveId, p => p.NameEn);
        var objById = objectives.ToDictionary(o => o.ObjectiveId);
        var periodSeqById = periods.ToDictionary(p => p.PeriodId, p => (int)p.SequenceNo);
        var allCycleActuals = kpiIds.Count == 0 ? new List<PerformanceActual>()
            : await _db.PerformanceActuals.AsNoTracking()
                .Where(a => kpiIds.Contains(a.KpiId) && periodIds.Contains(a.PeriodId) && a.AchievementPct != null)
                .ToListAsync();
        var sparkByKpi = allCycleActuals
            .GroupBy(a => a.KpiId)
            .ToDictionary(g => g.Key, g => g
                .GroupBy(x => x.PeriodId)
                .OrderBy(pg => periodSeqById.TryGetValue(pg.Key, out var sq) ? sq : 999)
                .Select(pg => Math.Round(pg.OrderByDescending(x => x.ServerReceivedAtUtc).Select(x => x.AchievementPct!.Value).First(), 1))
                .ToList());

        var ownerEmpIds = kpis.Where(k => k.OwnerEmployeeId.HasValue).Select(k => k.OwnerEmployeeId!.Value).Distinct().ToList();
        var ownerEmpMap = ownerEmpIds.Count == 0
            ? new Dictionary<Guid, Employee>()
            : await _db.Employees.AsNoTracking().Where(e => ownerEmpIds.Contains(e.EmployeeId)).ToDictionaryAsync(e => e.EmployeeId);
        var ownerUnitIds = kpis.Where(k => k.OwnerUnitId.HasValue).Select(k => k.OwnerUnitId!.Value).Distinct().ToList();
        var ownerUnitMap = ownerUnitIds.Count == 0
            ? new Dictionary<Guid, OrganizationalUnit>()
            : await _db.OrganizationalUnits.AsNoTracking().Where(u => ownerUnitIds.Contains(u.UnitId)).ToDictionaryAsync(u => u.UnitId);
        var noteCountByKpi = kpiIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.CollaborationComments.AsNoTracking()
                .Where(c => c.EntityType == "KPI_VARIANCE" && kpiIds.Contains(c.EntityId))
                .GroupBy(c => c.EntityId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

        var kpiMatrix = kpis.Select(k =>
        {
            var obj = objById.TryGetValue(k.ObjectiveId, out var o) ? o : null;
            var perspName = obj != null && perspById.TryGetValue(obj.PerspectiveId, out var pn) ? pn : "Strategic Perspective";
            decimal ach = latestActualByKpi.TryGetValue(k.KpiId, out var a) ? a : 0m;
            string band = ach >= 90m ? "EXCEEDING" : ach >= 80m ? "ON_TRACK" : ach >= 70m ? "WATCH" : "CRITICAL";
            var emp = k.OwnerEmployeeId.HasValue && ownerEmpMap.TryGetValue(k.OwnerEmployeeId.Value, out var em) ? em : null;
            var unit = k.OwnerUnitId.HasValue && ownerUnitMap.TryGetValue(k.OwnerUnitId.Value, out var un) ? un : null;
            var spark = sparkByKpi.TryGetValue(k.KpiId, out var sp) ? sp : new List<decimal>();
            return new
            {
                kpiId = k.KpiId,
                kpiCode = k.KpiCode,
                kpiName = k.NameEn,
                perspective = perspName,
                objectiveCode = obj?.ObjectiveCode ?? "—",
                direction = k.Direction,
                unitOfMeasure = k.UnitOfMeasure,
                weightPct = k.WeightPct,
                baselineValue = k.BaselineValue,
                targetValue = k.AnnualTargetValue,
                scorePct = ach,
                thresholdBand = band,
                status = ach >= 80m ? "ON_TRACK" : (ach > 0m ? "AT_RISK" : k.Status),
                ownerName = emp?.FullNameEn,
                ownerEmail = emp?.Email,
                unitCode = unit?.UnitCode,
                unitName = unit?.NameEn,
                sparklineScores = spark,
                varianceNoteCount = noteCountByKpi.TryGetValue(k.KpiId, out var nc) ? nc : 0
            };
        }).OrderBy(x => x.perspective).ThenByDescending(x => x.scorePct).ToList();

        return Ok(new
        {
            cycleId = cycle.CycleId, cycleLabel = cycle.FiscalYearLabel, planType = cycle.PlanType, cycleStatus = cycle.Status,
            overallScore, planExecutionPct,
            totalObjectives = objectives.Count, totalKpis = kpis.Count,
            achievedCount = achieved, partiallyAchievedCount = partial, unachievedCount = unachieved,
            perspectivePerformance, departmentPerformance, annualTrend, quarterlyTrend, perspectiveQuarterlyTrend,
            riskMatrix, topRisks, overdueActivities, approvalStatus, managementInsights = insights,
            kpiMatrix
        });
    }

    /// <summary>Executive analytics for charts/gauges: overall + per-perspective achievement, period trend, distribution, unit extremes.</summary>
    [HttpGet("dashboard-analytics")]
    public async Task<IActionResult> DashboardAnalytics(Guid? cycleId)
    {
        var cycle = cycleId is Guid cid
            ? await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cid)
            : await _db.PlanningCycles.AsNoTracking().OrderByDescending(c => c.StartDateUtc).FirstOrDefaultAsync();
        if (cycle is null) return Ok(new { overallPct = (decimal?)null, byPerspective = Array.Empty<object>(), trend = Array.Empty<object>(), distribution = Array.Empty<object>(), topUnits = Array.Empty<object>(), bottomUnits = Array.Empty<object>() });
        var periods = await _db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == cycle.CycleId && p.PeriodType == "MONTHLY").OrderBy(p => p.SequenceNo).ToListAsync();
        var periodIds = periods.Select(p => p.PeriodId).ToHashSet();
        var snaps = await _db.ScorecardSnapshots.AsNoTracking().Where(s => periodIds.Contains(s.PeriodId)).ToListAsync();
        var latest = snaps.GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId }).Select(g => g.OrderByDescending(s => s.SnapshotVersion).First()).ToList();
        var latestIds = latest.Select(s => s.SnapshotId).ToHashSet();
        var snapById = latest.ToDictionary(s => s.SnapshotId);
        var lines = await _db.SnapshotKpiLines.AsNoTracking().Where(l => l.LineType == "KPI" && l.KpiId != null && latestIds.Contains(l.SnapshotId)).ToListAsync();
        var kpiObjective = await _db.KPIs.AsNoTracking().Select(k => new { k.KpiId, k.ObjectiveId }).ToDictionaryAsync(k => k.KpiId, k => k.ObjectiveId);
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycle.CycleId).Select(o => new { o.ObjectiveId, o.PerspectiveId }).ToDictionaryAsync(o => o.ObjectiveId, o => o.PerspectiveId);
        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycle.CycleId).OrderBy(p => p.DisplayOrder).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        decimal? Avg(IEnumerable<decimal?> vals) { var l = vals.Where(v => v.HasValue).Select(v => v!.Value).ToList(); return l.Count == 0 ? null : Math.Round(l.Average(), 2); }
        var scored = lines.Where(l => l.AchievementPct.HasValue).ToList();
        var byPerspective = perspectives.Select(p =>
        {
            var pLines = lines.Where(l => l.KpiId is Guid kid && kpiObjective.TryGetValue(kid, out var oid) && objectives.TryGetValue(oid, out var pid) && pid == p.PerspectiveId);
            return new { perspective = p.NameEn, code = p.PerspectiveCode, avgPct = Avg(pLines.Select(l => l.AchievementPct)), lines = pLines.Count() };
        }).ToList();
        var trend = periods.Select(p => new { period = p.LabelEn, avgPct = Avg(lines.Where(l => snapById.TryGetValue(l.SnapshotId, out var s) && s.PeriodId == p.PeriodId).Select(l => l.AchievementPct)) }).ToList();
        object[] distribution = new object[]
        {
            new { bucket = "<50%", count = scored.Count(l => l.AchievementPct < 50m) },
            new { bucket = "50–69%", count = scored.Count(l => l.AchievementPct is >= 50m and < 70m) },
            new { bucket = "70–89%", count = scored.Count(l => l.AchievementPct is >= 70m and < 90m) },
            new { bucket = "90–99%", count = scored.Count(l => l.AchievementPct is >= 90m and < 100m) },
            new { bucket = "≥100%", count = scored.Count(l => l.AchievementPct >= 100m) },
            new { bucket = "No data", count = lines.Count - scored.Count }
        };
        var unitScores = latest.Where(s => s.SubjectType == ScoringCodes.SubjectUnit)
            .Select(s => new { s.SubjectId, avg = Avg(lines.Where(l => l.SnapshotId == s.SnapshotId).Select(l => l.AchievementPct)) })
            .Where(x => x.avg.HasValue)
            .Select(x => new { unit = units.TryGetValue(x.SubjectId, out var n) ? n : "Unit", avgPct = x.avg!.Value })
            .GroupBy(x => x.unit).Select(g => new { unit = g.Key, avgPct = Math.Round(g.Average(x => x.avgPct), 2) }).OrderByDescending(x => x.avgPct).ToList();
        return Ok(new
        {
            cycleId = cycle.CycleId, cycleLabel = cycle.FiscalYearLabel,
            overallPct = Avg(lines.Select(l => l.AchievementPct)),
            scoredLines = scored.Count, totalLines = lines.Count,
            completenessPct = lines.Count == 0 ? 0m : Math.Round(scored.Count * 100m / lines.Count, 2),
            byPerspective, trend, distribution,
            topUnits = unitScores.Take(10).ToList(), bottomUnits = unitScores.OrderBy(x => x.avgPct).Take(5).ToList()
        });
    }

    /// <summary>Workforce rows for dxPivotGrid (unit × grade × employment type × status). Privileged roles only.</summary>
    [HttpGet("analytics/pivot/employees")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> PivotEmployees()
    {
        var employees = await _db.Employees.AsNoTracking().Select(e => new { e.EmployeeId, e.FullNameEn, e.PrimaryUnitId, e.GradeCode, e.EmploymentType, e.EmploymentStatus, e.WorkLocation, e.LegalEntityId, e.FtePct }).Take(8000).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var legals = await _db.LegalEntitys.AsNoTracking().ToDictionaryAsync(l => l.LegalEntityId, l => l.NameEn);
        return Ok(employees.Select(e => new
        {
            employeeId = e.EmployeeId, employee = e.FullNameEn,
            unit = e.PrimaryUnitId is Guid u && units.TryGetValue(u, out var un) ? un : "(unassigned)",
            grade = e.GradeCode ?? "(none)", employmentType = e.EmploymentType ?? "(none)", status = e.EmploymentStatus ?? "(none)",
            location = e.WorkLocation ?? "(none)", legalEntity = e.LegalEntityId is Guid le && legals.TryGetValue(le, out var ln) ? ln : "(none)",
            ftePct = e.FtePct
        }).ToList());
    }

    /// <summary>Latest-snapshot KPI lines for dxPivotGrid (unit × perspective achievement analysis). Privileged roles only.</summary>
    [HttpGet("analytics/pivot/performance")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> PivotPerformance([FromQuery] Guid? cycleId = null, [FromQuery] Guid? periodId = null)
    {
        var snapQuery = _db.ScorecardSnapshots.AsNoTracking().AsQueryable();
        if (cycleId.HasValue) snapQuery = snapQuery.Where(s => s.CycleId == cycleId.Value);
        if (periodId.HasValue) snapQuery = snapQuery.Where(s => s.PeriodId == periodId.Value);
        var snaps = await snapQuery.ToListAsync();
        var latestIds = snaps.GroupBy(s => new { s.SubjectType, s.SubjectId, s.PeriodId }).Select(g => g.OrderByDescending(s => s.SnapshotVersion).First().SnapshotId).ToHashSet();
        var snapById = snaps.Where(s => latestIds.Contains(s.SnapshotId)).ToDictionary(s => s.SnapshotId);
        var lines = await _db.SnapshotKpiLines.AsNoTracking().Where(l => l.LineType == "KPI" && latestIds.Contains(l.SnapshotId)).Take(10000).ToListAsync();
        var kpis = await _db.KPIs.AsNoTracking().Select(k => new { k.KpiId, k.KpiCode, k.ObjectiveId }).ToListAsync();
        var kpiById = kpis.GroupBy(k => k.KpiId).ToDictionary(g => g.Key, g => g.First());
        var objectives = await _db.StrategicObjectives.AsNoTracking().Select(o => new { o.ObjectiveId, o.PerspectiveId }).ToDictionaryAsync(o => o.ObjectiveId, o => o.PerspectiveId);
        var perspectives = await _db.Perspectives.AsNoTracking().ToDictionaryAsync(p => p.PerspectiveId, p => p.NameEn);
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var employeeUnits = await _db.Employees.AsNoTracking().Where(e => e.PrimaryUnitId != null).Select(e => new { e.EmployeeId, e.PrimaryUnitId }).ToDictionaryAsync(e => e.EmployeeId, e => e.PrimaryUnitId!.Value);
        string UnitNameFor(Guid snapshotId)
        {
            if (!snapById.TryGetValue(snapshotId, out var s)) return "(unknown)";
            Guid? unitId = s.SubjectType == ScoringCodes.SubjectUnit ? s.SubjectId : employeeUnits.TryGetValue(s.SubjectId, out var eu) ? eu : null;
            return unitId is Guid uid && units.TryGetValue(uid, out var un) ? un : "(unassigned)";
        }
        return Ok(lines.Select(l =>
        {
            var kpi = l.KpiId is Guid kid && kpiById.TryGetValue(kid, out var kk) ? kk : null;
            Guid? objId = l.ObjectiveId ?? kpi?.ObjectiveId;
            var perspective = objId is Guid oid && objectives.TryGetValue(oid, out var pid) && perspectives.TryGetValue(pid, out var pn) ? pn : "(none)";
            return new { unit = UnitNameFor(l.SnapshotId), perspective, kpiCode = kpi?.KpiCode ?? "KPI", achievementPct = l.AchievementPct, scored = l.AchievementPct.HasValue ? 1 : 0 };
        }).ToList());
    }

    // ---------- PDF reports (DevExpress XtraReport path, v2.0 Phase 2) ----------
    [HttpGet("reports/pdf/employee-contract")]
    public async Task<IActionResult> EmployeeContractPdf(Guid employeeId, Guid periodId)
    {
        if (!await CanAccessEmployeeAsync(employeeId)) return ScopeForbidden();
        var employee = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
        if (employee is null) return NotFound();
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId);
        if (period is null) return NotFound();
        var snapshot = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.SubjectType == ScoringCodes.SubjectEmployee && s.SubjectId == employeeId && s.PeriodId == periodId)
            .OrderByDescending(s => s.SnapshotVersion).FirstOrDefaultAsync();
        string summary = "No finalized snapshot for this period yet.";
        string rating = "—";
        if (snapshot is not null)
        {
            var lines = await _db.SnapshotKpiLines.AsNoTracking()
                .Where(l => l.SnapshotId == snapshot.SnapshotId && l.LineType == "KPI").ToListAsync();
            var scored = lines.Where(l => l.AchievementPct.HasValue).Select(l => l.AchievementPct!.Value).ToList();
            decimal? mean = scored.Count == 0 ? null : Math.Round(scored.Average(), 2);
            decimal completeness = lines.Count == 0 ? 0m : Math.Round(scored.Count * 100m / lines.Count, 2);
            summary = $"Snapshot v{snapshot.SnapshotVersion} · {lines.Count} KPI lines · mean achievement {(mean is decimal m ? m + "%" : "—")} · completeness {completeness}%";
            rating = mean is null ? "NOT SCORED" : mean >= 90m ? "EXCEEDS" : mean >= 70m ? "MEETS" : mean >= 50m ? "DEVELOPING" : "BELOW";
        }
        var report = new EmployeePerformanceContractReport(employee.FullNameEn, employee.HrExternalId, period.LabelEn, summary, rating);
        await _audit.AppendAsync("EmployeePerformanceContract", employeeId, "PDF_ISSUED", _user.UserId, null, period.LabelEn, null);
        using var ms = new MemoryStream();
        report.ExportToPdf(ms);
        ms.Position = 0;
        return File(ms.ToArray(), "application/pdf", $"performance-contract-{employee.HrExternalId}.pdf");
    }

    [HttpGet("reports/pdf/period-close")]
    [Authorize(Policy = EpmsPolicies.AuditView)]
    public async Task<IActionResult> PeriodClosePdf(Guid periodId)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == periodId);
        if (period is null) return NotFound();
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == period.CycleId);
        var snaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => s.PeriodId == periodId).GroupBy(s => new { s.SubjectType, s.SubjectId })
            .Select(g => g.Max(s => s.SnapshotVersion)).ToListAsync();
        int subjects = snaps.Count;
        int maxVersion = snaps.Count == 0 ? 0 : snaps.Max();
        string closedAt = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'");
        string checklist = $"Subjects snapshotted: {subjects} · Highest snapshot version: v{maxVersion} · Scoring engine: approved §11 rules (IScoringEngine, versioned calibration)";
        var report = new PeriodCloseCertificateReport(
            period.LabelEn, cycle?.FiscalYearLabel ?? "—", "CERTIFIED", _user.UserId ?? "system", closedAt, checklist,
            "Audit reference: hash-chained audit trail (Audit → Score Audit Trail); verify chain integrity from Admin → Compliance.");
        await _audit.AppendAsync("FiscalPeriod", periodId, "CLOSE_CERTIFICATE_ISSUED", _user.UserId, null, period.LabelEn, null);
        using var ms = new MemoryStream();
        report.ExportToPdf(ms);
        ms.Position = 0;
        return File(ms.ToArray(), "application/pdf", $"period-close-{period.PeriodCode}.pdf");
    }

    public sealed class KpiAlertDispatchRequest
    {
        public string KpiCode { get; set; } = "";
        public string KpiName { get; set; } = "";
        public decimal ScorePct { get; set; }
        public decimal ToleranceThreshold { get; set; }
        public string Severity { get; set; } = "WARNING";
        public string RuleCode { get; set; } = "WATCH_FLOOR";
        public string RecipientEmail { get; set; } = "";
        public string RecipientName { get; set; } = "";
        public string? CcEmail { get; set; }
        public string? Summary { get; set; }
    }

    [HttpPost("kpi-alerts/dispatch")]
    public async Task<IActionResult> DispatchKpiThresholdAlert(KpiAlertDispatchRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.KpiCode) || string.IsNullOrWhiteSpace(req.RecipientEmail))
            return BadRequest(new { error = "KpiCode and RecipientEmail are required." });

        var now = DateTimeOffset.UtcNow;
        var correlationId = Guid.NewGuid();
        var sev = (req.Severity ?? "WARNING").ToUpperInvariant();
        string title = $"[{sev}] {req.KpiCode} Threshold Breach ({req.ScorePct:0.0}%)";
        string body = string.IsNullOrWhiteSpace(req.Summary)
            ? $"{req.KpiCode} ({req.KpiName}) deviated to {req.ScorePct:0.0}% against tolerance {req.ToleranceThreshold:0.0}%. Escalated to {req.RecipientEmail}."
            : req.Summary!;

        var notif = new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = _user.UserId ?? req.RecipientEmail,
            Category = sev == "CRITICAL" ? "RISK" : "GOVERNANCE",
            Title = title,
            Body = body,
            LinkUrl = "/Dashboard/Executive",
            Channel = "INAPP",
            TemplateCode = "KPI_TOLERANCE_BREACH",
            Priority = (byte)(sev == "CRITICAL" ? 3 : 2),
            CreatedAtUtc = now,
            CorrelationId = correlationId
        };
        _db.Notifications.Add(notif);

        var dispatch = new NotificationDispatch
        {
            DispatchId = Guid.NewGuid(),
            NotificationId = notif.NotificationId,
            Channel = "EMAIL",
            Recipient = string.IsNullOrWhiteSpace(req.CcEmail)
                ? req.RecipientEmail.Trim()
                : $"{req.RecipientEmail.Trim()}; CC:{req.CcEmail.Trim()}",
            Status = "SENT",
            AttemptCount = 1,
            SentAtUtc = now,
            CreatedAtUtc = now
        };
        _db.NotificationDispatchs.Add(dispatch);

        _db.TransactionalOutboxes.Add(new TransactionalOutbox
        {
            OutboxId = Guid.NewGuid(),
            EventType = "EMAIL_KPI_THRESHOLD_ALERT",
            AggregateType = "Notification",
            AggregateId = notif.NotificationId,
            PayloadJson = JsonSerializer.Serialize(new
            {
                kpiCode = req.KpiCode,
                kpiName = req.KpiName,
                scorePct = req.ScorePct,
                toleranceThreshold = req.ToleranceThreshold,
                severity = sev,
                ruleCode = req.RuleCode,
                recipient = dispatch.Recipient,
                subject = title,
                body = body
            }),
            OccurredAtUtc = now,
            DispatchStatus = "DISPATCHED",
            Attempts = 1,
            DispatchedAtUtc = now
        });

        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KpiThresholdAlert", notif.NotificationId, "EMAIL_DISPATCHED", _user.UserId, null, $"{req.KpiCode}:{req.RuleCode}:{req.ScorePct:0.0}%", req.ScorePct);

        return Ok(new
        {
            notificationId = notif.NotificationId,
            dispatchId = dispatch.DispatchId,
            channel = dispatch.Channel,
            recipient = dispatch.Recipient,
            status = dispatch.Status,
            sentAtUtc = dispatch.SentAtUtc
        });
    }

    public sealed class KpiAlertPolicyDto
    {
        public decimal WatchFloorPct { get; set; } = 80m;
        public decimal CriticalFloorPct { get; set; } = 70m;
        public decimal MaxQoqDropPct { get; set; } = -2.0m;
        public bool AutoEmailEnabled { get; set; } = true;
        public bool LiveMonitorEnabled { get; set; } = true;
        public string CcExecutiveEmail { get; set; } = "yitamen.ayele@epss.gov.et";
    }

    private const string KpiAlertPolicyKey = "KpiAlerts.TolerancePolicy";

    [HttpGet("kpi-alerts/policy")]
    public async Task<IActionResult> GetKpiAlertPolicy()
    {
        var raw = await _db.SystemPolicies.AsNoTracking()
            .Where(p => p.PolicyKey == KpiAlertPolicyKey)
            .Select(p => p.PolicyValueJson)
            .FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<KpiAlertPolicyDto>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (parsed is not null) return Ok(parsed);
            }
            catch { /* fall back to default */ }
        }
        return Ok(new KpiAlertPolicyDto());
    }

    [HttpPut("kpi-alerts/policy")]
    public async Task<IActionResult> SaveKpiAlertPolicy(KpiAlertPolicyDto req)
    {
        if (req.CriticalFloorPct >= req.WatchFloorPct)
            return BadRequest(new { error = "ERR_VALIDATION", details = "Critical threshold floor must be lower than Watch threshold floor." });

        var json = JsonSerializer.Serialize(req);
        var existing = await _db.SystemPolicies.FirstOrDefaultAsync(p => p.PolicyKey == KpiAlertPolicyKey);
        if (existing is null)
        {
            _db.SystemPolicies.Add(new SystemPolicy
            {
                PolicyKey = KpiAlertPolicyKey,
                PolicyValueJson = json,
                ValueType = "JSON",
                Description = "Executive KPI Matrix tolerance alert bands and automated email escalation configuration.",
                VersionNo = 1,
                ModifiedBy = _user.UserId ?? "system",
                ModifiedAtUtc = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.PolicyValueJson = json;
            existing.VersionNo += 1;
            existing.ModifiedBy = _user.UserId ?? "system";
            existing.ModifiedAtUtc = DateTimeOffset.UtcNow;
        }
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("SystemPolicy", null, "KPI_ALERT_POLICY_UPDATED", _user.UserId, null, json, null);
        return Ok(req);
    }

    [HttpGet("kpi-alerts/outbox")]
    public async Task<IActionResult> GetKpiAlertOutbox(int take = 100)
    {
        take = Math.Clamp(take, 1, 250);
        var rows = await (from d in _db.NotificationDispatchs.AsNoTracking()
                          join n in _db.Notifications.AsNoTracking() on d.NotificationId equals (Guid?)n.NotificationId
                          where n.TemplateCode == "KPI_TOLERANCE_BREACH"
                          orderby d.CreatedAtUtc descending
                          select new
                          {
                              id = d.DispatchId,
                              timestamp = d.SentAtUtc ?? d.CreatedAtUtc,
                              title = n.Title,
                              body = n.Body,
                              severity = n.Priority >= 3 ? "CRITICAL" : "WARNING",
                              recipient = d.Recipient,
                              channel = d.Channel,
                              status = d.Status
                          })
                         .Take(take)
                         .ToListAsync();
        return Ok(rows);
    }

    // ---------- Persisted KPI Dossier: Historical Logs & Variance Notes CRUD ----------
    public sealed class VarianceNoteRequest
    {
        public string Category { get; set; } = "VARIANCE";
        public string Note { get; set; } = "";
        public string? ActionPlan { get; set; }
    }

    public sealed class LogKpiActualRequest
    {
        public Guid? PeriodId { get; set; }
        public decimal ActualValue { get; set; }
        public decimal? TargetValue { get; set; }
        public string? Note { get; set; }
    }

    private static (string Category, string Note, string ActionPlan, string? AuthorName) ParseVarianceComment(string body)
    {
        if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith("{"))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                string cat = root.TryGetProperty("category", out var c) ? (c.GetString() ?? "VARIANCE") : "VARIANCE";
                string note = root.TryGetProperty("note", out var n) ? (n.GetString() ?? "") : body;
                string action = root.TryGetProperty("actionPlan", out var a) ? (a.GetString() ?? "") : "";
                string? author = root.TryGetProperty("authorName", out var au) ? au.GetString() : null;
                return (cat, note, action, author);
            }
            catch { }
        }
        return ("VARIANCE", body ?? "", "", null);
    }

    [HttpGet("kpis/{kpiId:guid}/dossier")]
    public async Task<IActionResult> GetKpiDossier(Guid kpiId)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound(new { error = "KPI not found." });

        var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId);
        var persp = obj is null ? null : await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == obj.PerspectiveId);
        var ownerEmp = kpi.OwnerEmployeeId.HasValue
            ? await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == kpi.OwnerEmployeeId.Value)
            : null;
        var ownerUnit = kpi.OwnerUnitId.HasValue
            ? await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == kpi.OwnerUnitId.Value)
            : null;
        var parentUnit = ownerUnit?.ParentUnitId is Guid puid
            ? await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == puid)
            : null;

        var rawActuals = await _db.PerformanceActuals.AsNoTracking()
            .Where(a => a.KpiId == kpiId)
            .ToListAsync();
        var periodIds = rawActuals.Select(a => a.PeriodId).Distinct().ToList();
        var periodMap = periodIds.Count == 0
            ? new Dictionary<Guid, FiscalPeriod>()
            : await _db.FiscalPeriods.AsNoTracking().Where(p => periodIds.Contains(p.PeriodId)).ToDictionaryAsync(p => p.PeriodId);

        var historicalLogs = rawActuals
            .OrderBy(a => periodMap.TryGetValue(a.PeriodId, out var p) ? p.SequenceNo : 999)
            .ThenBy(a => a.SubmittedAtUtc ?? a.ServerReceivedAtUtc)
            .Select(a =>
            {
                var p = periodMap.TryGetValue(a.PeriodId, out var per) ? per : null;
                decimal score = Math.Round(a.AchievementPct ?? 0m, 1);
                string band = score >= 90m ? "EXCEEDING" : score >= 80m ? "ON_TRACK" : score >= 70m ? "WATCH" : "CRITICAL";
                return new
                {
                    actualId = a.ActualId,
                    periodId = a.PeriodId,
                    period = p?.LabelEn ?? p?.PeriodCode ?? "Period",
                    periodCode = p?.PeriodCode ?? "",
                    target = a.TargetValue.HasValue ? $"{a.TargetValue.Value:0.##}{(kpi.UnitOfMeasure == "%" ? "%" : "")}" : $"{kpi.AnnualTargetValue:0.##}",
                    actual = a.RawActualValue.HasValue ? $"{a.RawActualValue.Value:0.##}{(kpi.UnitOfMeasure == "%" ? "%" : "")}" : "—",
                    scorePct = score,
                    status = band,
                    verificationStatus = a.VerificationStatus ?? a.Status,
                    submittedBy = a.SubmittedBy ?? "system",
                    verifiedBy = a.VerifiedBy,
                    timestamp = (a.VerifiedAtUtc ?? a.SubmittedAtUtc ?? a.ServerReceivedAtUtc ?? DateTimeOffset.UtcNow).ToString("yyyy-MM-dd HH:mm")
                };
            }).ToList();

        var comments = await _db.CollaborationComments.AsNoTracking()
            .Where(c => c.EntityType == "KPI_VARIANCE" && c.EntityId == kpiId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync();
        var varianceNotes = comments.Select(c =>
        {
            var parsed = ParseVarianceComment(c.Body);
            return new
            {
                commentId = c.CommentId,
                category = parsed.Category,
                author = !string.IsNullOrWhiteSpace(parsed.AuthorName) ? parsed.AuthorName! : c.AuthorUserId,
                authorUserId = c.AuthorUserId,
                timestamp = c.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm"),
                note = parsed.Note,
                actionPlan = parsed.ActionPlan,
                isResolved = c.IsResolved
            };
        }).ToList();

        return Ok(new
        {
            kpiId = kpi.KpiId,
            kpiCode = kpi.KpiCode,
            kpiName = kpi.NameEn,
            perspective = persp?.NameEn ?? "Strategic Perspective",
            objectiveCode = obj?.ObjectiveCode ?? "—",
            owner = new
            {
                primaryOwner = ownerEmp?.FullNameEn ?? "EPMS Unit Scorecard Lead",
                ownerRole = ownerEmp is not null ? "KPI Accountable Owner" : "Performance Governance Owner",
                ownerEmail = ownerEmp?.Email ?? "governance@epss.gov.et",
                directorate = ownerUnit?.NameEn ?? persp?.NameEn ?? "Enterprise Operations",
                executiveSponsor = parentUnit?.NameEn ?? "Executive Balanced Scorecard Committee",
                dataSteward = "Strategic Planning & Monitoring Directorate",
                verificationLevel = string.IsNullOrWhiteSpace(kpi.MinVerificationLevel) ? "MANAGER" : kpi.MinVerificationLevel,
                slaCadence = "Monthly · Due 5th Business Day"
            },
            historicalLogs,
            varianceNotes
        });
    }

    [HttpPost("kpis/{kpiId:guid}/variance-notes")]
    public async Task<IActionResult> AddKpiVarianceNote(Guid kpiId, VarianceNoteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Note))
            return BadRequest(new { error = "ERR_VALIDATION", details = "Variance note text is required." });
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound(new { error = "KPI not found." });

        var cat = string.IsNullOrWhiteSpace(req.Category) ? "VARIANCE" : req.Category.Trim().ToUpperInvariant();
        if (cat is not ("VERIFIED" or "VARIANCE" or "ROOT_CAUSE" or "ACTION_PLAN")) cat = "VARIANCE";

        var authorDisplay = !string.IsNullOrWhiteSpace(_user.DisplayName) ? _user.DisplayName : (_user.UserId ?? "Executive Reviewer");
        var payload = JsonSerializer.Serialize(new
        {
            category = cat,
            note = req.Note.Trim(),
            actionPlan = (req.ActionPlan ?? "").Trim(),
            authorName = authorDisplay
        });
        var comment = new CollaborationComment
        {
            CommentId = Guid.NewGuid(),
            EntityType = "KPI_VARIANCE",
            EntityId = kpiId,
            AuthorUserId = _user.UserId ?? "system",
            Body = payload,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.CollaborationComments.Add(comment);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpiId, "VARIANCE_NOTE_ADDED", _user.UserId, null, $"{kpi.KpiCode}:{cat}:{req.Note.Trim()}", null);

        return Ok(new
        {
            commentId = comment.CommentId,
            category = cat,
            author = authorDisplay,
            authorUserId = comment.AuthorUserId,
            timestamp = comment.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm"),
            note = req.Note.Trim(),
            actionPlan = (req.ActionPlan ?? "").Trim(),
            isResolved = comment.IsResolved
        });
    }

    [HttpPut("kpis/variance-notes/{commentId:guid}")]
    public async Task<IActionResult> UpdateKpiVarianceNote(Guid commentId, VarianceNoteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Note))
            return BadRequest(new { error = "ERR_VALIDATION", details = "Variance note text is required." });
        var comment = await _db.CollaborationComments.FirstOrDefaultAsync(c => c.CommentId == commentId && c.EntityType == "KPI_VARIANCE");
        if (comment is null) return NotFound(new { error = "Variance note not found." });

        var oldBody = comment.Body;
        var prev = ParseVarianceComment(comment.Body);
        var cat = string.IsNullOrWhiteSpace(req.Category) ? prev.Category : req.Category.Trim().ToUpperInvariant();
        if (cat is not ("VERIFIED" or "VARIANCE" or "ROOT_CAUSE" or "ACTION_PLAN")) cat = prev.Category;
        var authorDisplay = !string.IsNullOrWhiteSpace(prev.AuthorName) ? prev.AuthorName! : (!string.IsNullOrWhiteSpace(_user.DisplayName) ? _user.DisplayName : comment.AuthorUserId);

        comment.Body = JsonSerializer.Serialize(new
        {
            category = cat,
            note = req.Note.Trim(),
            actionPlan = (req.ActionPlan ?? "").Trim(),
            authorName = authorDisplay
        });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", comment.EntityId, "VARIANCE_NOTE_UPDATED", _user.UserId, oldBody, comment.Body, null);

        return Ok(new
        {
            commentId = comment.CommentId,
            category = cat,
            author = authorDisplay,
            authorUserId = comment.AuthorUserId,
            timestamp = comment.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm"),
            note = req.Note.Trim(),
            actionPlan = (req.ActionPlan ?? "").Trim(),
            isResolved = comment.IsResolved
        });
    }

    [HttpDelete("kpis/variance-notes/{commentId:guid}")]
    public async Task<IActionResult> DeleteKpiVarianceNote(Guid commentId)
    {
        var comment = await _db.CollaborationComments.FirstOrDefaultAsync(c => c.CommentId == commentId && c.EntityType == "KPI_VARIANCE");
        if (comment is null) return NotFound(new { error = "Variance note not found." });
        var kpiId = comment.EntityId;
        var oldBody = comment.Body;
        _db.CollaborationComments.Remove(comment);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpiId, "VARIANCE_NOTE_DELETED", _user.UserId, oldBody, null, null);
        return Ok(new { deleted = true, commentId });
    }

    [HttpPost("kpis/{kpiId:guid}/actual-logs")]
    public async Task<IActionResult> LogKpiActualEntry(Guid kpiId, LogKpiActualRequest req)
    {
        var kpi = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == kpiId);
        if (kpi is null) return NotFound(new { error = "KPI not found." });

        FiscalPeriod? period = null;
        if (req.PeriodId is Guid pid)
            period = await _db.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodId == pid);
        if (period is null)
        {
            var obj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId);
            if (obj is not null)
                period = await _db.FiscalPeriods.AsNoTracking()
                    .Where(p => p.CycleId == obj.CycleId && p.PeriodType == "QUARTERLY")
                    .OrderByDescending(p => p.SequenceNo)
                    .FirstOrDefaultAsync()
                    ?? await _db.FiscalPeriods.AsNoTracking()
                        .Where(p => p.CycleId == obj.CycleId)
                        .OrderByDescending(p => p.SequenceNo)
                        .FirstOrDefaultAsync();
        }
        if (period is null) return BadRequest(new { error = "ERR_VALIDATION", details = "No fiscal period found for this KPI." });

        decimal target = req.TargetValue ?? kpi.AnnualTargetValue ?? 100m;
        bool lowerBetter = string.Equals(kpi.Direction, "LOWER_IS_BETTER", StringComparison.OrdinalIgnoreCase)
            || string.Equals(kpi.KpiType, ScoringCodes.LowerIsBetter, StringComparison.OrdinalIgnoreCase);
        decimal scorePct;
        if (lowerBetter)
        {
            if (target <= 0m)
            {
                decimal pen = kpi.ZeroTargetPenaltyScale ?? 50000m;
                scorePct = pen > 0m ? Math.Max(0m, 100m - (req.ActualValue / pen) * 100m) : (req.ActualValue <= 0m ? 100m : 0m);
            }
            else
            {
                scorePct = req.ActualValue > 0m ? Math.Min(kpi.CapPct > 0 ? kpi.CapPct : 120m, (target / req.ActualValue) * 100m) : 100m;
            }
        }
        else
        {
            scorePct = target > 0m ? Math.Min(kpi.CapPct > 0 ? kpi.CapPct : 120m, (req.ActualValue / target) * 100m) : 100m;
        }
        scorePct = Math.Round(Math.Max(kpi.FloorPct, scorePct), 2);

        var now = DateTimeOffset.UtcNow;
        var actualRow = new PerformanceActual
        {
            ActualId = Guid.NewGuid(),
            KpiId = kpi.KpiId,
            PeriodId = period.PeriodId,
            SubjectType = kpi.OwnerUnitId.HasValue ? ScoringCodes.SubjectUnit : "EMPLOYEE",
            SubjectId = kpi.OwnerUnitId ?? kpi.OwnerEmployeeId ?? Guid.Empty,
            TargetValue = target,
            RawActualValue = req.ActualValue,
            AchievementPct = scorePct,
            Status = "VERIFIED",
            VerificationLevel = "MANAGER",
            VerificationStatus = "VERIFIED",
            SubmittedBy = _user.UserId ?? "executive",
            SubmittedAtUtc = now,
            VerifiedBy = _user.UserId ?? "executive",
            VerifiedAtUtc = now,
            ServerReceivedAtUtc = now,
            SourceSystem = "EXECUTIVE_MATRIX"
        };
        _db.PerformanceActuals.Add(actualRow);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("KPI", kpi.KpiId, "ACTUAL_LOGGED", _user.UserId, null, $"{kpi.KpiCode}:{period.PeriodCode}:actual={req.ActualValue}:score={scorePct:0.0}%", scorePct);

        string band = scorePct >= 90m ? "EXCEEDING" : scorePct >= 80m ? "ON_TRACK" : scorePct >= 70m ? "WATCH" : "CRITICAL";
        return Ok(new
        {
            actualId = actualRow.ActualId,
            period = period.LabelEn,
            periodCode = period.PeriodCode,
            target = $"{target:0.##}{(kpi.UnitOfMeasure == "%" ? "%" : "")}",
            actual = $"{req.ActualValue:0.##}{(kpi.UnitOfMeasure == "%" ? "%" : "")}",
            scorePct = Math.Round(scorePct, 1),
            status = band,
            submittedBy = actualRow.SubmittedBy,
            timestamp = now.ToString("yyyy-MM-dd HH:mm")
        });
    }
}
