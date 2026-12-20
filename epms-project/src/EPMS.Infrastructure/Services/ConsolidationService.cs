using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

public sealed record UnitEvaluation(Guid UnitId, Guid PeriodId, ScorecardResult Result, IReadOnlyList<KpiScoreInput> Inputs);

/// <summary>
/// Builds scorecard inputs from persisted KPIs + monthly actuals for a formal period, runs the pure
/// scoring engine (Spec §11), consolidates units bottom-up (stage 6→1 with UnitScoreCompositionPolicy
/// alphas), applies calibration and writes immutable snapshots. Shared by the API and JOB-01.
///
/// v2.0 Phase 0/3 upgrades:
///  • approved KPI formula versions are EXECUTED (FormulaEvaluator transforms raw actuals and their
///    monthly targets through the same derivation before the engine ratio; div-by-zero/missing → NOT_REPORTED);
///  • dataset-preloaded set-based queries replace the former per-KPI/per-month round-trips (8,000-employee scale);
///  • Scoring.* settings (cap ceiling, finalization gate) are genuinely consumed via SettingsResolver.
/// </summary>
public sealed class ConsolidationService
{
    private readonly EpmsDbContext _db;
    private readonly IScoringEngine _engine;
    private readonly IAuditService _audit;
    private readonly SettingsResolver _settings;

    public ConsolidationService(EpmsDbContext db, IScoringEngine engine, IAuditService audit, SettingsResolver settings)
    {
        _db = db; _engine = engine; _audit = audit; _settings = settings;
    }

    /// <summary>Preloaded read model for one formal period — a constant number of queries regardless of scale.</summary>
    private sealed record Dataset(
        IReadOnlyList<FiscalPeriod> MonthlyPeriods,
        IReadOnlyDictionary<Guid, KPI> KpisById,
        IReadOnlyDictionary<Guid, List<KPI>> KpisByObjective,
        IReadOnlyDictionary<Guid, Guid> ObjectiveOwnerMap,
        IReadOnlyDictionary<Guid, List<KPIMilestone>> MilestonesByKpi,
        IReadOnlyDictionary<(Guid KpiId, Guid PeriodId, Guid SubjectId), PerformanceActual> LatestActuals,
        IReadOnlyDictionary<Guid, string> FormulaByKpiId,
        decimal CapCeilingPct);

    private async Task<Dataset> LoadDatasetAsync(FiscalPeriod formalPeriod, CancellationToken ct)
    {
        var monthlyPeriods = await _db.FiscalPeriods.AsNoTracking()
            .Where(p => p.CycleId == formalPeriod.CycleId && p.PeriodType == "MONTHLY" && p.MonthsFrom >= formalPeriod.MonthsFrom && p.MonthsTo <= formalPeriod.MonthsTo)
            .OrderBy(p => p.SequenceNo).ToListAsync(ct);
        var monthlyIds = monthlyPeriods.Select(p => p.PeriodId).ToHashSet();

        var objectives = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => o.CycleId == formalPeriod.CycleId).ToListAsync(ct);
        var kpisByObjective = new Dictionary<Guid, List<KPI>>();
        var allKpis = await _db.KPIs.AsNoTracking()
            .Where(k => k.Status == "ACTIVE" && objectives.Select(o => o.ObjectiveId).Contains(k.ObjectiveId)).ToListAsync(ct);
        foreach (var k in allKpis)
        {
            if (!kpisByObjective.TryGetValue(k.ObjectiveId, out var list)) kpisByObjective[k.ObjectiveId] = list = new List<KPI>();
            list.Add(k);
        }

        var kpiIds = allKpis.Select(k => k.KpiId).ToList();
        var milestones = kpiIds.Count == 0 ? new List<KPIMilestone>()
            : await _db.KPIMilestones.AsNoTracking().Where(m => kpiIds.Contains(m.KpiId)).ToListAsync(ct);
        var milestonesByKpi = milestones.GroupBy(m => m.KpiId).ToDictionary(g => g.Key, g => g.ToList());

        // Latest actual per (KPI, month, subject) in ONE query (restatements chain via SupersedesActualId;
        // the newest server receipt wins, ties broken by ActualId for determinism).
        var actualRows = kpiIds.Count == 0 || monthlyIds.Count == 0 ? new List<PerformanceActual>()
            : await _db.PerformanceActuals.AsNoTracking()
                .Where(a => kpiIds.Contains(a.KpiId) && monthlyIds.Contains(a.PeriodId))
                .OrderByDescending(a => a.ServerReceivedAtUtc).ThenByDescending(a => a.ActualId).ToListAsync(ct);
        var latest = new Dictionary<(Guid, Guid, Guid), PerformanceActual>();
        foreach (var a in actualRows)
        {
            var key = (a.KpiId, a.PeriodId, a.SubjectId);
            if (!latest.ContainsKey(key)) latest[key] = a;
        }

        // Approved formula expressions bound to each KPI's current version.
        var formulaByKpi = new Dictionary<Guid, string>();
        var versionIds = allKpis.Where(k => k.CurrentFormulaVersionId is not null).Select(k => k.CurrentFormulaVersionId!.Value).Distinct().ToList();
        if (versionIds.Count > 0)
        {
            var versions = await _db.KPIFormulaVersions.AsNoTracking()
                .Where(v => versionIds.Contains(v.FormulaVersionId) && v.ApprovedBy != null).ToListAsync(ct);
            var exprByVersion = versions.Where(v => !string.IsNullOrWhiteSpace(v.ExpressionText)).ToDictionary(v => v.FormulaVersionId, v => v.ExpressionText);
            foreach (var k in allKpis)
                if (k.CurrentFormulaVersionId is Guid vid && exprByVersion.TryGetValue(vid, out var expr))
                    formulaByKpi[k.KpiId] = expr;
        }

        decimal capCeiling = await _settings.GetDecimalAsync("Performance.MaxAchievementPct", 120m, ct);

        return new Dataset(monthlyPeriods, allKpis.ToDictionary(k => k.KpiId),
            kpisByObjective, objectives.ToDictionary(o => o.ObjectiveId, o => o.OwnerUnitId),
            milestonesByKpi, latest, formulaByKpi, capCeiling);
    }

    private List<KpiScoreInput> BuildInputs(Dataset ds, Guid subjectId, string subjectType, FiscalPeriod formalPeriod)
    {
        if (subjectType == ScoringCodes.SubjectUnit)
            return UnitInputs(ds, subjectId, formalPeriod);
        // Employee subjects: KPIs they have reported actuals against (personal scorecard lines).
        var ids = ds.LatestActuals.Where(kv => kv.Key.SubjectId == subjectId).Select(kv => kv.Key.KpiId).Distinct();
        return ids.Where(id => ds.KpisById.ContainsKey(id)).Select(id => ds.KpisById[id])
            .Select(kpi => ToInput(ds, kpi, subjectId, formalPeriod)).ToList();
    }

    private KpiScoreInput ToInput(Dataset ds, KPI kpi, Guid subjectId, FiscalPeriod formalPeriod)
    {
        decimal monthlyProrata = (kpi.AnnualTargetValue ?? 0m) / 12m;
        decimal daysTotal = Math.Max(1m, (decimal)(formalPeriod.EndDateUtc - formalPeriod.StartDateUtc).TotalDays);
        string? formula = ds.FormulaByKpiId.TryGetValue(kpi.KpiId, out var f) ? f : null;

        var months = new List<MonthInput>();
        foreach (var mp in ds.MonthlyPeriods)
        {
            ds.LatestActuals.TryGetValue((kpi.KpiId, mp.PeriodId, subjectId), out var a);
            decimal? rawTarget = a?.TargetValue ?? monthlyProrata;
            bool reported = a is not null && a.Status != ScoringCodes.NotReported && a.RawActualValue.HasValue;

            decimal? rawActual = a?.RawActualValue;
            decimal? effActual = rawActual, effTarget = rawTarget;
            if (formula is not null && reported)
            {
                decimal daysElapsed = Math.Max(0m, (decimal)(mp.EndDateUtc - formalPeriod.StartDateUtc).TotalDays);
                var vars = new FormulaEvaluator.FormulaVariableSet(
                    Actual: rawActual, Target: rawTarget, AnnualTarget: kpi.AnnualTargetValue,
                    Baseline: kpi.BaselineValue, Volume: a?.VolumeWeight,
                    Numerator: rawActual, Denominator: rawTarget, Weight: kpi.WeightPct,
                    DaysElapsed: daysElapsed, DaysTotal: daysTotal);
                try
                {
                    effActual = FormulaEvaluator.Evaluate(formula, vars);
                    // Same derivation transforms the target (with actual := target) so ratios stay meaningful.
                    effTarget = FormulaEvaluator.Evaluate(formula, vars with { Actual = rawTarget, Numerator = rawTarget });
                }
                catch (FormulaEvaluator.FormulaException) { effActual = null; effTarget = null; }
                if (effActual is null) reported = false; // undefined derivation → NOT_REPORTED, never 0
            }
            months.Add(new MonthInput(effActual, effTarget, a?.VolumeWeight, null, null, reported));
        }

        decimal cap = kpi.CapPct <= 0 ? 100m : kpi.CapPct;
        if (ds.CapCeilingPct > 0) cap = Math.Min(cap, ds.CapCeilingPct);

        return new KpiScoreInput
        {
            Code = kpi.KpiCode,
            KpiType = kpi.KpiType,
            AccumulationMethod = string.IsNullOrWhiteSpace(kpi.AccumulationMethod) ? ScoringCodes.PointInTime : kpi.AccumulationMethod,
            WeightPct = kpi.WeightPct,
            Target = kpi.AnnualTargetValue,
            Baseline = kpi.BaselineValue,
            IsBaselineRelative = kpi.IsBaselineRelative,
            FloorPct = kpi.FloorPct,
            CapPct = cap,
            PenaltyScale = kpi.ZeroTargetPenaltyScale,
            DeadbandInner = kpi.ToleranceInner,
            DeadbandOuter = kpi.ToleranceOuter,
            IsReported = months.Any(m => m.Reported),
            Milestones = ds.MilestonesByKpi.TryGetValue(kpi.KpiId, out var ms)
                ? ms.Select(m => new MilestoneInput(m.WeightPct, m.CompletionFactorPct ?? 0m)).ToList()
                : new List<MilestoneInput>(),
            MonthlySeries = months
        };
    }

    private async Task<PolicySnapshot> GateAsync(FiscalPeriod formalPeriod, CancellationToken ct)
    {
        decimal cycleGate = await _db.PlanningCycles.AsNoTracking().Where(c => c.CycleId == formalPeriod.CycleId)
            .Select(c => c.FinalizationCompletenessGatePct).FirstOrDefaultAsync(ct);
        decimal settingGate = await _settings.GetDecimalAsync("Performance.FinalizationGatePct", 80m, ct);
        decimal gate = cycleGate > 0 ? cycleGate : settingGate;
        return new PolicySnapshot(gate <= 0 ? 100m : gate);
    }

    public async Task<UnitEvaluation> EvaluateUnitAsync(Guid unitId, Guid periodId, CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstAsync(p => p.PeriodId == periodId, ct);
        var ds = await LoadDatasetWithUnitMapAsync(period, ct);
        var inputs = BuildInputs(ds, unitId, ScoringCodes.SubjectUnit, period);
        var result = _engine.Evaluate(inputs, await GateAsync(period, ct));
        return new UnitEvaluation(unitId, periodId, result, inputs);
    }

    /// <summary>Evaluate any subject (unit or employee) — used by JOB-01 and the scoring APIs.</summary>
    public async Task<ScorecardResult> EvaluateSubjectAsync(string subjectType, Guid subjectId, Guid periodId, CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstAsync(p => p.PeriodId == periodId, ct);
        var ds = await LoadDatasetWithUnitMapAsync(period, ct);
        var inputs = BuildInputs(ds, subjectId, subjectType, period);
        return _engine.Evaluate(inputs, await GateAsync(period, ct));
    }

    private async Task<Dataset> LoadDatasetWithUnitMapAsync(FiscalPeriod formalPeriod, CancellationToken ct)
    {
        var ds = await LoadDatasetAsync(formalPeriod, ct);
        return ds;
    }

public sealed record HierarchicalRollupNode(
    string NodeId,
    string? ParentNodeId,
    string Tier,
    int TierOrder,
    string SubjectType,
    Guid SubjectId,
    string Code,
    string Name,
    decimal? DirectScorePct,
    decimal? EmployeeRollupPct,
    decimal? ChildRollupPct,
    decimal? EffectiveScorePct,
    decimal WeightPct,
    decimal? ContributionPoints,
    int KpiCount,
    int ChildCount,
    bool IsDeduplicated,
    string ThresholdBand,
    string Status);

public sealed record HierarchicalRollupReport(
    Guid CycleId,
    Guid PeriodId,
    string CycleLabel,
    string PeriodLabel,
    decimal? CompanyScorePct,
    int UnitsEvaluated,
    int EmployeesEvaluated,
    int DeduplicatedLinksCount,
    DateTimeOffset ComputedAtUtc,
    IReadOnlyList<object> TierSummary,
    IReadOnlyList<HierarchicalRollupNode> Nodes);

/// <summary>Bottom-up consolidation (Spec §11.5): children first (deepest stage first), alpha-blended per
    /// UnitScoreCompositionPolicy, link-weighted via ObjectiveCascadingLinks.ContributionWeightPct /
    /// AllocationSharePct, Individual employee scores rolled up into leaf/parent units, and SHARED_JOINT
    /// children de-duplicated by SourceResultId (INV-21).</summary>
    public async Task<IReadOnlyDictionary<Guid, decimal?>> ConsolidateAsync(Guid cycleId, Guid periodId, CancellationToken ct = default)
    {
        var report = await ComputeHierarchicalRollupAsync(cycleId, periodId, ct);
        return report.Nodes
            .Where(n => n.SubjectType == ScoringCodes.SubjectUnit)
            .ToDictionary(n => n.SubjectId, n => n.EffectiveScorePct);
    }

    public async Task<HierarchicalRollupReport> ComputeHierarchicalRollupAsync(Guid cycleId, Guid periodId, CancellationToken ct = default)
    {
        var cycle = await _db.PlanningCycles.AsNoTracking().FirstOrDefaultAsync(c => c.CycleId == cycleId, ct);
        var period = await _db.FiscalPeriods.AsNoTracking().FirstAsync(p => p.PeriodId == periodId, ct);
        var ds = await LoadDatasetAsync(period, ct);
        var gate = await GateAsync(period, ct);

        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null)
            .OrderByDescending(u => u.LevelStage)
            .ToListAsync(ct);
        var unitIds = units.Select(u => u.UnitId).ToHashSet();

        var links = await _db.ObjectiveCascadingLinks.AsNoTracking()
            .Where(l => l.CycleId == cycleId && l.ApprovalStatus == "APPROVED")
            .ToListAsync(ct);
        var policies = await _db.UnitScoreCompositionPolicies.AsNoTracking()
            .Where(p => p.EffectiveTo == null && unitIds.Contains(p.UnitId))
            .ToListAsync(ct);
        var policyByUnit = policies.GroupBy(p => p.UnitId).ToDictionary(g => g.Key, g => g.First());

        var childUnitByObjective = await ChildUnitByObjectiveAsync(units, ct);

        // Compute direct unit scores & link weight lookup per child unit
        var direct = new Dictionary<Guid, decimal?>();
        var unitKpiCounts = new Dictionary<Guid, int>();
        foreach (var u in units)
        {
            var inputs = UnitInputs(ds, u.UnitId, period);
            unitKpiCounts[u.UnitId] = inputs.Count;
            var result = _engine.Evaluate(inputs, gate);
            direct[u.UnitId] = result.FinalPct ?? result.ProvisionalPct;
        }

        // Compute Individual employee scores from real PerformanceActuals in this period
        var reportingEmpIds = ds.LatestActuals.Keys.Select(k => k.SubjectId).Where(id => !unitIds.Contains(id)).Distinct().ToList();
        var empRows = reportingEmpIds.Count == 0
            ? new List<Employee>()
            : await _db.Employees.AsNoTracking()
                .Where(e => reportingEmpIds.Contains(e.EmployeeId))
                .ToListAsync(ct);

        var empScoresByUnit = new Dictionary<Guid, List<(Employee Emp, decimal? Score, int KpiCount)>>();
        var empNodes = new List<HierarchicalRollupNode>();
        int empEvaluated = 0;

        foreach (var emp in empRows)
        {
            var empInputs = BuildInputs(ds, emp.EmployeeId, "EMPLOYEE", period);
            if (empInputs.Count == 0) continue;
            var empRes = _engine.Evaluate(empInputs, gate);
            var empScore = empRes.FinalPct ?? empRes.ProvisionalPct;
            empEvaluated++;

            if (emp.PrimaryUnitId is Guid puid && unitIds.Contains(puid))
            {
                if (!empScoresByUnit.TryGetValue(puid, out var bucket))
                    empScoresByUnit[puid] = bucket = new List<(Employee, decimal?, int)>();
                bucket.Add((emp, empScore, empInputs.Count));
            }
        }

        // Weight of each child unit from approved ObjectiveCascadingLinks (fallback to 1.0 equal weight)
        decimal WeightForChildUnit(Guid childUnitId)
        {
            var matching = links.Where(l =>
                childUnitByObjective.TryGetValue(l.ChildObjectiveId, out var cu) && cu == childUnitId).ToList();
            if (matching.Count == 0) return 1m;
            decimal sum = matching.Sum(l => l.ContributionWeightPct > 0 ? l.ContributionWeightPct : (l.AllocationSharePct ?? 0m));
            return sum > 0 ? sum : 1m;
        }

        static string TierNameFor(OrganizationalUnit u)
        {
            var name = (u.NameEn ?? string.Empty).ToUpperInvariant();
            var type = (u.UnitType ?? string.Empty).ToUpperInvariant();
            if (u.ParentUnitId is null || u.LevelStage <= 1) return "Company Strategy";
            if (type.Contains("DG") && !type.Contains("DDG") || name.Contains("DIRECTOR GENERAL") && !name.Contains("DEPUTY")) return "Director General";
            if (type.Contains("DDG") || name.Contains("DEPUTY")) return "Deputy DG";
            if (u.LevelStage == 2 || type.Contains("SECTOR") || type.Contains("OFFICE")) return "Director General";
            if (u.LevelStage == 3) return "Deputy DG";
            if (u.LevelStage == 4 || type.Contains("DEPARTMENT") || type.Contains("DIRECTORATE")) return "Department / ICT";
            return "Team / Branch";
        }

        static int TierOrderFor(string tier) => tier switch
        {
            "Company Strategy" => 1,
            "Director General" => 2,
            "Deputy DG" => 3,
            "Department / ICT" => 4,
            "Team / Branch" => 5,
            "Individual" => 6,
            _ => 5
        };

        static string BandOf(decimal? score)
        {
            if (score is null) return "UNSCORED";
            return score.Value >= 90m ? "EXCEEDING"
                : score.Value >= 80m ? "ON_TRACK"
                : score.Value >= 70m ? "WATCH"
                : "CRITICAL";
        }

        var consolidated = new Dictionary<Guid, decimal?>();
        var unitNodes = new List<HierarchicalRollupNode>();
        int dedupCount = 0;

        foreach (var u in units.OrderByDescending(x => x.LevelStage))
        {
            var children = units.Where(x => x.ParentUnitId == u.UnitId).ToList();
            decimal? childRollup = null;
            var dedupFlags = new HashSet<Guid>();

            if (children.Count > 0)
            {
                var seenSources = new HashSet<Guid>();
                decimal wSum = 0m, weighted = 0m;
                foreach (var child in children)
                {
                    if (!consolidated.TryGetValue(child.UnitId, out var childScore) || childScore is null) continue;
                    // INV-21: skip a child whose cascading result was already counted via a sibling.
                    Guid? src = SourceResultForChild(childUnitByObjective, child.UnitId, links);
                    if (src is Guid s && s != Guid.Empty && !seenSources.Add(s))
                    {
                        dedupFlags.Add(child.UnitId);
                        dedupCount++;
                        continue;
                    }
                    decimal w = WeightForChildUnit(child.UnitId);
                    weighted += childScore.Value * w;
                    wSum += w;
                }
                childRollup = wSum == 0m ? null : Math.Round(weighted / wSum, 2);
            }

            // Roll up Individual employee scores into this unit when present
            decimal? empRollup = null;
            int empChildCount = 0;
            if (empScoresByUnit.TryGetValue(u.UnitId, out var unitEmps) && unitEmps.Count > 0)
            {
                var scoredEmps = unitEmps.Where(x => x.Score.HasValue).ToList();
                empChildCount = unitEmps.Count;
                if (scoredEmps.Count > 0)
                    empRollup = Math.Round(scoredEmps.Average(x => x.Score!.Value), 2);
            }

            // Blend child units and reporting employees for effective rollup signal
            decimal? combinedRollup = (childRollup, empRollup) switch
            {
                (decimal c, decimal e) => Math.Round((c * 0.70m) + (e * 0.30m), 2),
                (decimal c, null) => c,
                (null, decimal e) => e,
                _ => null
            };

            policyByUnit.TryGetValue(u.UnitId, out var policy);
            decimal aD = policy?.AlphaDirectPct ?? (combinedRollup.HasValue && direct[u.UnitId].HasValue ? 60m : direct[u.UnitId].HasValue ? 100m : 0m);
            decimal aR = policy?.AlphaRollupPct ?? (combinedRollup.HasValue && direct[u.UnitId].HasValue ? 40m : combinedRollup.HasValue ? 100m : 0m);
            decimal aS = policy?.AlphaSharedPct ?? 0m;
            if (aD + aR + aS == 0m) aD = 100m;

            var effective = _engine.ConsolidateUnit(direct[u.UnitId], combinedRollup, null, aD, aR, aS);
            if (effective.HasValue) effective = Math.Round(effective.Value, 2);
            consolidated[u.UnitId] = effective;

            string tier = TierNameFor(u);
            decimal unitWeight = WeightForChildUnit(u.UnitId);
            decimal? contrib = effective.HasValue && u.ParentUnitId.HasValue
                ? Math.Round(effective.Value * Math.Min(100m, unitWeight) / 100m, 2)
                : effective;

            unitNodes.Add(new HierarchicalRollupNode(
                NodeId: "U:" + u.UnitId,
                ParentNodeId: u.ParentUnitId.HasValue ? "U:" + u.ParentUnitId.Value : null,
                Tier: tier,
                TierOrder: TierOrderFor(tier),
                SubjectType: ScoringCodes.SubjectUnit,
                SubjectId: u.UnitId,
                Code: u.UnitCode,
                Name: u.NameEn,
                DirectScorePct: direct[u.UnitId].HasValue ? Math.Round(direct[u.UnitId]!.Value, 2) : null,
                EmployeeRollupPct: empRollup,
                ChildRollupPct: childRollup,
                EffectiveScorePct: effective,
                WeightPct: Math.Round(unitWeight, 2),
                ContributionPoints: contrib,
                KpiCount: unitKpiCounts.GetValueOrDefault(u.UnitId),
                ChildCount: children.Count + empChildCount,
                IsDeduplicated: dedupFlags.Count > 0,
                ThresholdBand: BandOf(effective),
                Status: effective.HasValue ? (effective.Value >= 80m ? "ON_TRACK" : "AT_RISK") : "PENDING"
            ));

            // Append child employee nodes anchored under this unit
            if (unitEmps is not null)
            {
                decimal eqShare = unitEmps.Count > 0 ? Math.Round(100m / unitEmps.Count, 1) : 0m;
                foreach (var (emp, eScore, eKpis) in unitEmps)
                {
                    var rounded = eScore.HasValue ? Math.Round(eScore.Value, 2) : (decimal?)null;
                    empNodes.Add(new HierarchicalRollupNode(
                        NodeId: "E:" + emp.EmployeeId,
                        ParentNodeId: "U:" + u.UnitId,
                        Tier: "Individual",
                        TierOrder: 6,
                        SubjectType: "EMPLOYEE",
                        SubjectId: emp.EmployeeId,
                        Code: emp.HrExternalId,
                        Name: emp.FullNameEn,
                        DirectScorePct: rounded,
                        EmployeeRollupPct: null,
                        ChildRollupPct: null,
                        EffectiveScorePct: rounded,
                        WeightPct: eqShare,
                        ContributionPoints: rounded.HasValue ? Math.Round(rounded.Value * eqShare / 100m, 2) : null,
                        KpiCount: eKpis,
                        ChildCount: 0,
                        IsDeduplicated: false,
                        ThresholdBand: BandOf(rounded),
                        Status: rounded.HasValue ? (rounded.Value >= 80m ? "ON_TRACK" : "AT_RISK") : "PENDING"
                    ));
                }
            }
        }

        var allNodes = unitNodes.OrderBy(n => n.TierOrder).ThenBy(n => n.Code)
            .Concat(empNodes.OrderBy(n => n.Code))
            .ToList();

        var tierSummary = new[] { "Company Strategy", "Director General", "Deputy DG", "Department / ICT", "Team / Branch", "Individual" }
            .Select(t =>
            {
                var inTier = allNodes.Where(n => n.Tier == t).ToList();
                var scored = inTier.Where(n => n.EffectiveScorePct.HasValue).Select(n => n.EffectiveScorePct!.Value).ToList();
                return (object)new
                {
                    tier = t,
                    tierOrder = TierOrderFor(t),
                    nodesCount = inTier.Count,
                    scoredCount = scored.Count,
                    avgScorePct = scored.Count > 0 ? Math.Round(scored.Average(), 2) : (decimal?)null,
                    atRiskCount = inTier.Count(n => n.EffectiveScorePct.HasValue && n.EffectiveScorePct.Value < 80m)
                };
            }).ToList();

        var rootScores = unitNodes.Where(n => n.ParentNodeId is null && n.EffectiveScorePct.HasValue).Select(n => n.EffectiveScorePct!.Value).ToList();
        decimal? companyScore = rootScores.Count > 0
            ? Math.Round(rootScores.Average(), 2)
            : (unitNodes.Any(n => n.EffectiveScorePct.HasValue) ? Math.Round(unitNodes.Where(n => n.EffectiveScorePct.HasValue).Average(n => n.EffectiveScorePct!.Value), 2) : null);

        return new HierarchicalRollupReport(
            CycleId: cycleId,
            PeriodId: periodId,
            CycleLabel: cycle?.FiscalYearLabel ?? "Active Cycle",
            PeriodLabel: period.LabelEn,
            CompanyScorePct: companyScore,
            UnitsEvaluated: units.Count,
            EmployeesEvaluated: empEvaluated,
            DeduplicatedLinksCount: dedupCount,
            ComputedAtUtc: DateTimeOffset.UtcNow,
            TierSummary: tierSummary,
            Nodes: allNodes
        );
    }

    private async Task<Dictionary<Guid, Guid>> ChildUnitByObjectiveAsync(List<OrganizationalUnit> units, CancellationToken ct)
    {
        // ObjectiveId (child) → child OwnerUnitId, for INV-21 source-result dedupe.
        var map = new Dictionary<Guid, Guid>();
        var owners = await _db.StrategicObjectives.AsNoTracking()
            .Where(o => units.Select(u => u.UnitId).Contains(o.OwnerUnitId))
            .Select(o => new { o.ObjectiveId, o.OwnerUnitId }).ToListAsync(ct);
        foreach (var o in owners) map[o.ObjectiveId] = o.OwnerUnitId;
        return map;
    }

    private static Guid? SourceResultForChild(Dictionary<Guid, Guid> childUnitByObjective, Guid childUnitId, List<ObjectiveCascadingLink> links)
    {
        foreach (var l in links)
        {
            if (l.SourceResultId is Guid src && src != Guid.Empty
                && childUnitByObjective.TryGetValue(l.ChildObjectiveId, out var childUnit)
                && childUnit == childUnitId)
                return src;
        }
        return null;
    }

    private List<KpiScoreInput> UnitInputs(Dataset ds, Guid unitId, FiscalPeriod formalPeriod)
    {
        // Objectives owned by the unit → their KPIs (preloaded map keyed by objective; owner map rebuilt cheaply
        // from the dataset's objective list stored on first load).
        var objIds = ds.ObjectiveOwnerMap.Where(kv => kv.Value == unitId).Select(kv => kv.Key).ToList();
        var kpis = objIds.Where(id => ds.KpisByObjective.ContainsKey(id)).SelectMany(id => ds.KpisByObjective[id]);
        return kpis.Select(kpi => ToInput(ds, kpi, unitId, formalPeriod)).ToList();
    }

    public async Task<ScorecardSnapshot> FinalizeUnitAsync(Guid unitId, Guid periodId, string finalizedBy, CancellationToken ct = default)
    {
        var period = await _db.FiscalPeriods.AsNoTracking().FirstAsync(p => p.PeriodId == periodId, ct);
        var eval = await EvaluateUnitAsync(unitId, periodId, ct);
        if (!eval.Result.CanFinalize)
            throw new InvalidOperationException($"Cannot finalize: completeness {eval.Result.CompletenessPct:0.##}% ({eval.Result.BlockReason}). INV-09.");
        var existing = await _db.ScorecardSnapshots.Where(s => s.SubjectId == unitId && s.PeriodId == periodId).OrderByDescending(s => s.SnapshotVersion).FirstOrDefaultAsync(ct);
        var payload = JsonSerializer.Serialize(eval.Result);
        var snapshot = new ScorecardSnapshot
        {
            CycleId = period.CycleId, PeriodId = periodId, SubjectType = ScoringCodes.SubjectUnit, SubjectId = unitId,
            SnapshotVersion = (existing?.SnapshotVersion ?? 0) + 1, ParentSnapshotId = existing?.SnapshotId,
            ResultsScore = eval.Result.FinalPct, ProvisionalScore = eval.Result.ProvisionalPct,
            ConservativeFloorScore = eval.Result.ConservativePct, CompletenessPct = eval.Result.CompletenessPct,
            PreCalibrationScore = eval.Result.FinalPct,
            FinalScore = eval.Result.FinalPct ?? 0m,
            FinalRating = (byte)_engine.Rating(eval.Result.FinalPct ?? 0m),
            PayloadJson = payload,
            PayloadSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant(),
            FinalizedBy = finalizedBy, FinalizedAtUtc = DateTimeOffset.UtcNow, FinalizationReason = "JOB-01/API finalize"
        };
        _db.ScorecardSnapshots.Add(snapshot);
        foreach (var line in eval.Result.Lines)
        {
            var input = eval.Inputs.FirstOrDefault(i => i.Code == line.Code);
            _db.SnapshotKpiLines.Add(new SnapshotKpiLine
            {
                LineId = Guid.NewGuid(), SnapshotId = snapshot.SnapshotId, LineType = "KPI",
                TargetValue = input?.Target, ActualValue = input?.Actual,
                AchievementPct = line.AchievementPct, WeightPct = line.WeightPct,
                ContributionPoints = line.AchievementPct is null ? null : line.AchievementPct.Value * line.WeightPct / 100m
            });
        }
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("ScorecardSnapshot", snapshot.SnapshotId, "FINALIZED", finalizedBy, null, payload, snapshot.FinalScore, ct: ct);
        return snapshot;
    }
}
