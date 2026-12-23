import React, { useMemo, useState } from 'react';
import {
  ArrowDownCircle,
  ArrowUpCircle,
  Building2,
  FileBarChart2,
  GitBranch,
  Layers,
  RefreshCw,
  Target,
  TrendingDown,
  TrendingUp,
  Workflow,
} from 'lucide-react';
import {
  EXECUTIVE_DATASETS,
  FISCAL_PERIODS,
  OVERDUE_DELIVERABLES,
  PLANNING_CYCLES,
  SCORECARD_SNAPSHOTS,
  STRATEGIC_RISKS,
} from '../data/epmsData';
import type { EpmsNotification, ScorecardSnapshot, StrategicRisk } from '../types/epms';
import {
  AnimatedKpiCard,
  ApprovalDonutChart,
  ComparisonBarChart,
  LinearPerspectiveGauges,
  RadialScoreGauge,
  RiskMatrixGrid,
  StrategicTrendChart,
} from '../components/charts/PerformanceCharts';
import { PerspectiveTrendRechart } from '../components/charts/PerspectiveTrendRechart';
import { ExecutiveKpiMatrix } from '../components/charts/ExecutiveKpiMatrix';
import { DevExpressExportToolbar } from '../components/ui/DevExpressExportToolbar';
import { KpiApprovalDrawer } from '../components/ui/KpiApprovalDrawer';
import {
  DataTable,
  ModalDialog,
  Panel,
  ScoreValue,
  StatusText,
  ToastBanner,
} from '../components/ui/WorkspacePrimitives';
import {
  normalizePerspective,
  type CanonicalPerspectiveCode,
} from '../utils/perspectiveValidation';
import {
  matchesBusinessUnit,
  matchesDateRange,
  matchesRiskSeverity,
  unitMatchesGlobalRiskFilter,
  useGlobalFilters,
} from '../context/GlobalFilterContext';

export function ExecutiveDashboard({
  onNavigate,
  onPushNotifications,
  onDrillToPerspective,
  onDrillToUnit,
}: {
  onNavigate: (viewId: string) => void;
  onPushNotifications?: (items: EpmsNotification[]) => void;
  onDrillToPerspective?: (perspective: CanonicalPerspectiveCode) => void;
  onDrillToUnit?: (unitName: string) => void;
}) {
  const [selectedCycleId, setSelectedCycleId] = useState<string>('cyc-2026');
  const [selectedPeriodId, setSelectedPeriodId] = useState<string>('ALL');
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [exportToast, setExportToast] = useState<string | null>(null);

  const [riskCellModal, setRiskCellModal] = useState<{
    likelihood: number;
    impact: number;
    risks: StrategicRisk[];
  } | null>(null);

  const [selectedSnapshot, setSelectedSnapshot] = useState<ScorecardSnapshot | null>(null);

  const { filters, activeCount: globalFilterCount, resetFilters } = useGlobalFilters();

  const periodsForCycle = useMemo(
    () => FISCAL_PERIODS.filter((p) => p.cycleId === selectedCycleId),
    [selectedCycleId]
  );

  const dataset = useMemo(() => {
    const exactKey = `${selectedCycleId}:${selectedPeriodId}`;
    const cycleDefaultKey = `${selectedCycleId}:ALL`;
    return (
      EXECUTIVE_DATASETS[exactKey] ??
      EXECUTIVE_DATASETS[cycleDefaultKey] ??
      EXECUTIVE_DATASETS['cyc-2026:ALL']
    );
  }, [selectedCycleId, selectedPeriodId]);

  const filteredDepartments = useMemo(
    () =>
      dataset.departments.filter(
        (d) =>
          matchesBusinessUnit(filters, d.department, d.unitCode) &&
          unitMatchesGlobalRiskFilter(filters, d.department, d.avgScore)
      ),
    [dataset.departments, filters]
  );

  const filteredRisks = useMemo(
    () =>
      STRATEGIC_RISKS.filter(
        (r) =>
          matchesBusinessUnit(filters, r.ownerUnit) &&
          matchesRiskSeverity(filters, r.severity)
      ),
    [filters]
  );

  const filteredOverdue = useMemo(
    () =>
      OVERDUE_DELIVERABLES.filter(
        (od) =>
          matchesBusinessUnit(filters, od.unit) &&
          matchesDateRange(filters, od.dueDate)
      ),
    [filters]
  );

  const filteredSnapshots = useMemo(
    () =>
      SCORECARD_SNAPSHOTS.filter(
        (s) =>
          matchesBusinessUnit(filters, s.subjectName, s.subjectCode) &&
          matchesDateRange(filters, s.finalizedAt) &&
          unitMatchesGlobalRiskFilter(filters, s.subjectName, s.finalScore)
      ),
    [filters]
  );

  const activeCycle =
    PLANNING_CYCLES.find((c) => c.id === selectedCycleId) ?? PLANNING_CYCLES[0];

  function handleCycleChange(nextCycleId: string) {
    setSelectedCycleId(nextCycleId);
    setSelectedPeriodId('ALL');
  }

  function handleRefresh() {
    setIsRefreshing(true);
    setTimeout(() => setIsRefreshing(false), 380);
  }

  const totalSubmissions =
    dataset.approvals.approved +
    dataset.approvals.pending +
    dataset.approvals.returned +
    dataset.approvals.rejected;

  const activePeriodLabel =
    selectedPeriodId === 'ALL'
      ? 'All Periods in Cycle'
      : periodsForCycle.find((p) => p.id === selectedPeriodId)?.label ?? selectedPeriodId;

  return (
    <div className="space-y-5">
      <ToastBanner
        message={exportToast}
        tone="success"
        onDismiss={() => setExportToast(null)}
      />
      {globalFilterCount > 0 && (
        <div className="rounded-lg border border-emerald-200 dark:border-emerald-800/70 bg-emerald-50/70 dark:bg-emerald-950/30 px-3.5 py-2 flex flex-wrap items-center justify-between gap-2 text-xs text-emerald-900 dark:text-emerald-200">
          <span>
            <strong>Global Filters Active ({globalFilterCount}):</strong> Showing{' '}
            <strong>{filteredDepartments.length}</strong> unit scorecards ·{' '}
            <strong>{filteredRisks.length}</strong> strategic risks ·{' '}
            <strong>{filteredOverdue.length}</strong> overdue items ·{' '}
            <strong>{filteredSnapshots.length}</strong> snapshots
          </span>
          <button
            type="button"
            onClick={resetFilters}
            className="font-semibold underline hover:text-emerald-700 dark:hover:text-emerald-100 cursor-pointer"
          >
            Clear Filters
          </button>
        </div>
      )}
      {/* Page Title & Cycle Filter Toolbar */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-xl sm:text-[22px] font-bold text-slate-900 dark:text-slate-100 tracking-tight font-display">
            Executive Dashboard
          </h1>
          <p className="text-xs sm:text-[13px] text-slate-500 dark:text-slate-400 mt-0.5 max-w-3xl">
            Track strategic performance, perspective scores, unit execution, and governance risk.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2 no-print">
          <select
            aria-label="Select planning cycle"
            value={selectedCycleId}
            onChange={(e) => handleCycleChange(e.target.value)}
            className="px-3 py-1.5 text-xs font-medium bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-slate-700 rounded-lg text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
          >
            {PLANNING_CYCLES.map((c) => (
              <option key={c.id} value={c.id}>
                {c.label}
              </option>
            ))}
          </select>

          <select
            aria-label="Select fiscal period"
            value={selectedPeriodId}
            onChange={(e) => setSelectedPeriodId(e.target.value)}
            className="px-3 py-1.5 text-xs font-medium bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-slate-700 rounded-lg text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
          >
            <option value="ALL">All Periods in Cycle</option>
            {periodsForCycle.map((p) => (
              <option key={p.id} value={p.id}>
                {p.code} — {p.label}
              </option>
            ))}
          </select>

          <button
            type="button"
            onClick={handleRefresh}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-slate-700 rounded-lg text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap shrink-0"
          >
            <RefreshCw className={`w-3.5 h-3.5 ${isRefreshing ? 'animate-spin' : ''}`} />
            <span>Refresh</span>
          </button>

          <DevExpressExportToolbar
            defaultScope="full"
            cycle={activeCycle}
            periodLabel={activePeriodLabel}
            dataset={dataset}
            onExported={(msg) => setExportToast(msg)}
          />
        </div>
      </div>

      {/* Mint-Emerald Executive Hero Banner matching reference aesthetic */}
      <section className="relative overflow-hidden rounded-xl border border-[#cdebd9] dark:border-emerald-900/60 bg-gradient-to-r from-[#effbf4] via-[#e5f7ed] to-[#d4f2e2] dark:from-[#0f241c] dark:via-[#102920] dark:to-[#0f2e23] px-5 sm:px-7 py-5">
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-6">
          {/* Left Hero Copy & Quick Shortcuts */}
          <div className="space-y-3.5 max-w-xl">
            <div className="inline-flex items-center gap-1.5 text-xs font-medium text-[#15803d] dark:text-emerald-300">
              <Building2 className="w-3.5 h-3.5" aria-hidden="true" />
              <span>Strategic Balanced Scorecard · {activeCycle.code}</span>
            </div>

            <h2 className="text-2xl sm:text-[28px] font-extrabold tracking-tight font-display leading-tight">
              <span className="text-[#16a34a] dark:text-emerald-400">Executive </span>
              <span className="text-slate-900 dark:text-white">Dashboard</span>
            </h2>

            <div className="flex flex-wrap items-center gap-2.5 pt-0.5">
              <button
                type="button"
                onClick={() => onNavigate('planning-designer')}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-white dark:bg-[#131b24] border border-[#dce8e1] dark:border-slate-700 text-xs font-medium text-slate-800 dark:text-slate-100 hover:border-[#16a34a] transition-colors cursor-pointer whitespace-nowrap"
              >
                <Workflow className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Plan Designer</span>
              </button>
              <button
                type="button"
                onClick={() => onNavigate('scoring-unit')}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-white dark:bg-[#131b24] border border-[#dce8e1] dark:border-slate-700 text-xs font-medium text-slate-800 dark:text-slate-100 hover:border-[#16a34a] transition-colors cursor-pointer whitespace-nowrap"
              >
                <Target className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Unit Scorecards</span>
              </button>
              <button
                type="button"
                onClick={() => onNavigate('growth-strategy-map')}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-white dark:bg-[#131b24] border border-[#dce8e1] dark:border-slate-700 text-xs font-medium text-slate-800 dark:text-slate-100 hover:border-[#16a34a] transition-colors cursor-pointer whitespace-nowrap"
              >
                <GitBranch className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Strategy Map</span>
              </button>
              <button
                type="button"
                onClick={() => onNavigate('reports-centre')}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-white dark:bg-[#131b24] border border-[#dce8e1] dark:border-slate-700 text-xs font-medium text-slate-800 dark:text-slate-100 hover:border-[#16a34a] transition-colors cursor-pointer whitespace-nowrap"
              >
                <FileBarChart2 className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Reports</span>
              </button>
            </div>
          </div>

          {/* Right Summary Score Card + Crisp Vector Scorecard Graphic */}
          <div className="flex items-center gap-5 self-start lg:self-center">
            <div className="bg-white/95 dark:bg-[#131b24]/95 border border-[#d7ece0] dark:border-emerald-900/60 rounded-xl px-4 py-3.5 min-w-[185px] shadow-xs">
              <div className="flex items-center justify-between gap-3 text-[11.5px] text-slate-500 dark:text-slate-400">
                <span>Net Cycle Score</span>
                <span className="inline-flex items-center gap-1 font-semibold text-[#16a34a] dark:text-emerald-400">
                  <TrendingUp className="w-3 h-3" />
                  Positive
                </span>
              </div>
              <div className="mt-1.5 text-2xl font-extrabold text-[#15803d] dark:text-emerald-300 tabular-nums font-display">
                {dataset.overallScore.toFixed(2)}%
              </div>
            </div>

            {/* Clean Crisp Vector Illustration matching reference right side */}
            <svg
              viewBox="0 0 160 112"
              className="hidden sm:block w-36 h-24 shrink-0"
              aria-hidden="true"
            >
              <rect x="34" y="14" width="66" height="86" rx="8" fill="#ffffff" stroke="#cbd5e1" strokeWidth="1.5" />
              <rect x="53" y="8" width="28" height="10" rx="4" fill="#334155" />
              <circle cx="52" cy="40" r="10" fill="#dcfce7" stroke="#16a34a" strokeWidth="2.5" />
              <path d="M52 30 A10 10 0 0 1 62 40 L52 40 Z" fill="#16a34a" />
              <rect x="68" y="34" width="24" height="4" rx="2" fill="#94a3b8" />
              <rect x="68" y="42" width="18" height="4" rx="2" fill="#cbd5e1" />
              <rect x="44" y="58" width="46" height="4" rx="2" fill="#e2e8f0" />
              <rect x="44" y="66" width="38" height="4" rx="2" fill="#e2e8f0" />
              <rect x="44" y="74" width="42" height="4" rx="2" fill="#e2e8f0" />
              <rect x="92" y="30" width="46" height="62" rx="7" fill="#1e293b" />
              <rect x="98" y="36" width="34" height="14" rx="3" fill="#ecfdf5" />
              <text x="115" y="46" textAnchor="middle" fill="#15803d" fontSize="8" fontWeight="700" fontFamily="monospace">
                {dataset.overallScore.toFixed(1)}%
              </text>
              <rect x="99" y="56" width="8" height="7" rx="1.5" fill="#475569" />
              <rect x="111" y="56" width="8" height="7" rx="1.5" fill="#475569" />
              <rect x="123" y="56" width="8" height="7" rx="1.5" fill="#16a34a" />
              <rect x="99" y="67" width="8" height="7" rx="1.5" fill="#475569" />
              <rect x="111" y="67" width="8" height="7" rx="1.5" fill="#475569" />
              <rect x="123" y="67" width="8" height="7" rx="1.5" fill="#16a34a" />
              <rect x="99" y="78" width="20" height="7" rx="1.5" fill="#475569" />
              <rect x="123" y="78" width="8" height="7" rx="1.5" fill="#f59e0b" />
              <rect x="122" y="10" width="32" height="18" rx="5" fill="#ffffff" stroke="#cdebd9" strokeWidth="1" />
              <text x="138" y="21" textAnchor="middle" fill="#16a34a" fontSize="7.5" fontWeight="700" fontFamily="monospace">
                +{dataset.scoreDelta.toFixed(1)}%
              </text>
            </svg>
          </div>
        </div>
      </section>

      {/* 6-Card Pastel KPI Strip matching attached image */}
      <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-6 gap-3.5">
        <AnimatedKpiCard
          label="Overall Score"
          value={dataset.overallScore}
          decimals={2}
          suffix="%"
          deltaText={`+${dataset.scoreDelta.toFixed(1)} pts vs prior cycle`}
          accent="mint"
          icon={<TrendingUp className="w-4 h-4" />}
          delayIndex={0}
        />
        <AnimatedKpiCard
          label="Critical Lags"
          value={dataset.unachievedCount}
          decimals={0}
          suffix=""
          deltaText={`${OVERDUE_DELIVERABLES.length} overdue items`}
          accent="rose"
          icon={<TrendingDown className="w-4 h-4" />}
          delayIndex={1}
        />
        <AnimatedKpiCard
          label="Execution Rate"
          value={dataset.planExecutionPct}
          decimals={1}
          suffix="%"
          deltaText={`${activeCycle.status} weighted roll-up`}
          accent="aqua"
          icon={<ArrowDownCircle className="w-4 h-4" />}
          delayIndex={2}
        />
        <AnimatedKpiCard
          label="Pending Sign-Offs"
          value={dataset.approvals.pending}
          decimals={0}
          suffix=""
          deltaText={`Out of ${totalSubmissions} submissions`}
          accent="amber"
          icon={<ArrowUpCircle className="w-4 h-4" />}
          delayIndex={3}
        />
        <AnimatedKpiCard
          label="Active Objectives"
          value={dataset.totalObjectives}
          decimals={0}
          suffix=""
          deltaText="Across 4 BSC perspectives"
          accent="sky"
          icon={<Target className="w-4 h-4" />}
          delayIndex={4}
        />
        <AnimatedKpiCard
          label="KPIs Achieved"
          value={dataset.achievedCount}
          decimals={0}
          suffix=""
          secondaryValue={`/ ${dataset.totalKpis}`}
          deltaText={`${dataset.partialCount} partial achievement`}
          accent="lavender"
          icon={<Layers className="w-4 h-4" />}
          delayIndex={5}
        />
      </div>

      {/* Full-Width Primary Spline Chart matching reference "Monthly Customer Payments" card */}
      <section className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-5">
        <div className="flex flex-wrap items-center justify-between gap-3 mb-4">
          <div className="flex items-center gap-3">
            <div className="w-9 h-9 rounded-lg bg-[#ecfdf5] dark:bg-emerald-950/50 text-[#16a34a] dark:text-emerald-400 flex items-center justify-center shrink-0">
              <TrendingUp className="w-4 h-4" />
            </div>
            <div>
              <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
                Quarterly Strategic Achievement Trend
              </h3>
              <p className="text-xs text-slate-500 dark:text-slate-400">
                Six-quarter enterprise progression against policy target threshold
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2 no-print">
            <span className="px-2.5 py-1 rounded-md bg-[#ecfdf5] dark:bg-emerald-950/50 text-[#15803d] dark:text-emerald-300 text-xs font-medium">
              Trajectory
            </span>
            <select
              aria-label="Filter trend by planning cycle"
              value={selectedCycleId}
              onChange={(e) => handleCycleChange(e.target.value)}
              className="px-2.5 py-1 text-xs font-medium bg-white dark:bg-[#0d141c] border border-[#eaeef2] dark:border-slate-700 rounded-lg text-slate-700 dark:text-slate-200 focus:outline-none focus:border-[#16a34a]"
            >
              {PLANNING_CYCLES.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.code}
                </option>
              ))}
            </select>
          </div>
        </div>

        <StrategicTrendChart
          points={dataset.quarterlyTrend}
          strokeColor="#38a169"
          seriesLabel="Quarterly Achievement %"
          wide
        />
      </section>

      {/* Interactive Recharts Multi-Perspective Historical Trend Across Quarters */}
      <PerspectiveTrendRechart
        data={dataset.perspectiveQuarterlyHistory}
        cycleCode={activeCycle.code}
      />

      {/* Gauges Row: Overall Mean Gauge + Distribution Bands + Perspective Linear Gauges */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        <Panel
          title="Overall Achievement & KPI Band Distribution"
          subtitle="Weighted snapshot mean on 0–120% cap scale alongside KPI tier spread"
          className="lg:col-span-5"
        >
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 items-center">
            <RadialScoreGauge
              value={dataset.snapshotMeanScore}
              title="Snapshot Mean Score"
              max={120}
            />
            <div className="space-y-3">
              <div className="text-xs font-semibold text-slate-700 dark:text-slate-200">
                KPI Performance Bands ({dataset.totalKpis} total)
              </div>
              {dataset.distribution.map((band) => {
                const pct = Math.round((band.count / Math.max(1, dataset.totalKpis)) * 100);
                return (
                  <div key={band.band} className="space-y-1">
                    <div className="flex justify-between text-[11.5px]">
                      <span className="text-slate-600 dark:text-slate-300">{band.band}</span>
                      <span className="font-mono font-semibold text-slate-900 dark:text-slate-100 tabular-nums">
                        {band.count} ({pct}%)
                      </span>
                    </div>
                    <div className="h-2 rounded bg-slate-100 dark:bg-slate-800 overflow-hidden">
                      <div
                        className="h-full rounded transition-all duration-500"
                        style={{ width: `${pct}%`, backgroundColor: band.color }}
                      />
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        </Panel>

        <Panel
          title="Balanced Scorecard Perspective Gauges"
          subtitle="Vertical tick marks policy target threshold per perspective"
          action={
            <button
              type="button"
              onClick={() => onNavigate('planning-perspectives')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Manage Perspectives →
            </button>
          }
          className="lg:col-span-7"
        >
          <LinearPerspectiveGauges perspectives={dataset.perspectives} />
          {onDrillToPerspective && (
            <div className="mt-3 pt-3 border-t border-slate-100 dark:border-slate-800 flex flex-wrap items-center gap-2">
              <span className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">
                Drill into Perspective:
              </span>
              {dataset.perspectives.map((p) => {
                const code = normalizePerspective(p.name) ?? 'FINANCIAL';
                return (
                  <button
                    key={p.name}
                    type="button"
                    onClick={() => onDrillToPerspective(code)}
                    className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] hover:border-[#16a34a] text-[11px] font-semibold text-slate-700 dark:text-slate-200 transition-colors cursor-pointer"
                  >
                    <span>{p.name.split(' ')[0]}</span>
                    <span className="font-mono text-[#16a34a] dark:text-emerald-400">{p.avgScore.toFixed(1)}%</span>
                    <span>→</span>
                  </button>
                );
              })}
            </div>
          )}
        </Panel>
      </div>

      {/* Comparison Charts: Perspective Weighted + Organizational Units */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <Panel
          title="Perspective Weighted Achievement"
          subtitle="Average normalized achievement across the 4 BSC perspectives"
        >
          <ComparisonBarChart
            barColor="#16a34a"
            data={dataset.perspectives.map((p) => ({
              label: p.name.split(' ')[0],
              value: p.avgScore,
              meta: `${p.weightPct}% weight`,
            }))}
          />
        </Panel>

        <Panel
          title="Organizational Unit & Hub Comparison"
          subtitle="Headquarters directorates and regional hubs normalized final score"
          action={
            <button
              type="button"
              onClick={() => onNavigate('scoring-unit')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Unit Scorecards →
            </button>
          }
        >
          <ComparisonBarChart
            barColor="#2563eb"
            data={filteredDepartments.map((d) => ({
              label: d.unitCode,
              value: d.avgScore,
              meta: `${d.kpisAchieved}/${d.kpisTotal} KPIs`,
            }))}
          />
          {filteredDepartments.length === 0 && (
            <p className="text-xs text-slate-500 dark:text-slate-400 text-center py-2">
              No business units match the active global filter criteria.
            </p>
          )}
          {onDrillToUnit && filteredDepartments.length > 0 && (
            <div className="mt-3 pt-3 border-t border-slate-100 dark:border-slate-800 flex flex-wrap items-center gap-1.5">
              <span className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">
                Drill to Hub:
              </span>
              {filteredDepartments.slice(0, 5).map((d) => (
                <button
                  key={d.unitCode}
                  type="button"
                  onClick={() => onDrillToUnit(d.department)}
                  className="px-2 py-0.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] hover:border-sky-500 text-[11px] font-semibold text-slate-700 dark:text-slate-200 transition-colors cursor-pointer"
                >
                  {d.unitCode} →
                </button>
              ))}
            </div>
          )}
        </Panel>
      </div>

      {/* DevExpress-Inspired Executive KPI Matrix with Color-Coded Score Thresholds */}
      <ExecutiveKpiMatrix
        cycleCode={activeCycle.code}
        title="Executive KPI Matrix"
        subtitle={`Enterprise KPI scorecard across ${activeCycle.code} with inline QoQ sparklines, tolerance alerts & email escalation`}
        onPushNotifications={onPushNotifications}
      />

      {/* Multi-Year Trajectory + Approval Governance + Risk Matrix */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        <Panel
          title="Multi-Year Performance Trajectory"
          subtitle="Five-year Ethiopian Fiscal Year (EFY) longitudinal performance arc"
          className="lg:col-span-4"
        >
          <StrategicTrendChart
            points={dataset.annualTrend}
            strokeColor="#0d9488"
            areaFill
            seriesLabel="Annual Cycle Score %"
          />
        </Panel>

        <Panel
          title="Strategic Risk Exposure Matrix (5 × 5)"
          subtitle="Click any cell to drill down into mitigating plans"
          action={
            <button
              type="button"
              onClick={() => onNavigate('governance-risks')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Risk Register →
            </button>
          }
          className="lg:col-span-4"
        >
          <RiskMatrixGrid
            risks={filteredRisks}
            onSelectCell={(likelihood, impact, matching) =>
              setRiskCellModal({ likelihood, impact, risks: matching })
            }
          />
        </Panel>

        <Panel
          title="Approval & Governance Workflow Mix"
          subtitle="Current cycle KPI submission sign-off distribution"
          action={
            <button
              type="button"
              onClick={() => onNavigate('workflow-inbox')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Approvals Inbox →
            </button>
          }
          className="lg:col-span-4"
        >
          <ApprovalDonutChart approvals={dataset.approvals} />
          <div className="mt-4 pt-3 border-t border-slate-100 dark:border-slate-800 space-y-1.5">
            <div className="text-xs font-semibold text-slate-800 dark:text-slate-100">
              Automated Executive Insights
            </div>
            <ul className="space-y-1 text-xs text-slate-600 dark:text-slate-300 list-disc pl-4">
              {dataset.insights.map((line, i) => (
                <li key={i} className="leading-relaxed">
                  {line}
                </li>
              ))}
            </ul>
          </div>
        </Panel>
      </div>

      {/* Top Strategic Risks & Overdue Activities */}
      <div className="grid grid-cols-1 xl:grid-cols-2 gap-4">
        <Panel
          title="Top Strategic Risks"
          subtitle="Sorted by inherent L×I exposure score"
          action={
            <button
              type="button"
              onClick={() => onNavigate('governance-risks')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Manage All →
            </button>
          }
        >
          <DataTable<StrategicRisk>
            rows={filteredRisks}
            searchPlaceholder="Search risks…"
            exportFilename="EPMS_Top_Strategic_Risks"
            columns={[
              { key: 'code', label: 'Code', width: '90px' },
              { key: 'title', label: 'Risk Description' },
              {
                key: 'exposureScore',
                label: 'Exposure',
                align: 'right',
                render: (r) => (
                  <span className="font-mono font-bold text-xs tabular-nums">
                    {r.exposureScore}
                  </span>
                ),
              },
              {
                key: 'severity',
                label: 'Severity',
                render: (r) => <StatusText status={r.severity} />,
              },
            ]}
          />
        </Panel>

        <Panel
          title="Overdue Deliverables & SLA Watch"
          subtitle="Action plans, actuals, and evidence past target cutoff"
          action={
            <button
              type="button"
              onClick={() => onNavigate('execution-tasks')}
              className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
            >
              Tasks Board →
            </button>
          }
        >
          <DataTable
            rows={filteredOverdue}
            searchPlaceholder="Search deliverables…"
            exportFilename="EPMS_Overdue_Deliverables"
            columns={[
              { key: 'kind', label: 'Type', width: '105px' },
              { key: 'title', label: 'Deliverable' },
              { key: 'owner', label: 'Owner' },
              {
                key: 'daysOverdue',
                label: 'Days Late',
                align: 'right',
                render: (r) => (
                  <span className="font-mono font-semibold text-red-700 dark:text-red-400 tabular-nums">
                    +{r.daysOverdue}d
                  </span>
                ),
              },
            ]}
          />
        </Panel>
      </div>

      {/* Scorecard Snapshots Register */}
      <Panel
        title="Scorecard Snapshots Register"
        subtitle="Click any snapshot row to inspect immutable SHA-256 verification and completeness"
        action={
          <button
            type="button"
            onClick={() => onNavigate('scoring-snapshots')}
            className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
          >
            Snapshots &amp; Finalization →
          </button>
        }
      >
        <DataTable<ScorecardSnapshot>
          rows={filteredSnapshots}
          searchPlaceholder="Search unit, employee, or period…"
          exportFilename="Executive_Scorecard_Snapshots"
          onRowClick={(row) => setSelectedSnapshot(row)}
          columns={[
            {
              key: 'subjectType',
              label: 'Scope',
              render: (s) => <StatusText status={s.subjectType} />,
            },
            { key: 'subjectCode', label: 'Code', width: '110px' },
            { key: 'subjectName', label: 'Subject' },
            { key: 'periodLabel', label: 'Period' },
            {
              key: 'finalScore',
              label: 'Score %',
              align: 'right',
              render: (s) => <ScoreValue value={s.finalScore} />,
            },
            {
              key: 'rating',
              label: 'Rating',
              align: 'right',
              render: (s) => (
                <span className="font-mono text-xs tabular-nums">{s.rating.toFixed(1)} / 5</span>
              ),
            },
            {
              key: 'completenessPct',
              label: 'Completeness',
              align: 'right',
              render: (s) => (
                <span className="font-mono text-xs tabular-nums">{s.completenessPct}%</span>
              ),
            },
            { key: 'finalizedAt', label: 'Finalized At' },
          ]}
        />
      </Panel>

      {/* Risk Cell Drilldown Modal */}
      <ModalDialog
        open={!!riskCellModal}
        title={
          riskCellModal
            ? `Risk Cell L${riskCellModal.likelihood} × I${riskCellModal.impact} (Score ${
                riskCellModal.likelihood * riskCellModal.impact
              })`
            : ''
        }
        subtitle="Risk exposure drill-down with active mitigation ownership"
        onClose={() => setRiskCellModal(null)}
      >
        {riskCellModal &&
          (riskCellModal.risks.length === 0 ? (
            <p className="text-xs text-slate-500 dark:text-slate-400 py-4">
              No active strategic risks currently sit at Likelihood {riskCellModal.likelihood} ×
              Impact {riskCellModal.impact}.
            </p>
          ) : (
            <div className="space-y-3">
              {riskCellModal.risks.map((r) => (
                <div
                  key={r.id}
                  className="p-3.5 rounded-lg border border-slate-200 dark:border-slate-800 space-y-1.5"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-mono text-xs font-bold text-[#16a34a] dark:text-emerald-400">
                      {r.code} · {r.ownerUnit}
                    </span>
                    <StatusText status={r.severity} />
                  </div>
                  <div className="text-sm font-semibold text-slate-900 dark:text-slate-100">
                    {r.title}
                  </div>
                  <p className="text-xs text-slate-600 dark:text-slate-300 leading-relaxed">
                    Mitigation: {r.mitigationPlan}
                  </p>
                </div>
              ))}
            </div>
          ))}
      </ModalDialog>

      {/* Inline Side Drawer for Snapshot Variance & Audit Trail */}
      <KpiApprovalDrawer
        open={!!selectedSnapshot}
        onClose={() => setSelectedSnapshot(null)}
        item={
          selectedSnapshot
            ? {
                id: `snap:${selectedSnapshot.id}`,
                code: selectedSnapshot.subjectCode,
                title: `Snapshot v${selectedSnapshot.version} — ${selectedSnapshot.subjectName}`,
                kicker: 'Executive Snapshot Variance & Audit Trail',
                subtitle: `${selectedSnapshot.subjectType} · ${selectedSnapshot.periodLabel}`,
                unit: selectedSnapshot.subjectName,
                periodLabel: selectedSnapshot.periodLabel,
                status: 'FINALIZED',
                target: 85,
                actual: selectedSnapshot.finalScore,
                scorePct: selectedSnapshot.finalScore,
                unitMeasure: '%',
                direction: 'HIGHER_BETTER',
                varianceNote: `Completeness ${selectedSnapshot.completenessPct}% verified · Rating ${selectedSnapshot.rating.toFixed(1)} / 5.0 · Ledger SHA-256 prefix ${selectedSnapshot.sha256Prefix}…9f2a.`,
              }
            : null
        }
        onDecision={(decision, payload) => {
          if (!selectedSnapshot) return;
          setExportToast(
            `${decision === 'NOTE' ? 'Saved variance note on' : decision === 'APPROVE' ? 'Confirmed sign-off for' : decision === 'RETURN' ? 'Returned' : 'Rejected'} ${selectedSnapshot.subjectCode}: ${payload.comment}`
          );
        }}
      />
    </div>
  );
}
