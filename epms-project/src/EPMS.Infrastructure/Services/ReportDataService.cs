using System.Globalization;
using System.IO.Compression;
using System.Text;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>Governed tabular report result (v2.0 Phase 1): code, title, columns, rows.</summary>
public sealed record ReportTable(string Code, string Title, IReadOnlyList<string> Columns, List<Dictionary<string, object?>> Rows);

/// <summary>
/// Real RPT-01…12 data builder (Phase 1 #12): every catalogue report now executes against current
/// snapshots with latest-version selection, cycle/period filtering honoured, and perspective
/// aggregation through KPI→Objective→Perspective. Consumed by the async export service (CSV/XLSX/PDF)
/// and by JOB-09 subscriptions. Parameters: cycleId, periodId, unitId, employeeId, take.
/// </summary>
public sealed class ReportDataService(EpmsDbContext db)
{
    public static readonly IReadOnlyList<(string Code, string Name, string Kind)> Catalogue = new[]
    {
        ("RPT-01", "Unit Scorecard (finalized)", "XtraReport"),
        ("RPT-02", "Employee Performance Contract", "XtraReport"),
        ("RPT-03", "Perspective Achievement Summary", "REPORT"),
        ("RPT-04", "Completeness & Missing-Data Report", "REPORT"),
        ("RPT-05", "Calibration Adjustments Log", "REPORT"),
        ("RPT-06", "PIP Register", "REPORT"),
        ("RPT-07", "Evidence Custody & Tamper Report", "REPORT"),
        ("RPT-08", "Audit Trail Extract", "REPORT"),
        ("RPT-09", "Branch Ranking", "REPORT"),
        ("RPT-10", "Task SLA Breaches", "REPORT"),
        ("RPT-11", "HR/ERP Sync Reconciliation", "REPORT"),
        ("RPT-12", "Period Close Certificate", "XtraReport")
    };

    private static Guid? Param(IReadOnlyDictionary<string, string?> p, string key)
        => p.TryGetValue(key, out var v) && Guid.TryParse(v, out var g) ? g : null;

    private static Dictionary<string, object?> Row(params (string Col, object? Val)[] cells)
    {
        var d = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (c, v) in cells) d[c] = v;
        return d;
    }

    /// <summary>Snapshot IDs of the latest version per (SubjectType, SubjectId, PeriodId).</summary>
    private async Task<HashSet<Guid>> LatestSnapshotIdsAsync(string? subjectType, Guid? cycleId, Guid? periodId, CancellationToken ct)
    {
        var q = db.ScorecardSnapshots.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(subjectType)) q = q.Where(s => s.SubjectType == subjectType);
        if (cycleId is Guid c) q = q.Where(s => s.CycleId == c);
        if (periodId is Guid p) q = q.Where(s => s.PeriodId == p);
        var rows = await q.Select(s => new { s.SnapshotId, s.SubjectType, s.SubjectId, s.PeriodId, s.SnapshotVersion }).ToListAsync(ct);
        return rows.GroupBy(r => new { r.SubjectType, r.SubjectId, r.PeriodId })
            .Select(g => g.OrderByDescending(r => r.SnapshotVersion).First().SnapshotId).ToHashSet();
    }

    public async Task<ReportTable> BuildAsync(string code, IReadOnlyDictionary<string, string?> parameters, CancellationToken ct = default)
    {
        var cycleId = Param(parameters, "cycleId");
        var periodId = Param(parameters, "periodId");
        var unitId = Param(parameters, "unitId");
        var employeeId = Param(parameters, "employeeId");
        int take = int.TryParse(parameters.TryGetValue("take", out var t) ? t : null, out var tv) ? Math.Clamp(tv, 1, 5000) : 500;

        switch (code.ToUpperInvariant())
        {
            case "RPT-01":
            {
                var latest = await LatestSnapshotIdsAsync(ScoringCodes.SubjectUnit, cycleId, periodId, ct);
                var q = db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectType == ScoringCodes.SubjectUnit && latest.Contains(s.SnapshotId));
                if (unitId is Guid u) q = q.Where(s => s.SubjectId == u);
                var units = await db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(x => x.UnitId, ct);
                var rows = (await q.OrderByDescending(s => s.FinalScore).Take(take).ToListAsync(ct)).Select(s => Row(
                    ("UnitId", s.SubjectId), ("UnitCode", units.TryGetValue(s.SubjectId, out var uu) ? uu.UnitCode : ""),
                    ("UnitName", units.TryGetValue(s.SubjectId, out var uu2) ? uu2.NameEn : ""),
                    ("FinalScore", s.FinalScore), ("Rating", (int)s.FinalRating), ("CompletenessPct", s.CompletenessPct),
                    ("PeriodId", s.PeriodId), ("SnapshotVersion", s.SnapshotVersion), ("FinalizedAtUtc", s.FinalizedAtUtc.ToString("o")))).ToList();
                return new ReportTable(code, "Unit Scorecard (finalized)", new[] { "UnitId", "UnitCode", "UnitName", "FinalScore", "Rating", "CompletenessPct", "PeriodId", "SnapshotVersion", "FinalizedAtUtc" }, rows);
            }
            case "RPT-02":
            {
                var latest = await LatestSnapshotIdsAsync(ScoringCodes.SubjectEmployee, cycleId, periodId, ct);
                var q = db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectType == ScoringCodes.SubjectEmployee && latest.Contains(s.SnapshotId));
                if (employeeId is Guid e) q = q.Where(s => s.SubjectId == e);
                var emps = await db.Employees.AsNoTracking().ToDictionaryAsync(x => x.EmployeeId, ct);
                var units = await db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(x => x.UnitId, ct);
                var rows = (await q.OrderByDescending(s => s.FinalScore).Take(take).ToListAsync(ct)).Select(s =>
                {
                    emps.TryGetValue(s.SubjectId, out var emp);
                    string unitName = emp?.PrimaryUnitId is Guid pu && units.TryGetValue(pu, out var uu) ? uu.NameEn : "";
                    return Row(("EmployeeId", s.SubjectId), ("EmployeeName", emp?.FullNameEn ?? ""), ("Email", emp?.Email ?? ""),
                        ("Unit", unitName), ("FinalScore", s.FinalScore), ("Rating", (int)s.FinalRating),
                        ("CompletenessPct", s.CompletenessPct), ("PeriodId", s.PeriodId), ("FinalizedAtUtc", s.FinalizedAtUtc.ToString("o")));
                }).ToList();
                return new ReportTable(code, "Employee Performance Contract", new[] { "EmployeeId", "EmployeeName", "Email", "Unit", "FinalScore", "Rating", "CompletenessPct", "PeriodId", "FinalizedAtUtc" }, rows);
            }
            case "RPT-03":
            {
                var latest = await LatestSnapshotIdsAsync(null, cycleId, periodId, ct);
                var lines = await db.SnapshotKpiLines.AsNoTracking()
                    .Where(l => l.LineType == "KPI" && latest.Contains(l.SnapshotId))
                    .Select(l => new { l.KpiId, l.ObjectiveId, l.AchievementPct, l.WeightPct })
                    .ToListAsync(ct);
                var kpiToObj = await db.KPIs.AsNoTracking()
                    .Select(k => new { k.KpiId, k.ObjectiveId })
                    .ToDictionaryAsync(k => k.KpiId, k => k.ObjectiveId, ct);
                var objToPersp = await db.StrategicObjectives.AsNoTracking()
                    .Select(o => new { o.ObjectiveId, o.PerspectiveId })
                    .ToDictionaryAsync(o => o.ObjectiveId, o => o.PerspectiveId, ct);
                var persps = await db.Perspectives.AsNoTracking()
                    .ToDictionaryAsync(p => p.PerspectiveId, ct);

                var mapped = lines.Select(l =>
                {
                    Guid? oid = l.ObjectiveId;
                    if (oid is null && l.KpiId is Guid kid && kpiToObj.TryGetValue(kid, out var ko)) oid = ko;
                    if (oid is not Guid foundObj || !objToPersp.TryGetValue(foundObj, out var pid) || !persps.TryGetValue(pid, out var p))
                        return null;
                    return new { p.PerspectiveCode, p.NameEn, l.AchievementPct, l.WeightPct };
                }).Where(x => x is not null).ToList();

                var rows = mapped.GroupBy(l => new { l!.PerspectiveCode, l.NameEn })
                    .Select(g => Row(("PerspectiveCode", g.Key.PerspectiveCode), ("Perspective", g.Key.NameEn),
                        ("KpiLines", g.Count()),
                        ("AvgAchievementPct", g.Where(x => x!.AchievementPct.HasValue).Select(x => x!.AchievementPct!.Value).DefaultIfEmpty(0m).Average())))
                    .OrderBy(r => r["PerspectiveCode"]?.ToString()).ToList();
                return new ReportTable(code, "Perspective Achievement Summary", new[] { "PerspectiveCode", "Perspective", "KpiLines", "AvgAchievementPct" }, rows);
            }
            case "RPT-04":
            {
                var latest = await LatestSnapshotIdsAsync(null, cycleId, periodId, ct);
                var cycleGates = await db.PlanningCycles.AsNoTracking()
                    .ToDictionaryAsync(c => c.CycleId, c => c.FinalizationCompletenessGatePct > 0 ? c.FinalizationCompletenessGatePct : 80m, ct);
                var snaps = await db.ScorecardSnapshots.AsNoTracking().Where(s => latest.Contains(s.SnapshotId)).ToListAsync(ct);
                var rows = snaps.OrderBy(s => s.CompletenessPct).Take(take).Select(s =>
                {
                    decimal gate = cycleGates.TryGetValue(s.CycleId, out var g) ? g : 80m;
                    return Row(
                        ("SubjectType", s.SubjectType), ("SubjectId", s.SubjectId), ("PeriodId", s.PeriodId),
                        ("CompletenessPct", s.CompletenessPct), ("FinalScore", s.FinalScore),
                        ("MissingPct", Math.Round(100m - s.CompletenessPct, 2)),
                        ("GatePct", gate), ("CanFinalize", s.CompletenessPct >= gate));
                }).ToList();
                return new ReportTable(code, "Completeness & Missing-Data Report", new[] { "SubjectType", "SubjectId", "PeriodId", "CompletenessPct", "FinalScore", "MissingPct", "GatePct", "CanFinalize" }, rows);
            }
            case "RPT-05":
            {
                var q = from a in db.CalibrationAdjustments.AsNoTracking()
                        join s in db.CalibrationSessions.AsNoTracking() on a.SessionId equals s.SessionId
                        where (cycleId == null || s.CycleId == cycleId.Value)
                           && (periodId == null || s.PeriodId == periodId.Value)
                        select new { a.SubjectType, a.SubjectId, a.PreCalibrationScore, a.AdjustmentDeltaPct, a.PostCalibrationScore, a.Justification, SessionTitle = s.Title, s.Status, a.AdjustedBy };
                var all = await q.OrderByDescending(a => Math.Abs(a.AdjustmentDeltaPct)).Take(take).ToListAsync(ct);
                var rows = all.Select(a => Row(("SubjectType", a.SubjectType), ("SubjectId", a.SubjectId), ("Session", a.SessionTitle),
                    ("SessionStatus", a.Status), ("PreScore", a.PreCalibrationScore), ("DeltaPct", a.AdjustmentDeltaPct),
                    ("PostScore", a.PostCalibrationScore), ("AdjustedBy", a.AdjustedBy), ("Justification", a.Justification ?? ""))).ToList();
                return new ReportTable(code, "Calibration Adjustments Log", new[] { "SubjectType", "SubjectId", "Session", "SessionStatus", "PreScore", "DeltaPct", "PostScore", "AdjustedBy", "Justification" }, rows);
            }
            case "RPT-06":
            {
                var rows = (await db.ImprovementPlans.AsNoTracking().OrderByDescending(p => p.OpenedAtUtc).Take(take).ToListAsync(ct)).Select(p => Row(
                    ("PipId", p.PipId), ("EmployeeId", p.EmployeeId), ("TriggerType", p.TriggerType), ("TriggerScore", p.TriggerScore),
                    ("Status", p.Status), ("OpenedAtUtc", p.OpenedAtUtc.ToString("o")), ("DueDateUtc", p.DueDateUtc.ToString("o")))).ToList();
                return new ReportTable(code, "PIP Register", new[] { "PipId", "EmployeeId", "TriggerType", "TriggerScore", "Status", "OpenedAtUtc", "DueDateUtc" }, rows);
            }
            case "RPT-07":
            {
                var bad = await db.EvidenceDocuments.AsNoTracking().Where(d => d.TamperStatus == "HASH_MISMATCH" || d.TamperStatus == "UNREADABLE").Take(take).ToListAsync(ct);
                var mismatchCustody = await db.EvidenceCustodyLogs.AsNoTracking().Where(c => c.EventType == "REHASH_MISMATCH").CountAsync(ct);
                var rows = bad.Select(d => Row(("EvidenceId", d.EvidenceId), ("ActualId", d.ActualId), ("TamperStatus", d.TamperStatus),
                    ("StoredHash", d.Sha256Hash), ("CustodyMismatchEvents", mismatchCustody))).ToList();
                if (rows.Count == 0) rows.Add(Row(("EvidenceId", ""), ("ActualId", ""), ("TamperStatus", "OK"), ("StoredHash", ""), ("CustodyMismatchEvents", mismatchCustody)));
                return new ReportTable(code, "Evidence Custody & Tamper Report", new[] { "EvidenceId", "ActualId", "TamperStatus", "StoredHash", "CustodyMismatchEvents" }, rows);
            }
            case "RPT-08":
            {
                var rows = (await db.ScoreAuditTrails.AsNoTracking().OrderByDescending(a => a.EventSeq).Take(Math.Clamp(take, 1, 5000)).ToListAsync(ct)).Select(a => Row(
                    ("Seq", a.EventSeq), ("TimestampUtc", a.CreatedAtUtc.ToString("o")), ("EntityType", a.EntityType), ("EntityId", a.EntityId),
                    ("EventType", a.EventType), ("Actor", a.ActorUserId), ("ScoreDelta", a.ScoreDelta), ("PrevHash", a.PrevEntrySha256), ("Hash", a.EntrySha256))).ToList();
                return new ReportTable(code, "Audit Trail Extract", new[] { "Seq", "TimestampUtc", "EntityType", "EntityId", "EventType", "Actor", "ScoreDelta", "PrevHash", "Hash" }, rows);
            }
            case "RPT-09":
            {
                var latest = await LatestSnapshotIdsAsync(ScoringCodes.SubjectUnit, cycleId, periodId, ct);
                var snaps = await db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectType == ScoringCodes.SubjectUnit && latest.Contains(s.SnapshotId)).ToListAsync(ct);
                var units = await db.OrganizationalUnits.AsNoTracking().ToDictionaryAsync(x => x.UnitId, ct);
                var rows = snaps.GroupBy(s => s.SubjectId).Select(g => g.OrderByDescending(s => s.SnapshotVersion).First())
                    .OrderByDescending(s => s.FinalScore).Take(take)
                    .Select((s, i) => Row(("Rank", i + 1), ("UnitId", s.SubjectId),
                        ("UnitCode", units.TryGetValue(s.SubjectId, out var u) ? u.UnitCode : ""),
                        ("UnitName", units.TryGetValue(s.SubjectId, out var u2) ? u2.NameEn : ""),
                        ("FinalScore", s.FinalScore), ("Rating", (int)s.FinalRating))).ToList();
                return new ReportTable(code, "Branch Ranking", new[] { "Rank", "UnitId", "UnitCode", "UnitName", "FinalScore", "Rating" }, rows);
            }
            case "RPT-10":
            {
                var now = DateTimeOffset.UtcNow;
                var rows = (await db.OperationalTasks.AsNoTracking().Where(t => t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.DueDateUtc < now)
                    .OrderBy(t => t.DueDateUtc).Take(take).ToListAsync(ct)).Select(t => Row(
                    ("TaskId", t.TaskId), ("Title", t.Title), ("UnitId", t.UnitId), ("AssignedTo", t.AssignedToEmployeeId),
                    ("DueDateUtc", t.DueDateUtc.ToString("o")), ("OverdueDays", (int)(now - t.DueDateUtc).TotalDays), ("Status", t.Status), ("Priority", t.Priority))).ToList();
                return new ReportTable(code, "Task SLA Breaches", new[] { "TaskId", "Title", "UnitId", "AssignedTo", "DueDateUtc", "OverdueDays", "Status", "Priority" }, rows);
            }
            case "RPT-11":
            {
                var batches = await db.SyncBatchReports.AsNoTracking().OrderByDescending(b => b.StartedAtUtc).Take(take).ToListAsync(ct);
                var regs = await db.IntegrationRegistries.AsNoTracking().ToDictionaryAsync(r => r.IntegrationId, ct);
                var rows = batches.Select(b => Row(("BatchId", b.BatchId),
                    ("Integration", b.IntegrationId is Guid iid && regs.TryGetValue(iid, out var r) ? r.SystemCode : "(manual)"),
                    ("Status", b.Status), ("StartedAtUtc", b.StartedAtUtc.ToString("o")), ("CompletedAtUtc", b.CompletedAtUtc?.ToString("o")),
                    ("Received", b.RecordsReceived), ("Accepted", b.RecordsAccepted), ("Rejected", b.RecordsRejected),
                    ("Errors", b.ErrorReportJson ?? ""))).ToList();
                return new ReportTable(code, "HR/ERP Sync Reconciliation", new[] { "BatchId", "Integration", "Status", "StartedAtUtc", "CompletedAtUtc", "Received", "Accepted", "Rejected", "Errors" }, rows);
            }
            case "RPT-12":
            {
                var cycles = await db.PlanningCycles.AsNoTracking().Where(c => cycleId == null || c.CycleId == cycleId.Value).ToListAsync(ct);
                var rows = new List<Dictionary<string, object?>>();
                foreach (var c in cycles)
                {
                    var periods = await db.FiscalPeriods.AsNoTracking().Where(p => p.CycleId == c.CycleId && (periodId == null || p.PeriodId == periodId.Value)).ToListAsync(ct);
                    foreach (var p in periods)
                    {
                        var latest = await LatestSnapshotIdsAsync(null, c.CycleId, p.PeriodId, ct);
                        var snaps = await db.ScorecardSnapshots.AsNoTracking().Where(s => latest.Contains(s.SnapshotId)).ToListAsync(ct);
                        rows.Add(Row(("Cycle", c.FiscalYearLabel), ("PeriodCode", p.PeriodCode), ("PeriodType", p.PeriodType),
                            ("FinalizedSnapshots", snaps.Count),
                            ("AvgFinalScore", snaps.Count == 0 ? 0m : Math.Round(snaps.Average(s => s.FinalScore), 2)),
                            ("MinCompletenessPct", snaps.Count == 0 ? 0m : snaps.Min(s => s.CompletenessPct)),
                            ("GatePct", c.FinalizationCompletenessGatePct),
                            ("CertifiedAtUtc", DateTimeOffset.UtcNow.ToString("o"))));
                    }
                }
                return new ReportTable(code, "Period Close Certificate", new[] { "Cycle", "PeriodCode", "PeriodType", "FinalizedSnapshots", "AvgFinalScore", "MinCompletenessPct", "GatePct", "CertifiedAtUtc" }, rows);
            }
            default:
                throw new ArgumentException($"Unknown report code '{code}'.");
        }
    }
}

/// <summary>CSV + minimal XLSX (OpenXML inline strings) artifact writers — no external packages.</summary>
public static class ReportArtifactWriter
{
    public static byte[] ToCsv(ReportTable table)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", table.Columns.Select(EscapeCsv)));
        foreach (var row in table.Rows)
            sb.AppendLine(string.Join(",", table.Columns.Select(c => EscapeCsv(FormatCell(row.TryGetValue(c, out var v) ? v : null)))));
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static string FormatCell(object? v) => v switch
    {
        null => "",
        decimal d => d.ToString(CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToString("o"),
        DateTime dt => dt.ToString("o", CultureInfo.InvariantCulture),
        bool b => b ? "TRUE" : "FALSE",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? ""
    };

    private static string EscapeCsv(string s)
        => s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    private static string EscapeXml(string s)
        => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>Single-sheet XLSX with inline strings/numbers — readable by Excel/LibreOffice.</summary>
    public static byte[] ToXlsx(ReportTable table)
    {
        string ColName(int i)
        {
            string n = ""; int x = i + 1;
            while (x > 0) { int m = (x - 1) % 26; n = (char)('A' + m) + n; x = (x - 1) / 26; }
            return n;
        }
        string CellVal(object? v)
        {
            if (v is null) return "";
            if (v is decimal or double or int or long) return $"<c r=\"{{}}\"><v>{Convert.ToString(v, CultureInfo.InvariantCulture)}</v></c>";
            return $"<c r=\"{{}}\" t=\"inlineStr\"><is><t>{EscapeXml(FormatCell(v))}</t></is></c>";
        }

        var sheet = new StringBuilder();
        sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sheet.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        int r = 1;
        sheet.Append($"<row r=\"{r}\">");
        for (int c = 0; c < table.Columns.Count; c++)
            sheet.Append(CellVal(table.Columns[c]).Replace("{}", $"{ColName(c)}{r}"));
        sheet.Append("</row>");
        foreach (var row in table.Rows)
        {
            r++;
            sheet.Append($"<row r=\"{r}\">");
            for (int c = 0; c < table.Columns.Count; c++)
            {
                var v = row.TryGetValue(table.Columns[c], out var val) ? val : null;
                sheet.Append(CellVal(v).Replace("{}", $"{ColName(c)}{r}"));
            }
            sheet.Append("</row>");
        }
        sheet.Append("</sheetData></worksheet>");

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string content)
            {
                var e = zip.CreateEntry(name);
                using var w = new StreamWriter(e.Open(), Encoding.UTF8);
                w.Write(content);
            }
            Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            Add("xl/worksheets/sheet1.xml", sheet.ToString());
        }
        return ms.ToArray();
    }

    public static byte[] ToHtml(ReportTable table)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><style>body{font-family:Segoe UI,sans-serif}table{border-collapse:collapse}td,th{border:1px solid #ccc;padding:4px 8px}</style></head><body>");
        sb.Append($"<h2>{EscapeXml(table.Title)} ({EscapeXml(table.Code)})</h2><table><thead><tr>");
        foreach (var c in table.Columns) sb.Append($"<th>{EscapeXml(c)}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var row in table.Rows)
        {
            sb.Append("<tr>");
            foreach (var c in table.Columns)
                sb.Append($"<td>{EscapeXml(FormatCell(row.TryGetValue(c, out var v) ? v : null))}</td>");
            sb.Append("</tr>");
        }
        sb.Append($"</tbody></table><p>Generated {DateTimeOffset.UtcNow:o} · EPMS BSC</p></body></html>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
