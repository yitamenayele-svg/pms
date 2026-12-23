using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Authoritative Phase 2 Strategic Planning Governance API:
/// fiscal period generation, canonical 4 BSC perspective seeding, 3-level weight balance &amp; readiness report,
/// auto-rebalancing, approval status summary, and canonical KPI metadata catalog.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/planning-governance")]
public sealed class ApiPlanningGovernanceController : ControllerBase
{
    private readonly StrategicPlanningService _planning;
    private readonly ICurrentUser _user;

    public ApiPlanningGovernanceController(StrategicPlanningService planning, ICurrentUser user)
    {
        _planning = planning;
        _user = user;
    }

    private string Actor => _user.UserId ?? "system";

    private IActionResult MapError(Exception ex) => ex switch
    {
        KeyNotFoundException => NotFound(new { error = "ERR_NOT_FOUND", details = ex.Message }),
        InvalidOperationException when ex.Message.StartsWith("ERR_CYCLE_CLOSED", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_PERIOD_LOCKED", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_PERIODS_EXIST", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_SOD_VIOLATION", StringComparison.Ordinal)
            || ex.Message.StartsWith("ERR_INVALID_TRANSITION", StringComparison.Ordinal)
            => Conflict(new { error = "ERR_CONFLICT", details = ex.Message }),
        InvalidOperationException => BadRequest(new { error = "ERR_VALIDATION", details = ex.Message }),
        _ => StatusCode(500, new { error = "ERR_INTERNAL", details = "An unexpected error occurred." })
    };

    [HttpGet("kpis/types")]
    public IActionResult GetKpiTypes() => Ok(new
    {
        kpiTypes = new[]
        {
            new { id = ScoringCodes.HigherIsBetter, text = "Higher Is Better (HIGHER_IS_BETTER)" },
            new { id = ScoringCodes.LowerIsBetter, text = "Lower Is Better (LOWER_IS_BETTER)" },
            new { id = ScoringCodes.ExactTarget, text = "Exact Target / Tolerance Band (EXACT_TARGET)" },
            new { id = ScoringCodes.MilestoneBased, text = "Milestone Based (MILESTONE_BASED)" },
            new { id = ScoringCodes.BinaryCompletion, text = "Binary Completion (BINARY_COMPLETION)" },
            new { id = ScoringCodes.QualitativeRubric, text = "Qualitative Rubric 1–5 (QUALITATIVE_RUBRIC)" }
        },
        accumulationMethods = new[]
        {
            new { id = ScoringCodes.CumulativeSum, text = "Cumulative Sum (CUMULATIVE_SUM)" },
            new { id = ScoringCodes.PeriodRate, text = "Period Rate (PERIOD_RATE)" },
            new { id = ScoringCodes.PointInTime, text = "Point In Time (POINT_IN_TIME)" },
            new { id = ScoringCodes.WeightedAverage, text = "Weighted Average (WEIGHTED_AVERAGE)" }
        },
        frequencies = new[]
        {
            new { id = ScoringCodes.FreqMonthly, text = "Monthly (12 periods)" },
            new { id = ScoringCodes.FreqQuarterly, text = "Quarterly (4 periods)" },
            new { id = ScoringCodes.FreqSemiAnnual, text = "Semi-Annual (2 periods)" },
            new { id = ScoringCodes.FreqAnnual, text = "Annual (1 period)" }
        }
    });

    [HttpGet("cycles/{cycleId:guid}/balance-report")]
    public async Task<IActionResult> GetBalanceReport(Guid cycleId, CancellationToken ct)
    {
        try { return Ok(await _planning.EvaluatePlanReadinessAndBalanceAsync(cycleId, ct)); }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpGet("cycles/{cycleId:guid}/approval-summary")]
    public async Task<IActionResult> GetApprovalSummary(Guid cycleId, CancellationToken ct)
    {
        try
        {
            var r = await _planning.EvaluatePlanReadinessAndBalanceAsync(cycleId, ct);
            return Ok(new { r.CycleId, r.CycleLabel, r.Status, r.Objectives, r.Kpis, r.WeightBalance.IsBalanced });
        }
        catch (Exception ex) { return MapError(ex); }
    }

    public sealed class GeneratePeriodsRequest
    {
        public string Frequency { get; set; } = ScoringCodes.FreqQuarterly;
        public bool ReplaceUnlocked { get; set; }
    }

    [HttpPost("cycles/{cycleId:guid}/generate-periods")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> GeneratePeriods(Guid cycleId, [FromBody] GeneratePeriodsRequest req, CancellationToken ct)
    {
        try
        {
            var periods = await _planning.GenerateFiscalPeriodsAsync(cycleId, req.Frequency, req.ReplaceUnlocked, Actor, ct);
            return Ok(new { count = periods.Count, periods });
        }
        catch (Exception ex) { return MapError(ex); }
    }

    [HttpPost("cycles/{cycleId:guid}/seed-perspectives")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> SeedPerspectives(Guid cycleId, CancellationToken ct)
    {
        try
        {
            var perspectives = await _planning.SeedDefaultPerspectivesAsync(cycleId, Actor, ct);
            return Ok(new { count = perspectives.Count, perspectives });
        }
        catch (Exception ex) { return MapError(ex); }
    }

    public sealed class RebalanceAllRequest { public string Level { get; set; } = "ALL"; }

    [HttpPost("cycles/{cycleId:guid}/rebalance-all")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> RebalanceAll(Guid cycleId, [FromBody] RebalanceAllRequest? req, CancellationToken ct)
    {
        try
        {
            return Ok(await _planning.AutoRebalanceCycleWeightsAsync(cycleId, req?.Level ?? "ALL", Actor, ct));
        }
        catch (Exception ex) { return MapError(ex); }
    }
}
