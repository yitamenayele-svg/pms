using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Enterprise Schema v4.0 API surface (/api/v1/v4):
/// Regions, JobGrades, Matrix ReportingLines, OrgClosure hierarchy, Multi-Currency &amp; FX Conversion,
/// CascadeMap + CascadeRun + CascadeLineage, ScoreCalculationRun + Scorecard/ScorecardLine/ScoringBand,
/// Data Quality Validation Engine, PeerGroup Benchmarking, Strategy Map Versioning/Layout,
/// InitiativeProgress, AlertRule, Translations, and RLS UserOrgAccess.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/v4")]
public sealed class ApiV4EnterpriseController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    private readonly OrgClosureService _orgClosure;
    private readonly CurrencyConversionService _currencyService;
    private readonly CascadeExecutionService _cascadeService;
    private readonly ScoreCalculationRunService _scoreRunService;
    private readonly DataQualityEngineService _dqService;

    public ApiV4EnterpriseController(
        EpmsDbContext db,
        IAuditService audit,
        ICurrentUser user,
        OrgClosureService orgClosure,
        CurrencyConversionService currencyService,
        CascadeExecutionService cascadeService,
        ScoreCalculationRunService scoreRunService,
        DataQualityEngineService dqService)
    {
        _db = db;
        _audit = audit;
        _user = user;
        _orgClosure = orgClosure;
        _currencyService = currencyService;
        _cascadeService = cascadeService;
        _scoreRunService = scoreRunService;
        _dqService = dqService;
    }

    private string ActorId => _user.UserId ?? "system";

    // -------------------- 1. Regions, JobGrades, Matrix Reporting & OrgClosure --------------------

    public sealed class CreateRegionRequest
    {
        public string RegionCode { get; set; } = string.Empty;
        public string RegionName { get; set; } = string.Empty;
        public Guid? ParentRegionId { get; set; }
        public Guid? LegalEntityId { get; set; }
    }

    [HttpGet("regions")]
    public async Task<IActionResult> ListRegions()
        => Ok(await _db.Regions.AsNoTracking().OrderBy(r => r.RegionCode).ToListAsync());

    [HttpPost("regions")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateRegion(CreateRegionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.RegionCode) || string.IsNullOrWhiteSpace(req.RegionName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "RegionCode and RegionName are required." });

        var code = req.RegionCode.Trim().ToUpperInvariant();
        if (await _db.Regions.AnyAsync(r => r.RegionCode == code))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"Region '{code}' already exists." });

        var entity = new Region
        {
            RegionCode = code,
            RegionName = req.RegionName.Trim(),
            ParentRegionId = req.ParentRegionId,
            LegalEntityId = req.LegalEntityId,
            IsActive = true
        };
        _db.Regions.Add(entity);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("Region", entity.RegionId, "REGION_CREATED", ActorId, null, JsonSerializer.Serialize(entity), null);
        return Created($"/api/v1/v4/regions/{entity.RegionId}", entity);
    }

    public sealed class CreateJobGradeRequest
    {
        public string JobGradeCode { get; set; } = string.Empty;
        public string JobGradeName { get; set; } = string.Empty;
        public int GradeLevel { get; set; } = 1;
    }

    [HttpGet("job-grades")]
    public async Task<IActionResult> ListJobGrades()
        => Ok(await _db.JobGrades.AsNoTracking().OrderBy(g => g.GradeLevel).ThenBy(g => g.JobGradeCode).ToListAsync());

    [HttpPost("job-grades")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateJobGrade(CreateJobGradeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.JobGradeCode) || string.IsNullOrWhiteSpace(req.JobGradeName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "JobGradeCode and JobGradeName are required." });

        var code = req.JobGradeCode.Trim().ToUpperInvariant();
        if (await _db.JobGrades.AnyAsync(g => g.JobGradeCode == code))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"JobGrade '{code}' already exists." });

        var entity = new JobGrade
        {
            JobGradeCode = code,
            JobGradeName = req.JobGradeName.Trim(),
            GradeLevel = req.GradeLevel,
            IsActive = true
        };
        _db.JobGrades.Add(entity);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/job-grades/{entity.JobGradeId}", entity);
    }

    public sealed class CreateReportingLineRequest
    {
        public Guid EmployeeId { get; set; }
        public Guid ManagerEmployeeId { get; set; }
        public string RelationshipType { get; set; } = "Functional";
        public decimal Weight { get; set; } = 100m;
    }

    [HttpGet("reporting-lines")]
    public async Task<IActionResult> ListReportingLines(Guid? employeeId)
    {
        var q = _db.EmployeeReportingLines.AsNoTracking().Where(l => l.IsActive);
        if (employeeId is Guid eid) q = q.Where(l => l.EmployeeId == eid || l.ManagerEmployeeId == eid);
        return Ok(await q.OrderByDescending(l => l.Weight).Take(300).ToListAsync());
    }

    [HttpPost("reporting-lines")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> CreateReportingLine(CreateReportingLineRequest req)
    {
        if (req.EmployeeId == Guid.Empty || req.ManagerEmployeeId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "EmployeeId and ManagerEmployeeId are required." });
        if (req.EmployeeId == req.ManagerEmployeeId)
            return BadRequest(new { error = "ERR_SELF_REPORTING", details = "An employee cannot report to themselves." });

        var existingLines = await _db.EmployeeReportingLines.AsNoTracking()
            .Where(l => l.IsActive)
            .Select(l => new { l.EmployeeId, l.ManagerEmployeeId })
            .ToListAsync();
        if (OrgHierarchyValidator.WouldCreateSupervisorCycle(existingLines.Select(l => (l.EmployeeId, (Guid?)l.ManagerEmployeeId)), req.EmployeeId, req.ManagerEmployeeId))
            return BadRequest(new { error = "ERR_SUPERVISOR_CYCLE", details = "Matrix reporting line would create a circular reporting loop." });

        var entity = new EmployeeReportingLine
        {
            EmployeeId = req.EmployeeId,
            ManagerEmployeeId = req.ManagerEmployeeId,
            RelationshipType = string.IsNullOrWhiteSpace(req.RelationshipType) ? "Functional" : req.RelationshipType.Trim(),
            Weight = req.Weight,
            IsActive = true
        };
        _db.EmployeeReportingLines.Add(entity);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("EmployeeReportingLine", entity.ReportingLineId, "REPORTING_LINE_CREATED", ActorId, null, JsonSerializer.Serialize(entity), null);
        return Created($"/api/v1/v4/reporting-lines/{entity.ReportingLineId}", entity);
    }

    [HttpGet("org-closure")]
    public async Task<IActionResult> ListOrgClosure(Guid? ancestorUnitId)
    {
        var q = _db.OrgClosureNodes.AsNoTracking().AsQueryable();
        if (ancestorUnitId is Guid aid) q = q.Where(c => c.AncestorUnitId == aid);
        var items = await q.OrderBy(c => c.Depth).Take(500).ToListAsync();
        return Ok(new { totalPairs = await _db.OrgClosureNodes.CountAsync(), items });
    }

    [HttpPost("org-closure/rebuild")]
    [Authorize(Policy = EpmsPolicies.OrgManage)]
    public async Task<IActionResult> RebuildOrgClosure(CancellationToken ct)
    {
        int pairs = await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("OrgClosureNode", null, "ORG_CLOSURE_REBUILT", ActorId, null, $"{{\"pairs\":{pairs}}}", null, ct: ct);
        return Ok(new { pairs, rebuiltAtUtc = DateTimeOffset.UtcNow });
    }

    // -------------------- 2. Multi-Currency & FX Conversion --------------------

    public sealed class CreateCurrencyRequest
    {
        public string CurrencyCode { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public string? Symbol { get; set; }
        public bool IsBaseCurrency { get; set; }
    }

    [HttpGet("currencies")]
    public async Task<IActionResult> ListCurrencies()
        => Ok(await _db.Currencies.AsNoTracking().OrderByDescending(c => c.IsBaseCurrency).ThenBy(c => c.CurrencyCode).ToListAsync());

    [HttpPost("currencies")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateCurrency(CreateCurrencyRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.CurrencyCode) || string.IsNullOrWhiteSpace(req.CurrencyName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "CurrencyCode and CurrencyName are required." });

        var code = req.CurrencyCode.Trim().ToUpperInvariant();
        if (await _db.Currencies.AnyAsync(c => c.CurrencyCode == code))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"Currency '{code}' already exists." });

        var entity = new Currency
        {
            CurrencyCode = code,
            CurrencyName = req.CurrencyName.Trim(),
            Symbol = req.Symbol?.Trim(),
            IsBaseCurrency = req.IsBaseCurrency,
            IsActive = true
        };
        _db.Currencies.Add(entity);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/currencies/{entity.CurrencyId}", entity);
    }

    [HttpGet("exchange-rates")]
    public async Task<IActionResult> ListExchangeRatesV4(string? fromCurrency, string? toCurrency)
    {
        var q = _db.ExchangeRates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(fromCurrency)) q = q.Where(r => r.FromCurrency == fromCurrency.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(toCurrency)) q = q.Where(r => r.ToCurrency == toCurrency.Trim().ToUpperInvariant());
        return Ok(await q.OrderByDescending(r => r.RateDate).Take(200).ToListAsync());
    }

    public sealed class CreateExchangeRateV4Request
    {
        public string FromCurrency { get; set; } = "USD";
        public string ToCurrency { get; set; } = "ETB";
        public DateTime? RateDate { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public decimal Rate { get; set; }
        public string? Source { get; set; }
    }

    [HttpPost("exchange-rates")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateExchangeRateV4(CreateExchangeRateV4Request req)
    {
        if (string.IsNullOrWhiteSpace(req.FromCurrency) || string.IsNullOrWhiteSpace(req.ToCurrency) || req.Rate <= 0m)
            return BadRequest(new { error = "ERR_VALIDATION", details = "FromCurrency, ToCurrency, and positive Rate are required." });

        var rate = new ExchangeRate
        {
            FromCurrency = req.FromCurrency.Trim().ToUpperInvariant(),
            ToCurrency = req.ToCurrency.Trim().ToUpperInvariant(),
            RateDate = (req.RateDate ?? DateTime.UtcNow).Date,
            EffectiveTo = req.EffectiveTo?.Date,
            Rate = req.Rate,
            Source = string.IsNullOrWhiteSpace(req.Source) ? "Treasury Desk" : req.Source.Trim()
        };
        _db.ExchangeRates.Add(rate);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/exchange-rates/{rate.RateId}", rate);
    }

    public sealed class ConvertCurrencyRequest
    {
        public decimal Amount { get; set; }
        public string FromCurrency { get; set; } = "USD";
        public string ToCurrency { get; set; } = "ETB";
        public DateTime? AsOfDate { get; set; }
    }

    [HttpPost("currencies/convert")]
    public async Task<IActionResult> ConvertCurrency(ConvertCurrencyRequest req, CancellationToken ct)
    {
        try
        {
            var result = await _currencyService.ConvertAsync(req.Amount, req.FromCurrency, req.ToCurrency, req.AsOfDate, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = "ERR_FX_RATE_MISSING", details = ex.Message });
        }
    }

    // -------------------- 3. CascadeMap, AllocationRules, CascadeRuns & Lineage --------------------

    public sealed class CreateCascadeMapRequest
    {
        public Guid SourceKpiId { get; set; }
        public Guid TargetKpiId { get; set; }
        public string CascadeType { get; set; } = "Allocate";
        public string? AllocationMethod { get; set; }
        public string? FormulaExpression { get; set; }
        public bool PreserveManualAdjustments { get; set; } = true;
    }

    [HttpGet("cascade-maps")]
    public async Task<IActionResult> ListCascadeMaps()
    {
        var maps = await _db.CascadeMaps.AsNoTracking().Where(m => m.IsActive).ToListAsync();
        var kpis = await _db.KPIs.AsNoTracking().ToDictionaryAsync(k => k.KpiId, k => new { k.KpiCode, k.NameEn });
        return Ok(maps.Select(m => new
        {
            m.CascadeMapId,
            m.SourceKpiId,
            sourceKpiLabel = kpis.TryGetValue(m.SourceKpiId, out var sk) ? $"{sk.KpiCode} — {sk.NameEn}" : m.SourceKpiId.ToString(),
            m.TargetKpiId,
            targetKpiLabel = kpis.TryGetValue(m.TargetKpiId, out var tk) ? $"{tk.KpiCode} — {tk.NameEn}" : m.TargetKpiId.ToString(),
            m.CascadeType,
            m.AllocationMethod,
            m.FormulaExpression,
            m.PreserveManualAdjustments,
            m.IsActive
        }));
    }

    [HttpPost("cascade-maps")]
    [Authorize(Policy = EpmsPolicies.CascadingAllocate)]
    public async Task<IActionResult> CreateCascadeMap(CreateCascadeMapRequest req)
    {
        if (req.SourceKpiId == Guid.Empty || req.TargetKpiId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "SourceKpiId and TargetKpiId are required." });

        var existingEdges = await _db.CascadeMaps.AsNoTracking()
            .Where(m => m.IsActive)
            .Select(m => new ValueTuple<Guid, Guid>(m.SourceKpiId, m.TargetKpiId))
            .ToListAsync();

        if (CascadeGraph.IsDuplicate(existingEdges, req.SourceKpiId, req.TargetKpiId))
            return Conflict(new { error = "ERR_CASCADE_DUPLICATE", details = "An active cascade map already exists between these KPIs." });
        if (CascadeGraph.WouldCreateCycle(existingEdges, req.SourceKpiId, req.TargetKpiId))
            return BadRequest(new { error = "ERR_CASCADE_CYCLE", details = "Circular KPI cascade relationships are forbidden." });

        var map = new CascadeMap
        {
            SourceKpiId = req.SourceKpiId,
            TargetKpiId = req.TargetKpiId,
            CascadeType = string.IsNullOrWhiteSpace(req.CascadeType) ? "Allocate" : req.CascadeType.Trim(),
            AllocationMethod = req.AllocationMethod,
            FormulaExpression = req.FormulaExpression,
            PreserveManualAdjustments = req.PreserveManualAdjustments,
            IsActive = true
        };
        _db.CascadeMaps.Add(map);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("CascadeMap", map.CascadeMapId, "CASCADE_MAP_CREATED", ActorId, null, JsonSerializer.Serialize(map), null);
        return Created($"/api/v1/v4/cascade-maps/{map.CascadeMapId}", map);
    }

    public sealed class CreateAllocationRuleRequest
    {
        public Guid CascadeMapId { get; set; }
        public Guid OrgUnitId { get; set; }
        public decimal FactorValue { get; set; } = 1m;
        public Guid? PeriodId { get; set; }
    }

    [HttpGet("allocation-rules")]
    public async Task<IActionResult> ListAllocationRules(Guid? cascadeMapId)
    {
        var q = _db.CascadeAllocationRules.AsNoTracking().Where(r => r.IsActive);
        if (cascadeMapId is Guid mid) q = q.Where(r => r.CascadeMapId == mid);
        return Ok(await q.ToListAsync());
    }

    [HttpPost("allocation-rules")]
    [Authorize(Policy = EpmsPolicies.CascadingAllocate)]
    public async Task<IActionResult> CreateAllocationRule(CreateAllocationRuleRequest req)
    {
        if (req.CascadeMapId == Guid.Empty || req.OrgUnitId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "CascadeMapId and OrgUnitId are required." });

        var rule = new CascadeAllocationRule
        {
            CascadeMapId = req.CascadeMapId,
            OrgUnitId = req.OrgUnitId,
            FactorValue = req.FactorValue,
            PeriodId = req.PeriodId,
            IsActive = true
        };
        _db.CascadeAllocationRules.Add(rule);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/allocation-rules/{rule.AllocationRuleId}", rule);
    }

    public sealed class ExecuteCascadeRunRequest
    {
        public Guid CycleId { get; set; }
        public Guid PeriodId { get; set; }
    }

    [HttpPost("cascade-runs/execute")]
    [Authorize(Policy = EpmsPolicies.CascadingAllocate)]
    public async Task<IActionResult> ExecuteCascadeRun(ExecuteCascadeRunRequest req, CancellationToken ct)
    {
        if (req.CycleId == Guid.Empty || req.PeriodId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "CycleId and PeriodId are required." });

        var run = await _cascadeService.ExecuteRunAsync(req.CycleId, req.PeriodId, ActorId, ct);
        await _audit.AppendAsync("CascadeRun", run.CascadeRunId, "CASCADE_RUN_EXECUTED", ActorId, null, JsonSerializer.Serialize(run), null, ct: ct);
        return Ok(run);
    }

    [HttpGet("cascade-runs")]
    public async Task<IActionResult> ListCascadeRuns(Guid? cycleId)
    {
        var q = _db.CascadeRuns.AsNoTracking().AsQueryable();
        if (cycleId is Guid cid) q = q.Where(r => r.CycleId == cid);
        return Ok(await q.OrderByDescending(r => r.CreatedAtUtc).Take(100).ToListAsync());
    }

    [HttpGet("cascade-lineage")]
    public async Task<IActionResult> ListCascadeLineage(Guid? cascadeRunId, Guid? periodId)
    {
        var q = _db.CascadeLineages.AsNoTracking().AsQueryable();
        if (cascadeRunId is Guid rid) q = q.Where(l => l.CascadeRunId == rid);
        if (periodId is Guid pid) q = q.Where(l => l.PeriodId == pid);
        var items = await q.OrderByDescending(l => l.ComputedAtUtc).Take(300).ToListAsync();
        var kpis = await _db.KPIs.AsNoTracking().ToDictionaryAsync(k => k.KpiId, k => k.KpiCode + " — " + k.NameEn);
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        return Ok(items.Select(l => new
        {
            l.CascadeLineageId,
            l.CascadeRunId,
            l.ParentKpiId,
            parentKpiName = kpis.GetValueOrDefault(l.ParentKpiId, l.ParentKpiId.ToString()),
            l.ChildKpiId,
            childKpiName = kpis.GetValueOrDefault(l.ChildKpiId, l.ChildKpiId.ToString()),
            l.OrgUnitId,
            orgUnitName = units.GetValueOrDefault(l.OrgUnitId, l.OrgUnitId.ToString()),
            l.PeriodId,
            l.ComputedValue,
            l.CascadeType,
            l.ComputedAtUtc
        }));
    }

    // -------------------- 4. ScoreCalculationRun, Scorecard, ScorecardLine, Bands & Comments --------------------

    public sealed class ExecuteScoreRunRequest
    {
        public Guid CycleId { get; set; }
        public Guid PeriodId { get; set; }
        public Guid? OrgUnitId { get; set; }
        public bool IsFinal { get; set; }
    }

    [HttpPost("score-runs/execute")]
    [Authorize(Policy = EpmsPolicies.ScoringFinalize)]
    public async Task<IActionResult> ExecuteScoreRun(ExecuteScoreRunRequest req, CancellationToken ct)
    {
        if (req.CycleId == Guid.Empty || req.PeriodId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "CycleId and PeriodId are required." });

        var run = await _scoreRunService.ExecuteRunAsync(req.CycleId, req.PeriodId, req.OrgUnitId, req.IsFinal, ActorId, ct);
        await _audit.AppendAsync("ScoreCalculationRun", run.ScoreCalculationRunId, "SCORE_RUN_EXECUTED", ActorId, null, JsonSerializer.Serialize(run), null, ct: ct);
        return Ok(run);
    }

    [HttpGet("score-runs")]
    public async Task<IActionResult> ListScoreRuns(Guid? cycleId, Guid? periodId)
    {
        var q = _db.ScoreCalculationRuns.AsNoTracking().AsQueryable();
        if (cycleId is Guid cid) q = q.Where(r => r.CycleId == cid);
        if (periodId is Guid pid) q = q.Where(r => r.PeriodId == pid);
        return Ok(await q.OrderByDescending(r => r.CreatedAtUtc).Take(100).ToListAsync());
    }

    [HttpGet("scorecards")]
    public async Task<IActionResult> ListScorecards(Guid? orgUnitId, Guid? periodId)
    {
        var q = _db.Scorecards.AsNoTracking().AsQueryable();
        if (orgUnitId is Guid uid) q = q.Where(s => s.OrgUnitId == uid);
        if (periodId is Guid pid) q = q.Where(s => s.PeriodId == pid);
        var items = await q.OrderByDescending(s => s.CreatedAtUtc).Take(200).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        return Ok(items.Select(s => new
        {
            s.ScorecardId,
            s.CycleId,
            s.OrgUnitId,
            orgUnitName = units.GetValueOrDefault(s.OrgUnitId, s.OrgUnitId.ToString()),
            s.PeriodId,
            s.Status,
            s.OverallScore,
            s.OverallRAG,
            s.LastCalculationRunId,
            s.CreatedAtUtc
        }));
    }

    [HttpGet("scorecard-lines")]
    public async Task<IActionResult> ListScorecardLines(Guid? scoreCalculationRunId, Guid? orgUnitId, string? lineType)
    {
        var q = _db.ScorecardLines.AsNoTracking().AsQueryable();
        if (scoreCalculationRunId is Guid rid) q = q.Where(l => l.ScoreCalculationRunId == rid);
        if (orgUnitId is Guid uid) q = q.Where(l => l.OrgUnitId == uid);
        if (!string.IsNullOrWhiteSpace(lineType)) q = q.Where(l => l.LineType == lineType);
        return Ok(await q.OrderByDescending(l => l.CalculatedAtUtc).Take(500).ToListAsync());
    }

    public sealed class CreateScorecardCommentRequest
    {
        public Guid ScorecardId { get; set; }
        public Guid? PerspectiveId { get; set; }
        public Guid PeriodId { get; set; }
        public string CommentText { get; set; } = string.Empty;
    }

    [HttpGet("scorecard-comments")]
    public async Task<IActionResult> ListScorecardComments(Guid? scorecardId)
    {
        var q = _db.ScorecardComments.AsNoTracking().AsQueryable();
        if (scorecardId is Guid sid) q = q.Where(c => c.ScorecardId == sid);
        return Ok(await q.OrderByDescending(c => c.CreatedAtUtc).Take(200).ToListAsync());
    }

    [HttpPost("scorecard-comments")]
    public async Task<IActionResult> CreateScorecardComment(CreateScorecardCommentRequest req)
    {
        if (req.ScorecardId == Guid.Empty || string.IsNullOrWhiteSpace(req.CommentText))
            return BadRequest(new { error = "ERR_VALIDATION", details = "ScorecardId and CommentText are required." });

        var entity = new ScorecardComment
        {
            ScorecardId = req.ScorecardId,
            PerspectiveId = req.PerspectiveId,
            PeriodId = req.PeriodId,
            CommentText = req.CommentText.Trim(),
            AuthorEmployeeId = _user.EmployeeId,
            AuthorUserId = ActorId
        };
        _db.ScorecardComments.Add(entity);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/scorecard-comments/{entity.CommentId}", entity);
    }

    [HttpGet("scoring-bands")]
    public async Task<IActionResult> ListScoringBands(Guid? kpiId)
    {
        var q = _db.ScoringBands.AsNoTracking().AsQueryable();
        if (kpiId is Guid kid) q = q.Where(b => b.KpiId == kid || b.KpiId == null);
        return Ok(await q.OrderBy(b => b.MinValue).ToListAsync());
    }

    [HttpPost("scoring-bands")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateScoringBand(ScoringBand band)
    {
        if (string.IsNullOrWhiteSpace(band.BandName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "BandName is required." });
        band.ScoringBandId = Guid.NewGuid();
        _db.ScoringBands.Add(band);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/scoring-bands/{band.ScoringBandId}", band);
    }

    [HttpGet("weighting-rules")]
    public async Task<IActionResult> ListWeightingRules()
        => Ok(await _db.WeightingRules.AsNoTracking().ToListAsync());

    [HttpPost("weighting-rules")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateWeightingRule(WeightingRule rule)
    {
        rule.WeightingRuleId = Guid.NewGuid();
        _db.WeightingRules.Add(rule);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/weighting-rules/{rule.WeightingRuleId}", rule);
    }

    // -------------------- 5. Data Quality Engine --------------------

    [HttpGet("validation-rules")]
    public async Task<IActionResult> ListValidationRules()
        => Ok(await _db.ValidationRules.AsNoTracking().OrderBy(r => r.RuleCode).ToListAsync());

    [HttpPost("validation-rules")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateValidationRule(ValidationRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.RuleCode))
            return BadRequest(new { error = "ERR_VALIDATION", details = "RuleCode is required." });
        rule.ValidationRuleId = Guid.NewGuid();
        rule.RuleCode = rule.RuleCode.Trim().ToUpperInvariant();
        if (await _db.ValidationRules.AnyAsync(r => r.RuleCode == rule.RuleCode))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"RuleCode '{rule.RuleCode}' already exists." });
        _db.ValidationRules.Add(rule);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/validation-rules/{rule.ValidationRuleId}", rule);
    }

    public sealed class ValidatePeriodRequest
    {
        public Guid PeriodId { get; set; }
        public string SourceSystem { get; set; } = "MANUAL";
    }

    [HttpPost("data-quality/validate-period")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ValidatePeriod(ValidatePeriodRequest req, CancellationToken ct)
    {
        if (req.PeriodId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "PeriodId is required." });

        var batch = await _dqService.ValidatePeriodAsync(req.PeriodId, req.SourceSystem, ActorId, ct);
        await _audit.AppendAsync("DataLoadBatch", batch.DataLoadBatchId, "DATA_QUALITY_VALIDATED", ActorId, null, JsonSerializer.Serialize(batch), null, ct: ct);
        return Ok(batch);
    }

    [HttpGet("validation-results")]
    public async Task<IActionResult> ListValidationResults(string? resolutionStatus, Guid? batchId)
    {
        var q = _db.ValidationResults.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(resolutionStatus)) q = q.Where(r => r.ResolutionStatus == resolutionStatus);
        if (batchId is Guid bid) q = q.Where(r => r.DataLoadBatchId == bid);
        return Ok(await q.OrderByDescending(r => r.CreatedAtUtc).Take(300).ToListAsync());
    }

    public sealed class ResolveValidationRequest
    {
        public string ResolutionStatus { get; set; } = "Resolved"; // Resolved | Ignored
        public string? ResolutionNote { get; set; }
    }

    [HttpPost("validation-results/{id:guid}/resolve")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> ResolveValidationResult(Guid id, ResolveValidationRequest req)
    {
        var item = await _db.ValidationResults.FirstOrDefaultAsync(r => r.ValidationResultId == id);
        if (item is null) return NotFound(new { error = "ERR_NOT_FOUND" });

        var next = req.ResolutionStatus?.Trim() is "Ignored" ? "Ignored" : "Resolved";
        item.ResolutionStatus = next;
        item.ResolutionNote = req.ResolutionNote;
        item.ResolvedAtUtc = DateTimeOffset.UtcNow;
        item.ResolvedBy = ActorId;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("ValidationResult", item.ValidationResultId, "DQ_RESULT_RESOLVED", ActorId, null, $"{{\"status\":\"{next}\"}}", null);
        return Ok(item);
    }

    // -------------------- 6. Peer Groups & Benchmarking --------------------

    [HttpGet("peer-groups")]
    public async Task<IActionResult> ListPeerGroups()
    {
        var groups = await _db.PeerGroups.AsNoTracking().Where(g => g.IsActive).OrderBy(g => g.PeerGroupCode).ToListAsync();
        var members = await _db.PeerGroupMembers.AsNoTracking().ToListAsync();
        return Ok(groups.Select(g => new
        {
            g.PeerGroupId,
            g.PeerGroupCode,
            g.PeerGroupName,
            g.Description,
            memberCount = members.Count(m => m.PeerGroupId == g.PeerGroupId),
            memberUnitIds = members.Where(m => m.PeerGroupId == g.PeerGroupId).Select(m => m.OrgUnitId).ToList()
        }));
    }

    [HttpPost("peer-groups")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreatePeerGroup(PeerGroup group)
    {
        if (string.IsNullOrWhiteSpace(group.PeerGroupCode) || string.IsNullOrWhiteSpace(group.PeerGroupName))
            return BadRequest(new { error = "ERR_VALIDATION", details = "PeerGroupCode and PeerGroupName are required." });

        group.PeerGroupId = Guid.NewGuid();
        group.PeerGroupCode = group.PeerGroupCode.Trim().ToUpperInvariant();
        if (await _db.PeerGroups.AnyAsync(g => g.PeerGroupCode == group.PeerGroupCode))
            return Conflict(new { error = "ERR_DUPLICATE", details = $"PeerGroupCode '{group.PeerGroupCode}' already exists." });

        _db.PeerGroups.Add(group);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/peer-groups/{group.PeerGroupId}", group);
    }

    public sealed class AddPeerMemberRequest { public Guid OrgUnitId { get; set; } }

    [HttpPost("peer-groups/{id:guid}/members")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> AddPeerGroupMember(Guid id, AddPeerMemberRequest req)
    {
        if (req.OrgUnitId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "OrgUnitId is required." });

        bool exists = await _db.PeerGroupMembers.AnyAsync(m => m.PeerGroupId == id && m.OrgUnitId == req.OrgUnitId);
        if (exists) return Conflict(new { error = "ERR_DUPLICATE", details = "OrgUnit is already in this peer group." });

        var member = new PeerGroupMember { PeerGroupId = id, OrgUnitId = req.OrgUnitId, JoinedAtUtc = DateTimeOffset.UtcNow };
        _db.PeerGroupMembers.Add(member);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/peer-groups/{id}/members/{member.PeerGroupMemberId}", member);
    }

    [HttpGet("benchmarks")]
    public async Task<IActionResult> ListBenchmarks(Guid? kpiId, Guid? periodId)
    {
        var q = _db.Benchmarks.AsNoTracking().AsQueryable();
        if (kpiId is Guid kid) q = q.Where(b => b.KpiId == kid);
        if (periodId is Guid pid) q = q.Where(b => b.PeriodId == pid);
        return Ok(await q.ToListAsync());
    }

    [HttpPost("benchmarks")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateBenchmark(Benchmark b)
    {
        b.BenchmarkId = Guid.NewGuid();
        _db.Benchmarks.Add(b);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/benchmarks/{b.BenchmarkId}", b);
    }

    [HttpGet("benchmarks/compare")]
    public async Task<IActionResult> CompareBenchmarks(Guid? peerGroupId, Guid? periodId)
    {
        var memberIds = peerGroupId is Guid pgId
            ? await _db.PeerGroupMembers.AsNoTracking().Where(m => m.PeerGroupId == pgId).Select(m => m.OrgUnitId).ToListAsync()
            : await _db.OrganizationalUnits.AsNoTracking().Where(u => u.IsActive).Take(10).Select(u => u.UnitId).ToListAsync();

        var scorecards = await _db.Scorecards.AsNoTracking()
            .Where(s => memberIds.Contains(s.OrgUnitId) && (periodId == null || s.PeriodId == periodId.Value))
            .ToListAsync();

        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        var benchmarkAvg = await _db.Benchmarks.AsNoTracking()
            .Where(b => (peerGroupId == null || b.PeerGroupId == peerGroupId) && (periodId == null || b.PeriodId == periodId))
            .Select(b => (decimal?)b.BenchmarkValue)
            .AverageAsync() ?? 85m;

        var rows = memberIds.Select(uid =>
        {
            var sc = scorecards.Where(s => s.OrgUnitId == uid).OrderByDescending(s => s.CreatedAtUtc).FirstOrDefault();
            decimal unitScore = sc?.OverallScore ?? 0m;
            return new
            {
                orgUnitId = uid,
                orgUnitName = units.GetValueOrDefault(uid, uid.ToString()),
                unitScore = Math.Round(unitScore, 2),
                benchmarkTarget = Math.Round(benchmarkAvg, 2),
                variance = Math.Round(unitScore - benchmarkAvg, 2),
                ragStatus = sc?.OverallRAG ?? "Pending"
            };
        }).OrderByDescending(r => r.unitScore).ToList();

        return Ok(new { peerGroupId, periodId, benchmarkTarget = Math.Round(benchmarkAvg, 2), rows });
    }

    // -------------------- 7. Strategy Map Versions & Layout Persistence --------------------

    [HttpGet("strategy-map/versions")]
    public async Task<IActionResult> ListStrategyMapVersions(Guid? cycleId)
    {
        var q = _db.StrategyMapVersions.AsNoTracking().AsQueryable();
        if (cycleId is Guid cid) q = q.Where(v => v.CycleId == cid);
        return Ok(await q.OrderByDescending(v => v.VersionNumber).ThenByDescending(v => v.CreatedAtUtc).ToListAsync());
    }

    public sealed class SaveStrategyMapLayoutRequest
    {
        public Guid? CycleId { get; set; }
        public string VersionName { get; set; } = string.Empty;
        public string? LayoutJson { get; set; }
        public List<LinkPositionDto> Positions { get; set; } = new();

        public sealed class LinkPositionDto
        {
            public Guid LinkId { get; set; }
            public decimal PosX { get; set; }
            public decimal PosY { get; set; }
        }
    }

    [HttpPost("strategy-map/layout")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SaveStrategyMapLayout(SaveStrategyMapLayoutRequest req)
    {
        int nextVer = (await _db.StrategyMapVersions.Where(v => v.CycleId == req.CycleId).MaxAsync(v => (int?)v.VersionNumber) ?? 0) + 1;
        foreach (var p in req.Positions)
        {
            var link = await _db.ObjectiveCascadingLinks.FirstOrDefaultAsync(l => l.LinkId == p.LinkId);
            if (link is null) continue;
            link.PosX = p.PosX;
            link.PosY = p.PosY;
            link.LayoutVersion = nextVer;
        }

        var version = new StrategyMapVersion
        {
            CycleId = req.CycleId,
            VersionName = string.IsNullOrWhiteSpace(req.VersionName) ? $"Layout v{nextVer}" : req.VersionName.Trim(),
            VersionNumber = nextVer,
            LayoutJson = req.LayoutJson ?? JsonSerializer.Serialize(req.Positions),
            EffectiveFrom = DateTime.UtcNow.Date,
            CreatedBy = ActorId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.StrategyMapVersions.Add(version);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("StrategyMapVersion", version.StrategyMapVersionId, "STRATEGY_MAP_LAYOUT_SAVED", ActorId, null, version.LayoutJson, null);
        return Created($"/api/v1/v4/strategy-map/versions/{version.StrategyMapVersionId}", version);
    }

    // -------------------- 8. InitiativeProgress, AlertRule, Translation, RLS UserOrgAccess --------------------

    [HttpGet("initiative-progress")]
    public async Task<IActionResult> ListInitiativeProgress(Guid? initiativeId)
    {
        var q = _db.InitiativeProgressRecords.AsNoTracking().AsQueryable();
        if (initiativeId is Guid iid) q = q.Where(p => p.InitiativeId == iid);
        return Ok(await q.OrderByDescending(p => p.ReportedAtUtc).Take(200).ToListAsync());
    }

    [HttpPost("initiative-progress")]
    public async Task<IActionResult> CreateInitiativeProgress(InitiativeProgress req)
    {
        if (req.InitiativeId == Guid.Empty || req.PeriodId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "InitiativeId and PeriodId are required." });

        req.InitiativeProgressId = Guid.NewGuid();
        req.ReportedBy = ActorId;
        req.ReportedAtUtc = DateTimeOffset.UtcNow;
        _db.InitiativeProgressRecords.Add(req);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/initiative-progress/{req.InitiativeProgressId}", req);
    }

    [HttpGet("alert-rules")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> ListAlertRules()
        => Ok(await _db.AlertRules.AsNoTracking().OrderBy(a => a.RuleName).ToListAsync());

    [HttpPost("alert-rules")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> CreateAlertRule(AlertRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.RuleName) || string.IsNullOrWhiteSpace(rule.ConditionExpression))
            return BadRequest(new { error = "ERR_VALIDATION", details = "RuleName and ConditionExpression are required." });

        rule.AlertRuleId = Guid.NewGuid();
        _db.AlertRules.Add(rule);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("AlertRule", rule.AlertRuleId, "ALERT_RULE_CREATED", ActorId, null, JsonSerializer.Serialize(rule), null);
        return Created($"/api/v1/v4/alert-rules/{rule.AlertRuleId}", rule);
    }

    [HttpPut("alert-rules/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdateAlertRule(Guid id, AlertRule req)
    {
        var rule = await _db.AlertRules.FirstOrDefaultAsync(a => a.AlertRuleId == id);
        if (rule is null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.RuleName) || string.IsNullOrWhiteSpace(req.ConditionExpression))
            return BadRequest(new { error = "ERR_VALIDATION", details = "RuleName and ConditionExpression are required." });
        rule.RuleName = req.RuleName.Trim();
        rule.EntityType = req.EntityType;
        rule.ConditionExpression = req.ConditionExpression.Trim();
        rule.Severity = req.Severity;
        rule.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("AlertRule", rule.AlertRuleId, "ALERT_RULE_UPDATED", ActorId, null, JsonSerializer.Serialize(rule), null);
        return Ok(rule);
    }

    [HttpDelete("alert-rules/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> DeleteAlertRule(Guid id)
    {
        var rule = await _db.AlertRules.FirstOrDefaultAsync(a => a.AlertRuleId == id);
        if (rule is null) return NotFound();
        _db.AlertRules.Remove(rule);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("AlertRule", id, "ALERT_RULE_DELETED", ActorId, null, rule.RuleName, null);
        return NoContent();
    }

    [HttpGet("translations")]
    public async Task<IActionResult> ListTranslations(string? entityType, string? languageCode)
    {
        var q = _db.Translations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(t => t.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(languageCode)) q = q.Where(t => t.LanguageCode == languageCode);
        return Ok(await q.OrderBy(t => t.EntityType).ThenBy(t => t.LanguageCode).Take(300).ToListAsync());
    }

    [HttpPost("translations")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> UpsertTranslation(Translation req)
    {
        if (string.IsNullOrWhiteSpace(req.EntityType) || string.IsNullOrWhiteSpace(req.FieldName) || string.IsNullOrWhiteSpace(req.TranslatedText))
            return BadRequest(new { error = "ERR_VALIDATION", details = "EntityType, FieldName, and TranslatedText are required." });

        var existing = await _db.Translations.FirstOrDefaultAsync(t =>
            t.EntityType == req.EntityType && t.EntityId == req.EntityId &&
            t.LanguageCode == req.LanguageCode && t.FieldName == req.FieldName);

        if (existing is not null)
        {
            existing.TranslatedText = req.TranslatedText.Trim();
            await _db.SaveChangesAsync();
            return Ok(existing);
        }

        req.TranslationId = Guid.NewGuid();
        _db.Translations.Add(req);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/v4/translations/{req.TranslationId}", req);
    }

    [HttpGet("user-org-access")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> ListUserOrgAccess(string? userId)
    {
        var q = _db.UserOrgAccesses.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(userId)) q = q.Where(a => a.UserId == userId);
        var items = await q.OrderByDescending(a => a.GrantedAtUtc).ToListAsync();
        var units = await _db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(u => u.UnitId, u => u.NameEn);
        return Ok(items.Select(a => new
        {
            a.UserOrgAccessId,
            a.UserId,
            a.OrgUnitId,
            orgUnitName = units.GetValueOrDefault(a.OrgUnitId, a.OrgUnitId.ToString()),
            a.AccessLevel,
            a.GrantedBy,
            a.GrantedAtUtc
        }));
    }

    [HttpPost("user-org-access")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> GrantUserOrgAccess(UserOrgAccess req)
    {
        if (string.IsNullOrWhiteSpace(req.UserId) || req.OrgUnitId == Guid.Empty)
            return BadRequest(new { error = "ERR_VALIDATION", details = "UserId and OrgUnitId are required." });

        var existing = await _db.UserOrgAccesses.FirstOrDefaultAsync(a => a.UserId == req.UserId && a.OrgUnitId == req.OrgUnitId);
        if (existing is not null)
        {
            existing.AccessLevel = req.AccessLevel;
            existing.GrantedBy = ActorId;
            existing.GrantedAtUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync();
            await _audit.AppendAsync("UserOrgAccess", existing.UserOrgAccessId, "RLS_ACCESS_UPDATED", ActorId, null, JsonSerializer.Serialize(existing), null);
            return Ok(existing);
        }

        req.UserOrgAccessId = Guid.NewGuid();
        req.GrantedBy = ActorId;
        req.GrantedAtUtc = DateTimeOffset.UtcNow;
        _db.UserOrgAccesses.Add(req);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("UserOrgAccess", req.UserOrgAccessId, "RLS_ACCESS_GRANTED", ActorId, null, JsonSerializer.Serialize(req), null);
        return Created($"/api/v1/v4/user-org-access/{req.UserOrgAccessId}", req);
    }

    [HttpPut("user-org-access/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> UpdateUserOrgAccess(Guid id, UserOrgAccess req)
    {
        var existing = await _db.UserOrgAccesses.FirstOrDefaultAsync(a => a.UserOrgAccessId == id);
        if (existing is null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.AccessLevel))
            return BadRequest(new { error = "ERR_VALIDATION", details = "AccessLevel is required." });
        existing.AccessLevel = req.AccessLevel;
        if (req.OrgUnitId != Guid.Empty) existing.OrgUnitId = req.OrgUnitId;
        existing.GrantedBy = ActorId;
        existing.GrantedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("UserOrgAccess", existing.UserOrgAccessId, "RLS_ACCESS_UPDATED", ActorId, null, JsonSerializer.Serialize(existing), null);
        return Ok(existing);
    }

    [HttpDelete("user-org-access/{id:guid}")]
    [Authorize(Policy = EpmsPolicies.AdminOnly)]
    public async Task<IActionResult> RevokeUserOrgAccess(Guid id)
    {
        var existing = await _db.UserOrgAccesses.FirstOrDefaultAsync(a => a.UserOrgAccessId == id);
        if (existing is null) return NotFound();
        _db.UserOrgAccesses.Remove(existing);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync("UserOrgAccess", id, "RLS_ACCESS_REVOKED", ActorId, null, $"{existing.UserId} -> {existing.OrgUnitId}", null);
        return NoContent();
    }
}
