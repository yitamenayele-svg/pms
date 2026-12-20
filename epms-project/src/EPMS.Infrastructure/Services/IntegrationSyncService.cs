using System.Net.Http.Json;
using System.Text.Json;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EPMS.Infrastructure.Services;

/// <summary>Outcome of one sync batch (also persisted as SyncBatchReport).</summary>
public sealed record SyncOutcome(Guid BatchId, int Accepted, int Rejected, int Skipped, IReadOnlyList<string> Errors);

/// <summary>
/// Canonical HR/ERP integration service (v2.0 Phase 0 #4): shared by the HTTP import endpoints and
/// JOB-06 registry pulls. HR records upsert employees by HrExternalId with full master-data mapping
/// (unit/supervisor/position/grade/FTE/effective-dated primary assignment); ERP actuals resolve their
/// subject deterministically (explicit subject → unit/employee codes → KPI objective owner unit),
/// carry source-record idempotency keys, and chain restatements via SupersedesActualId.
/// </summary>
public sealed class IntegrationSyncService(
    EpmsDbContext db, IHttpClientFactory httpFactory, ILogger<IntegrationSyncService> logger)
{
    private static string? Str(JsonElement r, params string[] names)
    {
        foreach (var n in names)
        {
            if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty(n, out var v))
            {
                if (v.ValueKind == JsonValueKind.String) return v.GetString();
                if (v.ValueKind == JsonValueKind.Number) return v.GetRawText();
            }
        }
        return null;
    }

    private static Guid? GuidOf(JsonElement r, params string[] names)
        => Guid.TryParse(Str(r, names), out var g) ? g : null;

    private static decimal? DecOf(JsonElement r, params string[] names)
        => decimal.TryParse(Str(r, names), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;

    private static DateTime? DateOf(JsonElement r, params string[] names)
    {
        var s = Str(r, names);
        return DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var dt) ? dt : null;
    }

    private async Task<SyncBatchReport> BeginBatchAsync(Guid? integrationId, int received, CancellationToken ct)
    {
        var batch = new SyncBatchReport
        {
            BatchId = Guid.NewGuid(), IntegrationId = integrationId, StartedAtUtc = DateTimeOffset.UtcNow,
            RecordsReceived = received, Status = "RUNNING"
        };
        db.SyncBatchReports.Add(batch);
        await db.SaveChangesAsync(ct);
        return batch;
    }

    private async Task<SyncOutcome> EndBatchAsync(SyncBatchReport batch, int accepted, int rejected, int skipped, List<string> errors, CancellationToken ct)
    {
        batch.RecordsAccepted = accepted; batch.RecordsRejected = rejected;
        batch.CompletedAtUtc = DateTimeOffset.UtcNow;
        batch.Status = rejected == 0 ? "COMPLETED" : accepted > 0 ? "COMPLETED_WITH_ERRORS" : "FAILED";
        batch.ErrorReportJson = errors.Count == 0 ? null : JsonSerializer.Serialize(errors.Take(200));
        await db.SaveChangesAsync(ct);
        return new SyncOutcome(batch.BatchId, accepted, rejected, skipped, errors);
    }

    // ---------- HR sync ----------

    public async Task<SyncOutcome> HrSyncAsync(IReadOnlyList<JsonElement> records, Guid? integrationId, CancellationToken ct = default)
    {
        var batch = await BeginBatchAsync(integrationId, records.Count, ct);
        var errors = new List<string>();
        int accepted = 0, rejected = 0;

        var employeesByExt = new Dictionary<string, Employee>(StringComparer.OrdinalIgnoreCase);
        foreach (var rec in records)
        {
            string? ext = Str(rec, "hrExternalId", "HrExternalId", "externalId", "id");
            string? name = Str(rec, "fullNameEn", "FullNameEn", "fullName", "name");
            if (string.IsNullOrWhiteSpace(ext) || string.IsNullOrWhiteSpace(name))
            {
                rejected++; errors.Add($"HR record rejected (missing hrExternalId/fullNameEn): {rec.GetRawText()[..Math.Min(160, rec.GetRawText().Length)]}");
                continue;
            }
            // Idempotency: replays update the same employee row.
            var emp = await db.Employees.FirstOrDefaultAsync(e => e.HrExternalId == ext, ct);
            if (emp is null)
            {
                emp = new Employee
                {
                    EmployeeId = Guid.NewGuid(), HrExternalId = ext, FullNameEn = name,
                    EmploymentStatus = "ACTIVE", PreferredCalendar = "GC", PreferredLanguage = "en",
                    CreatedAtUtc = DateTimeOffset.UtcNow
                };
                db.Employees.Add(emp);
            }
            else
            {
                employeesByExt.TryAdd(ext, emp);
            }
            employeesByExt[ext] = emp;

            emp.FullNameEn = name;
            var nameAm = Str(rec, "fullNameAm", "FullNameAm"); if (nameAm is not null) emp.FullNameAm = nameAm;
            var email = Str(rec, "email", "Email"); if (!string.IsNullOrWhiteSpace(email)) emp.Email = email;
            var status = Str(rec, "employmentStatus", "EmploymentStatus"); if (!string.IsNullOrWhiteSpace(status)) emp.EmploymentStatus = status.ToUpperInvariant();
            var hire = DateOf(rec, "hireDate", "HireDate"); if (hire.HasValue) emp.HireDate = hire;
            var lang = Str(rec, "preferredLanguage", "PreferredLanguage"); if (!string.IsNullOrEmpty(lang)) emp.PreferredLanguage = lang;
            var cal = Str(rec, "preferredCalendar", "PreferredCalendar"); if (!string.IsNullOrEmpty(cal)) emp.PreferredCalendar = cal;
            var grade = Str(rec, "gradeCode", "GradeCode"); if (grade is not null) emp.GradeCode = grade;
            var etype = Str(rec, "employmentType", "EmploymentType"); if (etype is not null) emp.EmploymentType = etype.ToUpperInvariant();
            var loc = Str(rec, "workLocation", "WorkLocation"); if (loc is not null) emp.WorkLocation = loc;
            var cc = Str(rec, "costCenterCode", "CostCenterCode"); if (cc is not null) emp.CostCenterCode = cc;
            var fte = DecOf(rec, "ftePct", "FtePct"); if (fte.HasValue) emp.FtePct = Math.Clamp(fte.Value, 0m, 200m);
            var term = DateOf(rec, "terminationDate", "TerminationDate"); if (term.HasValue) emp.TerminationDate = term;
            emp.LastHrSyncAtUtc = DateTimeOffset.UtcNow;
            accepted++;
        }
        await db.SaveChangesAsync(ct);

        // Second pass: relationships that may reference employees/units appearing later in the file.
        foreach (var rec in records)
        {
            string? ext = Str(rec, "hrExternalId", "HrExternalId", "externalId", "id");
            if (ext is null || !employeesByExt.TryGetValue(ext, out var emp)) continue;

            // Position by explicit id, code (create-if-missing), or title.
            var posId = GuidOf(rec, "jobPositionId", "JobPositionId", "positionId");
            var posCode = Str(rec, "positionCode", "PositionCode");
            if (posId is Guid pid && pid != Guid.Empty) emp.JobPositionId = pid;
            else if (!string.IsNullOrWhiteSpace(posCode))
            {
                var pos = await db.JobPositions.FirstOrDefaultAsync(p => p.PositionCode == posCode, ct);
                if (pos is null)
                {
                    pos = new JobPosition { JobPositionId = Guid.NewGuid(), PositionCode = posCode, TitleEn = Str(rec, "positionTitle", "PositionTitle") ?? posCode, IsActive = true };
                    db.JobPositions.Add(pos);
                    await db.SaveChangesAsync(ct);
                }
                emp.JobPositionId = pos.JobPositionId;
            }

            // Supervisor by internal id or HR external id.
            var supId = GuidOf(rec, "supervisorEmployeeId", "SupervisorEmployeeId", "supervisorId");
            var supExt = Str(rec, "supervisorHrExternalId", "SupervisorHrExternalId");
            if (supId is Guid sid && sid != Guid.Empty) emp.SupervisorEmployeeId = sid;
            else if (!string.IsNullOrEmpty(supExt) && employeesByExt.TryGetValue(supExt, out var sup)) emp.SupervisorEmployeeId = sup.EmployeeId;

            // Primary unit assignment (effective-dated; prior primary closed).
            var unitId = GuidOf(rec, "primaryUnitId", "PrimaryUnitId", "unitId");
            var unitCode = Str(rec, "unitCode", "UnitCode");
            Guid? resolvedUnitId = unitId is Guid uid && uid != Guid.Empty ? uid : null;
            if (resolvedUnitId is null && !string.IsNullOrWhiteSpace(unitCode))
            {
                var unit = await db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitCode == unitCode, ct);
                resolvedUnitId = unit?.UnitId;
            }
            if (resolvedUnitId is Guid ruid)
            {
                emp.PrimaryUnitId = ruid;
                var today = DateTime.UtcNow.Date;
                var priors = await db.EmployeeAssignments.Where(a => a.EmployeeId == emp.EmployeeId && a.IsPrimaryScorecard && a.EffectiveTo == null && a.UnitId != ruid).ToListAsync(ct);
                foreach (var prior in priors) prior.EffectiveTo = today;
                bool hasCurrent = await db.EmployeeAssignments.AnyAsync(a => a.EmployeeId == emp.EmployeeId && a.IsPrimaryScorecard && a.UnitId == ruid && a.EffectiveTo == null, ct);
                if (!hasCurrent)
                {
                    db.EmployeeAssignments.Add(new EmployeeAssignment
                    {
                        AssignmentId = Guid.NewGuid(), EmployeeId = emp.EmployeeId, UnitId = ruid,
                        SupervisorId = emp.SupervisorEmployeeId, AssignmentType = "PRIMARY", AllocationPct = 100m,
                        IsPrimaryScorecard = true, EffectiveFrom = today, AssignmentReason = "HR sync"
                    });
                }
            }
        }
        await db.SaveChangesAsync(ct);
        return await EndBatchAsync(batch, accepted, rejected, 0, errors, ct);
    }

    // ---------- ERP actuals ----------

    public async Task<SyncOutcome> ErpActualsAsync(IReadOnlyList<JsonElement> records, Guid? integrationId, CancellationToken ct = default)
    {
        var batch = await BeginBatchAsync(integrationId, records.Count, ct);
        var errors = new List<string>();
        int accepted = 0, rejected = 0, skipped = 0;

        string? sourceSystem = integrationId is Guid iid
            ? await db.IntegrationRegistries.AsNoTracking().Where(i => i.IntegrationId == iid).Select(i => i.SystemCode).FirstOrDefaultAsync(ct)
            : null;
        sourceSystem ??= "ERP";

        foreach (var rec in records)
        {
            // KPI resolution: id or code.
            Guid? kpiId = GuidOf(rec, "kpiId", "KpiId");
            KPI? kpi = null;
            if (kpiId is Guid kid) kpi = await db.KPIs.FirstOrDefaultAsync(k => k.KpiId == kid, ct);
            if (kpi is null)
            {
                var code = Str(rec, "kpiCode", "KpiCode");
                if (!string.IsNullOrEmpty(code)) kpi = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == code, ct);
            }
            if (kpi is null) { rejected++; errors.Add($"Actual rejected (unknown KPI): {rec.GetRawText()[..Math.Min(120, rec.GetRawText().Length)]}"); continue; }

            // Period resolution: id or code.
            Guid? periodId = GuidOf(rec, "periodId", "PeriodId");
            FiscalPeriod? period = null;
            if (periodId is Guid pid) period = await db.FiscalPeriods.FirstOrDefaultAsync(p => p.PeriodId == pid, ct);
            if (period is null)
            {
                var pcode = Str(rec, "periodCode", "PeriodCode");
                if (!string.IsNullOrEmpty(pcode)) period = await db.FiscalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == pcode, ct);
            }
            if (period is null) { rejected++; errors.Add($"Actual rejected (unknown period) for KPI {kpi.KpiCode}."); continue; }

            // Subject resolution (Phase 0 fix): explicit -> unit/employee codes -> KPI objective owner unit.
            string subjectType = (Str(rec, "subjectType", "SubjectType") ?? "").ToUpperInvariant();
            Guid? subjectId = GuidOf(rec, "subjectId", "SubjectId");
            if (subjectId is null || subjectId == Guid.Empty)
            {
                var unitId = GuidOf(rec, "unitId", "UnitId");
                var unitCode = Str(rec, "unitCode", "UnitCode");
                var empId = GuidOf(rec, "employeeId", "EmployeeId");
                var empExt = Str(rec, "hrExternalId", "HrExternalId");
                if (unitId is Guid u && u != Guid.Empty) { subjectType = ScoringCodes.SubjectUnit; subjectId = u; }
                else if (!string.IsNullOrWhiteSpace(unitCode))
                {
                    var unit = await db.OrganizationalUnits.FirstOrDefaultAsync(x => x.UnitCode == unitCode, ct);
                    if (unit is not null) { subjectType = ScoringCodes.SubjectUnit; subjectId = unit.UnitId; }
                }
                else if (empId is Guid e && e != Guid.Empty) { subjectType = ScoringCodes.SubjectEmployee; subjectId = e; }
                else if (!string.IsNullOrEmpty(empExt))
                {
                    var emp = await db.Employees.FirstOrDefaultAsync(x => x.HrExternalId == empExt, ct);
                    if (emp is not null) { subjectType = ScoringCodes.SubjectEmployee; subjectId = emp.EmployeeId; }
                }
            }
            if (subjectId is null || subjectId == Guid.Empty)
            {
                var obj = await db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId, ct);
                if (obj is not null) { subjectType = ScoringCodes.SubjectUnit; subjectId = obj.OwnerUnitId; }
            }
            if (subjectId is null || subjectId == Guid.Empty || string.IsNullOrEmpty(subjectType))
            {
                rejected++; errors.Add($"Actual rejected (cannot resolve subject) for KPI {kpi.KpiCode}.");
                continue;
            }

            string? sourceRecordId = Str(rec, "sourceRecordId", "SourceRecordId", "externalId", "id");
            if (!string.IsNullOrEmpty(sourceRecordId))
            {
                bool dup = await db.PerformanceActuals.AnyAsync(a => a.KpiId == kpi.KpiId && a.PeriodId == period.PeriodId
                    && a.SubjectId == subjectId.Value && a.SourceRecordId == sourceRecordId, ct);
                if (dup) { skipped++; continue; } // idempotent replay
            }

            decimal? val = DecOf(rec, "actualValue", "ActualValue", "rawActualValue", "value");
            var existing = await db.PerformanceActuals
                .Where(a => a.KpiId == kpi.KpiId && a.PeriodId == period.PeriodId && a.SubjectId == subjectId.Value)
                .OrderByDescending(a => a.ServerReceivedAtUtc).FirstOrDefaultAsync(ct);

            db.PerformanceActuals.Add(new PerformanceActual
            {
                ActualId = Guid.NewGuid(), KpiId = kpi.KpiId, PeriodId = period.PeriodId,
                SubjectType = subjectType, SubjectId = subjectId.Value,
                TargetValue = DecOf(rec, "targetValue", "TargetValue"),
                RawActualValue = val, VolumeWeight = DecOf(rec, "volumeWeight", "VolumeWeight"),
                QualifierValue = Str(rec, "qualifierValue", "QualifierValue"),
                Status = val.HasValue ? ScoringCodes.Reported : ScoringCodes.NotReported,
                FormulaVersionId = kpi.CurrentFormulaVersionId,
                SourceSystem = Str(rec, "sourceSystem", "SourceSystem") ?? sourceSystem,
                SourceRecordId = sourceRecordId,
                SupersedesActualId = existing?.ActualId,
                SubmittedBy = "integration:" + sourceSystem,
                ServerReceivedAtUtc = DateTimeOffset.UtcNow
            });
            accepted++;
        }
        await db.SaveChangesAsync(ct);
        return await EndBatchAsync(batch, accepted, rejected, skipped, errors, ct);
    }

    // ---------- Registry pull (JOB-06) ----------

    /// <summary>Pull employees + actuals JSON arrays from a registry BaseUrl; honest SKIPPED when unconfigured.</summary>
    public async Task<SyncOutcome?> PullRegistryAsync(IntegrationRegistry reg, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reg.BaseUrl))
        {
            logger.LogInformation("Integration {Code} has no BaseUrl configured; pull skipped (manual import endpoints remain available).", reg.SystemCode);
            reg.LastSyncAtUtc = DateTimeOffset.UtcNow;
            reg.LastSyncStatus = "SKIPPED_NOT_CONFIGURED";
            await db.SaveChangesAsync(ct);
            return null;
        }
        try
        {
            var client = httpFactory.CreateClient("EpmsIntegrations");
            var token = await new SettingsResolver(db).GetPolicyRawAsync($"Integrations.{reg.SystemCode}.BearerToken", ct);
            if (!string.IsNullOrEmpty(token)) client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            string baseUrl = reg.BaseUrl.TrimEnd('/');

            var employees = await client.GetFromJsonAsync<List<JsonElement>>($"{baseUrl}/employees", ct) ?? new List<JsonElement>();
            var hrOutcome = await HrSyncAsync(employees, reg.IntegrationId, ct);

            List<JsonElement> actuals = new();
            try { actuals = await client.GetFromJsonAsync<List<JsonElement>>($"{baseUrl}/actuals", ct) ?? new List<JsonElement>(); }
            catch (Exception ex) { logger.LogWarning(ex, "No reachable /actuals feed at {BaseUrl}", baseUrl); }

            SyncOutcome? erpOutcome = actuals.Count > 0 ? await ErpActualsAsync(actuals, reg.IntegrationId, ct) : null;
            reg.LastSyncAtUtc = DateTimeOffset.UtcNow;
            reg.LastSyncStatus = "COMPLETED";
            await db.SaveChangesAsync(ct);
            var mergedErrors = hrOutcome.Errors.Concat(erpOutcome?.Errors ?? Array.Empty<string>()).ToList();
            return new SyncOutcome(hrOutcome.BatchId, hrOutcome.Accepted + (erpOutcome?.Accepted ?? 0),
                hrOutcome.Rejected + (erpOutcome?.Rejected ?? 0), hrOutcome.Skipped + (erpOutcome?.Skipped ?? 0), mergedErrors);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Integration pull failed for {Code}", reg.SystemCode);
            reg.LastSyncAtUtc = DateTimeOffset.UtcNow;
            reg.LastSyncStatus = "FAILED: " + ex.Message;
            await db.SaveChangesAsync(ct);
            return null;
        }
    }
}
