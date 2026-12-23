using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Enterprise server synchronization API: connector registry health, sync batch history,
/// transactional outbox queue telemetry, connector toggling, and manual HR/ERP sync triggers.
/// </summary>
[ApiController]
[Authorize(Policy = EpmsPolicies.IntegrationsManage)]
[Route("api/v1/enterprise-sync")]
public sealed class ApiEnterpriseSyncController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IntegrationSyncService _sync;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;

    public ApiEnterpriseSyncController(
        EpmsDbContext db,
        IntegrationSyncService sync,
        IAuditService audit,
        ICurrentUser user)
    {
        _db = db;
        _sync = sync;
        _audit = audit;
        _user = user;
    }

    public sealed class TriggerSyncRequest
    {
        public Guid? IntegrationId { get; set; }
        public string Channel { get; set; } = "HR";
        public List<JsonElement>? Records { get; set; }
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var connectors = await _db.IntegrationRegistries.AsNoTracking()
            .OrderBy(i => i.SystemCode)
            .Select(i => new
            {
                i.IntegrationId,
                i.SystemCode,
                i.DisplayName,
                i.BaseUrl,
                i.ClientId,
                i.IsEnabled,
                i.LastSyncAtUtc,
                i.LastSyncStatus
            })
            .ToListAsync(ct);

        var recentBatches = await _db.SyncBatchReports.AsNoTracking()
            .OrderByDescending(b => b.StartedAtUtc)
            .Take(10)
            .Select(b => new
            {
                b.BatchId,
                b.IntegrationId,
                b.StartedAtUtc,
                b.CompletedAtUtc,
                b.RecordsReceived,
                b.RecordsAccepted,
                b.RecordsRejected,
                b.Status,
                b.ErrorReportJson
            })
            .ToListAsync(ct);

        var pendingOutbox = await _db.TransactionalOutboxes.AsNoTracking()
            .CountAsync(o => o.DispatchStatus == "PENDING" || o.DispatchStatus == "Pending", ct);
        var failedOutbox = await _db.TransactionalOutboxes.AsNoTracking()
            .CountAsync(o => o.DispatchStatus == "FAILED" || o.DispatchStatus == "Failed", ct);
        var totalOutbox = await _db.TransactionalOutboxes.AsNoTracking().CountAsync(ct);

        return Ok(new
        {
            checkedAtUtc = DateTimeOffset.UtcNow,
            enabledConnectors = connectors.Count(c => c.IsEnabled),
            totalConnectors = connectors.Count,
            outbox = new
            {
                total = totalOutbox,
                pending = pendingOutbox,
                failed = failedOutbox,
                health = failedOutbox > 0 ? "DEGRADED" : (pendingOutbox > 25 ? "BUSY" : "HEALTHY")
            },
            connectors,
            recentBatches
        });
    }

    [HttpGet("batches")]
    public async Task<IActionResult> Batches([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 200);
        var rows = await _db.SyncBatchReports.AsNoTracking()
            .OrderByDescending(b => b.StartedAtUtc)
            .Take(limit)
            .Select(b => new
            {
                b.BatchId,
                b.IntegrationId,
                b.StartedAtUtc,
                b.CompletedAtUtc,
                b.RecordsReceived,
                b.RecordsAccepted,
                b.RecordsRejected,
                b.Status,
                b.ErrorReportJson
            })
            .ToListAsync(ct);

        return Ok(rows);
    }

    [HttpPost("connectors/{integrationId:guid}/toggle")]
    public async Task<IActionResult> ToggleConnector(Guid integrationId, CancellationToken ct)
    {
        var connector = await _db.IntegrationRegistries.FirstOrDefaultAsync(i => i.IntegrationId == integrationId, ct);
        if (connector is null) return NotFound(new { error = "Integration connector not found." });

        bool previous = connector.IsEnabled;
        connector.IsEnabled = !connector.IsEnabled;
        await _db.SaveChangesAsync(ct);

        await _audit.AppendAsync(
            "IntegrationRegistry",
            connector.IntegrationId,
            "INTEGRATION_TOGGLED",
            _user.UserId,
            JsonSerializer.Serialize(new { connector.SystemCode, isEnabled = previous }),
            JsonSerializer.Serialize(new { connector.SystemCode, isEnabled = connector.IsEnabled }),
            null,
            null,
            ct);

        return Ok(new
        {
            connector.IntegrationId,
            connector.SystemCode,
            connector.IsEnabled
        });
    }

    [HttpPost("trigger")]
    public async Task<IActionResult> TriggerSync([FromBody] TriggerSyncRequest req, CancellationToken ct)
    {
        string channel = (req.Channel ?? "HR").Trim().ToUpperInvariant();
        if (channel != "HR" && channel != "ERP")
            return BadRequest(new { error = "Channel must be 'HR' or 'ERP'." });

        IntegrationRegistry? connector = null;
        if (req.IntegrationId is Guid id)
        {
            connector = await _db.IntegrationRegistries.FirstOrDefaultAsync(i => i.IntegrationId == id, ct);
            if (connector is null) return NotFound(new { error = "Selected integration connector was not found." });
            if (!connector.IsEnabled) return Conflict(new { error = $"Connector '{connector.SystemCode}' is currently disabled." });
        }

        var records = req.Records ?? new List<JsonElement>();
        SyncOutcome outcome = channel == "ERP"
            ? await _sync.ErpActualsAsync(records, req.IntegrationId, ct)
            : await _sync.HrSyncAsync(records, req.IntegrationId, ct);

        if (connector is not null)
        {
            connector.LastSyncAtUtc = DateTimeOffset.UtcNow;
            connector.LastSyncStatus = outcome.Rejected > 0 ? "COMPLETED_WITH_ERRORS" : "SUCCEEDED";
            await _db.SaveChangesAsync(ct);
        }

        await _audit.AppendAsync(
            "IntegrationRegistry",
            req.IntegrationId,
            $"ENTERPRISE_SYNC_{channel}_TRIGGERED",
            _user.UserId,
            null,
            JsonSerializer.Serialize(new
            {
                channel,
                outcome.BatchId,
                outcome.Accepted,
                outcome.Rejected,
                outcome.Skipped,
                errorCount = outcome.Errors.Count
            }),
            null,
            null,
            ct);

        return Ok(new
        {
            channel,
            outcome.BatchId,
            outcome.Accepted,
            outcome.Rejected,
            outcome.Skipped,
            outcome.Errors
        });
    }
}
