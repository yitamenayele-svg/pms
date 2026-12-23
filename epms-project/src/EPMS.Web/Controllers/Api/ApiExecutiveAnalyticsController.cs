using EPMS.Application.Analytics;
using EPMS.Application.Security;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Phase 5 Executive Dashboards, Analytics & Live Report Preview API.
/// Serves real, database-backed scorecard metrics with zero fabricated fallback data.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/executive-analytics")]
public sealed class ApiExecutiveAnalyticsController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly ExecutiveAnalyticsService _analytics;
    private readonly ReportDataService _reports;

    public ApiExecutiveAnalyticsController(
        EpmsDbContext db,
        ExecutiveAnalyticsService analytics,
        ReportDataService reports)
    {
        _db = db;
        _analytics = analytics;
        _reports = reports;
    }

    [HttpGet("scorecard-overview")]
    public async Task<IActionResult> ScorecardOverview(
        [FromQuery] Guid? cycleId,
        [FromQuery] Guid? periodId,
        CancellationToken ct)
    {
        var overview = await _analytics.GetScorecardOverviewAsync(cycleId, periodId, ct);
        return Ok(overview);
    }

    [HttpGet("branch-ranking")]
    public async Task<IActionResult> BranchRanking(
        [FromQuery] Guid? cycleId,
        [FromQuery] Guid? periodId,
        CancellationToken ct)
    {
        var ranking = await _analytics.GetBranchRankingAsync(cycleId, periodId, ct);
        return Ok(ranking);
    }

    [HttpGet("trend-series")]
    public async Task<IActionResult> TrendSeries(
        [FromQuery] Guid? cycleId,
        [FromQuery] string? periodType,
        CancellationToken ct)
    {
        var series = await _analytics.GetTrendSeriesAsync(cycleId, periodType, ct);
        return Ok(series);
    }

    [HttpGet("governance-health")]
    public async Task<IActionResult> GovernanceHealth(
        [FromQuery] Guid? cycleId,
        [FromQuery] Guid? periodId,
        CancellationToken ct)
    {
        var health = await _analytics.GetGovernanceHealthAsync(cycleId, periodId, ct);
        return Ok(health);
    }

    [HttpGet("reports/catalogue")]
    public IActionResult ReportsCatalogue()
        => Ok(ReportDataService.Catalogue.Select(c => new { code = c.Code, name = c.Name, kind = c.Kind }));

    [HttpGet("reports/preview")]
    public async Task<IActionResult> PreviewReport(
        [FromQuery] string code,
        [FromQuery] Guid? cycleId,
        [FromQuery] Guid? periodId,
        [FromQuery] Guid? unitId,
        [FromQuery] Guid? employeeId,
        [FromQuery] int take = 200,
        CancellationToken ct = default)
    {
        var check = ExecutiveAnalyticsCalculator.ValidateReportRequest(code, null, take);
        if (!check.IsValid)
            return BadRequest(new { error = check.ErrorCode, details = check.ErrorMessage });

        var parameters = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (cycleId.HasValue) parameters["cycleId"] = cycleId.Value.ToString();
        if (periodId.HasValue) parameters["periodId"] = periodId.Value.ToString();
        if (unitId.HasValue) parameters["unitId"] = unitId.Value.ToString();
        if (employeeId.HasValue) parameters["employeeId"] = employeeId.Value.ToString();
        parameters["take"] = take.ToString();

        try
        {
            var table = await _reports.BuildAsync(code.Trim().ToUpperInvariant(), parameters, ct);
            return Ok(new
            {
                code = table.Code,
                title = table.Title,
                columns = table.Columns,
                rowCount = table.Rows.Count,
                rows = table.Rows
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = "ERR_INVALID_REPORT_CODE", details = ex.Message });
        }
    }

    [HttpGet("reports/download")]
    public async Task<IActionResult> DownloadReport(
        [FromQuery] string code,
        [FromQuery] string format = "CSV",
        [FromQuery] Guid? cycleId = null,
        [FromQuery] Guid? periodId = null,
        [FromQuery] Guid? unitId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] int take = 1000,
        CancellationToken ct = default)
    {
        var normalizedFormat = (format ?? "CSV").Trim().ToUpperInvariant();
        if (normalizedFormat == "PDF") normalizedFormat = "HTML";
        var check = ExecutiveAnalyticsCalculator.ValidateReportRequest(code, normalizedFormat, take);
        if (!check.IsValid)
            return BadRequest(new { error = check.ErrorCode, details = check.ErrorMessage });

        var parameters = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (cycleId.HasValue) parameters["cycleId"] = cycleId.Value.ToString();
        if (periodId.HasValue) parameters["periodId"] = periodId.Value.ToString();
        if (unitId.HasValue) parameters["unitId"] = unitId.Value.ToString();
        if (employeeId.HasValue) parameters["employeeId"] = employeeId.Value.ToString();
        parameters["take"] = take.ToString();

        var table = await _reports.BuildAsync(code.Trim().ToUpperInvariant(), parameters, ct);
        string safeName = $"{table.Code}_{DateTime.UtcNow:yyyyMMdd_HHmm}";

        return normalizedFormat switch
        {
            "XLSX" => File(ReportArtifactWriter.ToXlsx(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", safeName + ".xlsx"),
            "HTML" => File(ReportArtifactWriter.ToHtml(table), "text/html; charset=utf-8", safeName + ".html"),
            _ => File(ReportArtifactWriter.ToCsv(table), "text/csv; charset=utf-8", safeName + ".csv")
        };
    }

    [HttpGet("periods-by-cycle")]
    public async Task<IActionResult> PeriodsByCycle([FromQuery] Guid? cycleId, CancellationToken ct)
    {
        var q = _db.FiscalPeriods.AsNoTracking().AsQueryable();
        if (cycleId.HasValue) q = q.Where(p => p.CycleId == cycleId.Value);
        var items = await q.OrderBy(p => p.SequenceNo)
            .Select(p => new
            {
                id = p.PeriodId,
                cycleId = p.CycleId,
                code = p.PeriodCode,
                label = p.LabelEn,
                periodType = p.PeriodType,
                isLocked = p.IsLocked
            })
            .ToListAsync(ct);
        return Ok(items);
    }
}
