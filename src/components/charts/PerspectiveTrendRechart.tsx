import React, { useEffect, useMemo, useState } from 'react';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  ComposedChart,
  Line,
  LineChart,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  BarChart3,
  CalendarRange,
  FileText,
  GitCompareArrows,
  LineChart as LineChartIcon,
  MessageSquarePlus,
  Trash2,
  TrendingUp,
} from 'lucide-react';
import type { PerspectiveQuarterPoint } from '../../types/epms';
import type { CanonicalPerspectiveCode } from '../../utils/perspectiveValidation';
import {
  exportPerspectiveTrendPdf,
  type PerspectiveQuarterComment,
} from '../../utils/executiveExport';

interface PerspectiveSeriesMeta {
  key: keyof Pick<
    PerspectiveQuarterPoint,
    'customer' | 'financial' | 'internalProcess' | 'learningGrowth'
  >;
  canonicalCode: CanonicalPerspectiveCode;
  label: string;
  shortLabel: string;
  color: string;
  weight: string;
}

const PERSPECTIVE_SERIES: PerspectiveSeriesMeta[] = [
  {
    key: 'financial',
    canonicalCode: 'FINANCIAL',
    label: 'Financial',
    shortLabel: 'Financial',
    color: '#16a34a',
    weight: '20%',
  },
  {
    key: 'customer',
    canonicalCode: 'CUSTOMER',
    label: 'Customer',
    shortLabel: 'Customer',
    color: '#0284c7',
    weight: '30%',
  },
  {
    key: 'internalProcess',
    canonicalCode: 'INTERNAL_PROCESS',
    label: 'Internal Business Processes',
    shortLabel: 'Internal Processes',
    color: '#7c3aed',
    weight: '35%',
  },
  {
    key: 'learningGrowth',
    canonicalCode: 'LEARNING_GROWTH',
    label: 'Learning and Growth',
    shortLabel: 'Learning & Growth',
    color: '#d97706',
    weight: '15%',
  },
];

const COMMENTARY_STORAGE_KEY = 'epms.perspectiveQuarterCommentary.v1';

const DEFAULT_COMMENTARY: PerspectiveQuarterComment[] = [
  {
    id: 'qc-1',
    quarter: 'Q2 FY26',
    perspective: 'Customer',
    author: 'Yitamen Ayele',
    note: 'Customer perspective hit 91.6% (+5.6 pts vs target) driven by 96.4% essential medicines availability across central corridors.',
    correctiveAction: 'Scale automated safety stock replenishment to Mekelle and Hawassa hubs.',
    createdAt: '2026-12-14',
  },
  {
    id: 'qc-2',
    quarter: 'Q1 FY25',
    perspective: 'Internal Business Processes',
    author: 'Selamawit Tadesse',
    note: 'Internal processes started 6.2 pts below target due to international tender bid cycle delays.',
    correctiveAction: 'Implemented digital framework tendering and SLA escalation tracking.',
    createdAt: '2025-10-18',
  },
];

const MULTI_YEAR_BASELINE: Array<{
  canonicalCode: CanonicalPerspectiveCode;
  perspective: string;
  y2016: number;
  y2017: number;
  y2018: number;
}> = [
  { canonicalCode: 'FINANCIAL', perspective: 'Financial', y2016: 76.2, y2017: 81.8, y2018: 85.4 },
  { canonicalCode: 'CUSTOMER', perspective: 'Customer', y2016: 80.5, y2017: 86.1, y2018: 91.6 },
  { canonicalCode: 'INTERNAL_PROCESS', perspective: 'Internal Business Processes', y2016: 74.1, y2017: 80.8, y2018: 87.2 },
  { canonicalCode: 'LEARNING_GROWTH', perspective: 'Learning and Growth', y2016: 71.9, y2017: 77.6, y2018: 82.8 },
];

type ChartMode = 'line' | 'area' | 'bar' | 'variance' | 'yoy';
type PeriodWindow = 'ALL' | 'LAST_4' | 'FY26';

interface TooltipEntry {
  dataKey?: string;
  name?: string;
  value?: number;
  color?: string;
  payload?: PerspectiveQuarterPoint & { varianceDelta?: number; focusScore?: number };
}

function PerspectiveTooltip({
  active,
  payload,
  label,
  varianceMode = false,
  commentCount = 0,
}: {
  active?: boolean;
  payload?: TooltipEntry[];
  label?: string;
  varianceMode?: boolean;
  commentCount?: number;
}) {
  if (!active || !payload || payload.length === 0) return null;
  const point = payload[0]?.payload;
  return (
    <div className="rounded-lg border border-slate-200 dark:border-slate-700 bg-white/95 dark:bg-[#0f1722]/95 px-3.5 py-2.5 shadow-lg text-xs min-w-[235px]">
      <div className="flex items-center justify-between gap-4 pb-1.5 mb-1.5 border-b border-slate-100 dark:border-slate-800">
        <span className="font-bold text-slate-900 dark:text-slate-100">{label}</span>
        {point && typeof point.target === 'number' && (
          <span className="font-mono text-[11px] text-slate-500 dark:text-slate-400 tabular-nums">
            Target {point.target}% · Comp {point.composite.toFixed(1)}%
          </span>
        )}
      </div>
      <div className="space-y-1">
        {payload.map((entry) => {
          const val = Number(entry.value ?? 0);
          if (varianceMode && entry.dataKey === 'varianceDelta') {
            return (
              <div key={entry.dataKey} className="flex items-center justify-between gap-3">
                <span className="flex items-center gap-1.5 text-slate-700 dark:text-slate-200">
                  <span
                    className="w-2 h-2 rounded-full shrink-0"
                    style={{ backgroundColor: val >= 0 ? '#16a34a' : '#dc2626' }}
                  />
                  <span>Variance vs Target</span>
                </span>
                <span
                  className={`font-mono font-semibold tabular-nums ${
                    val >= 0 ? 'text-emerald-600 dark:text-emerald-400' : 'text-red-600 dark:text-red-400'
                  }`}
                >
                  {val >= 0 ? '+' : ''}
                  {val.toFixed(1)} pts
                </span>
              </div>
            );
          }
          const diff = point && typeof point.target === 'number' ? val - point.target : null;
          return (
            <div key={entry.dataKey} className="flex items-center justify-between gap-3">
              <span className="flex items-center gap-1.5 text-slate-700 dark:text-slate-200">
                <span
                  className="w-2 h-2 rounded-full shrink-0"
                  style={{ backgroundColor: entry.color }}
                />
                <span>{entry.name}</span>
              </span>
              <span className="font-mono font-semibold text-slate-900 dark:text-white tabular-nums">
                {val.toFixed(1)}%{' '}
                {diff !== null && entry.dataKey !== 'target' && (
                  <span
                    className={`text-[10.5px] ${
                      diff >= 0
                        ? 'text-emerald-600 dark:text-emerald-400'
                        : 'text-amber-600 dark:text-amber-400'
                    }`}
                  >
                    ({diff >= 0 ? '+' : ''}
                    {diff.toFixed(1)})
                  </span>
                )}
              </span>
            </div>
          );
        })}
      </div>
      {commentCount > 0 && (
        <div className="mt-1.5 pt-1 border-t border-slate-100 dark:border-slate-800 text-[10.5px] font-medium text-sky-700 dark:text-sky-400">
          {commentCount} variance note(s) — click quarter below to inspect
        </div>
      )}
    </div>
  );
}

export function PerspectiveTrendRechart({
  data,
  cycleCode,
  selectedPerspective,
  onSelectPerspective,
  title = 'Balanced Scorecard Perspectives — Historical Performance Trend',
}: {
  data: PerspectiveQuarterPoint[];
  cycleCode: string;
  selectedPerspective?: 'ALL' | CanonicalPerspectiveCode;
  onSelectPerspective?: (perspective: 'ALL' | CanonicalPerspectiveCode) => void;
  title?: string;
}) {
  const [chartMode, setChartMode] = useState<ChartMode>('line');
  const [periodWindow, setPeriodWindow] = useState<PeriodWindow>('ALL');
  const [showTarget, setShowTarget] = useState<boolean>(true);
  const [internalVisibleKeys, setInternalVisibleKeys] = useState<Set<string>>(
    () => new Set(PERSPECTIVE_SERIES.map((s) => s.key))
  );
  const [comments, setComments] = useState<PerspectiveQuarterComment[]>(() => {
    try {
      const saved = localStorage.getItem(COMMENTARY_STORAGE_KEY);
      if (saved) return JSON.parse(saved) as PerspectiveQuarterComment[];
    } catch {
      // fallback to defaults
    }
    return DEFAULT_COMMENTARY;
  });
  const [activeQuarter, setActiveQuarter] = useState<string>(
    () => data[data.length - 1]?.quarter ?? 'Q2 FY26'
  );
  const [showCommentary, setShowCommentary] = useState<boolean>(true);
  const [draftNote, setDraftNote] = useState('');
  const [draftAction, setDraftAction] = useState('');
  const [exportMsg, setExportMsg] = useState<string | null>(null);

  useEffect(() => {
    try {
      localStorage.setItem(COMMENTARY_STORAGE_KEY, JSON.stringify(comments));
    } catch {
      // ignore storage quota errors
    }
  }, [comments]);

  const isControlled = selectedPerspective !== undefined;

  const filteredData = useMemo(() => {
    if (periodWindow === 'LAST_4') return data.slice(-4);
    if (periodWindow === 'FY26') {
      const fy26 = data.filter((d) => d.quarter.includes('26'));
      return fy26.length > 0 ? fy26 : data.slice(-2);
    }
    return data;
  }, [data, periodWindow]);

  const activeSeries = useMemo(() => {
    if (isControlled && selectedPerspective && selectedPerspective !== 'ALL') {
      return PERSPECTIVE_SERIES.filter((s) => s.canonicalCode === selectedPerspective);
    }
    if (isControlled && selectedPerspective === 'ALL') {
      return PERSPECTIVE_SERIES;
    }
    return PERSPECTIVE_SERIES.filter((s) => internalVisibleKeys.has(s.key));
  }, [internalVisibleKeys, isControlled, selectedPerspective]);

  const focusMeta = useMemo(() => {
    if (activeSeries.length === 1) return activeSeries[0];
    return null;
  }, [activeSeries]);

  const varianceChartData = useMemo(() => {
    return filteredData.map((pt) => {
      const focusScore = focusMeta ? pt[focusMeta.key] : pt.composite;
      const varianceDelta = Number((focusScore - pt.target).toFixed(1));
      return { ...pt, focusScore, varianceDelta };
    });
  }, [filteredData, focusMeta]);

  const multiYearData = useMemo(() => {
    const latest = data[data.length - 1];
    return MULTI_YEAR_BASELINE.filter((row) =>
      focusMeta ? row.canonicalCode === focusMeta.canonicalCode : true
    ).map((row) => {
      const latestVal = latest
        ? row.canonicalCode === 'FINANCIAL'
          ? latest.financial
          : row.canonicalCode === 'CUSTOMER'
          ? latest.customer
          : row.canonicalCode === 'INTERNAL_PROCESS'
          ? latest.internalProcess
          : latest.learningGrowth
        : row.y2018;
      return {
        ...row,
        y2018: Number(latestVal.toFixed(1)),
        yoyDelta: Number((latestVal - row.y2017).toFixed(1)),
      };
    });
  }, [data, focusMeta]);

  function toggleSeries(meta: PerspectiveSeriesMeta) {
    if (onSelectPerspective) {
      if (selectedPerspective === meta.canonicalCode) {
        onSelectPerspective('ALL');
      } else {
        onSelectPerspective(meta.canonicalCode);
      }
      return;
    }
    setInternalVisibleKeys((prev) => {
      const next = new Set(prev);
      if (next.has(meta.key)) {
        if (next.size === 1) return prev;
        next.delete(meta.key);
      } else {
        next.add(meta.key);
      }
      return next;
    });
  }

  function handleAddComment(e: React.FormEvent) {
    e.preventDefault();
    if (!draftNote.trim()) return;
    const entry: PerspectiveQuarterComment = {
      id: `qc-${Date.now()}`,
      quarter: activeQuarter,
      perspective: focusMeta ? focusMeta.label : 'All Perspectives',
      author: 'Yitamen Ayele',
      note: draftNote.trim(),
      correctiveAction: draftAction.trim() || undefined,
      createdAt: new Date().toISOString().slice(0, 10),
    };
    setComments((prev) => [entry, ...prev]);
    setDraftNote('');
    setDraftAction('');
  }

  function handleExportPdf() {
    const filename = exportPerspectiveTrendPdf({
      cycleCode,
      history: filteredData,
      multiYearRows: MULTI_YEAR_BASELINE.map((r) => ({
        perspective: r.perspective,
        y2016: r.y2016,
        y2017: r.y2017,
        y2018: r.y2018,
        yoyDelta: Number((r.y2018 - r.y2017).toFixed(1)),
      })),
      comments,
      focusLabel: focusMeta ? focusMeta.label : 'All 4 Perspectives',
    });
    setExportMsg(`Exported PDF with embedded trend chart (${filename}).`);
    window.setTimeout(() => setExportMsg(null), 4000);
  }

  const latestPoint = filteredData[filteredData.length - 1];
  const firstPoint = filteredData[0];

  const perspectiveSummary = useMemo(() => {
    return PERSPECTIVE_SERIES.map((meta) => {
      const latest = latestPoint ? latestPoint[meta.key] : 0;
      const start = firstPoint ? firstPoint[meta.key] : 0;
      const change = latest - start;
      const peak = filteredData.reduce((mx, d) => Math.max(mx, d[meta.key]), 0);
      const targetGap = latestPoint ? latest - latestPoint.target : 0;
      return { ...meta, latest, change, peak, targetGap };
    });
  }, [filteredData, latestPoint, firstPoint]);

  const activeQuarterComments = useMemo(
    () => comments.filter((c) => c.quarter === activeQuarter),
    [activeQuarter, comments]
  );

  const commentCountByQuarter = useMemo(() => {
    const m = new Map<string, number>();
    comments.forEach((c) => m.set(c.quarter, (m.get(c.quarter) ?? 0) + 1));
    return m;
  }, [comments]);

  return (
    <section className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-5 space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <div className="w-9 h-9 rounded-lg bg-[#ecfdf5] dark:bg-emerald-950/50 text-[#16a34a] dark:text-emerald-400 flex items-center justify-center shrink-0">
            <TrendingUp className="w-4 h-4" />
          </div>
          <div>
            <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
              {title}
            </h3>
            <p className="text-xs text-slate-500 dark:text-slate-400">
              {chartMode === 'yoy'
                ? 'Multi-year comparison across 2016 EFY, 2017 EFY, and 2018 EFY'
                : focusMeta
                ? `Focused on ${focusMeta.label} (${cycleCode}) · Compare quarterly trend, variance & commentary`
                : `Multi-perspective progression across fiscal quarters (${cycleCode}) · Select any perspective to isolate`}
            </p>
          </div>
        </div>

        {/* Controls: Time Window + Target Line + Chart Mode + Export PDF */}
        <div className="flex flex-wrap items-center gap-2 no-print">
          {chartMode !== 'yoy' && (
            <select
              aria-label="Select historical period window"
              value={periodWindow}
              onChange={(e) => setPeriodWindow(e.target.value as PeriodWindow)}
              className="px-2.5 py-1.5 text-xs font-medium rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0e151e] text-slate-700 dark:text-slate-200 focus:outline-none focus:border-[#16a34a]"
            >
              <option value="ALL">All Quarters ({data.length})</option>
              <option value="LAST_4">Last 4 Quarters</option>
              <option value="FY26">FY 2026 Only</option>
            </select>
          )}

          {chartMode !== 'variance' && chartMode !== 'yoy' && (
            <button
              type="button"
              onClick={() => setShowTarget((v) => !v)}
              className={`px-2.5 py-1.5 text-xs font-medium rounded-lg border transition-colors cursor-pointer whitespace-nowrap ${
                showTarget
                  ? 'border-[#16a34a] bg-[#ecfdf5] dark:bg-emerald-950/40 text-[#15803d] dark:text-emerald-300'
                  : 'border-slate-200 dark:border-slate-700 text-slate-600 dark:text-slate-300'
              }`}
            >
              {showTarget ? 'Target: On' : 'Target: Off'}
            </button>
          )}

          <div className="inline-flex flex-wrap items-center p-0.5 rounded-lg bg-slate-100 dark:bg-slate-800 border border-slate-200 dark:border-slate-700">
            {(
              [
                { id: 'line', label: 'Line', icon: LineChartIcon },
                { id: 'area', label: 'Area', icon: TrendingUp },
                { id: 'bar', label: 'Bar', icon: BarChart3 },
                { id: 'variance', label: 'Variance', icon: GitCompareArrows },
                { id: 'yoy', label: 'Multi-Year', icon: CalendarRange },
              ] as const
            ).map((m) => (
              <button
                key={m.id}
                type="button"
                onClick={() => setChartMode(m.id)}
                className={`inline-flex items-center gap-1 px-2.5 py-1 text-xs font-medium rounded-md transition-colors cursor-pointer whitespace-nowrap ${
                  chartMode === m.id
                    ? 'bg-white dark:bg-[#131b24] text-slate-900 dark:text-slate-100 shadow-xs'
                    : 'text-slate-600 dark:text-slate-300'
                }`}
              >
                <m.icon className="w-3.5 h-3.5" />
                <span>{m.label}</span>
              </button>
            ))}
          </div>

          <button
            type="button"
            onClick={handleExportPdf}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 text-xs font-semibold rounded-lg bg-[#16a34a] hover:bg-[#15803d] text-white cursor-pointer whitespace-nowrap"
          >
            <FileText className="w-3.5 h-3.5" />
            <span>Export Trend PDF</span>
          </button>
        </div>
      </div>

      {exportMsg && (
        <div className="rounded-md border border-emerald-200 dark:border-emerald-800 bg-emerald-50 dark:bg-emerald-950/40 px-3 py-1.5 text-xs font-medium text-emerald-800 dark:text-emerald-200">
          {exportMsg}
        </div>
      )}

      {/* Interactive Perspective Series Filter Buttons */}
      <div className="flex flex-wrap items-center gap-2">
        {onSelectPerspective && (
          <button
            type="button"
            onClick={() => onSelectPerspective('ALL')}
            aria-pressed={selectedPerspective === 'ALL'}
            className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border text-xs transition-all cursor-pointer whitespace-nowrap ${
              selectedPerspective === 'ALL'
                ? 'border-slate-900 dark:border-slate-200 bg-slate-900 dark:bg-slate-100 text-white dark:text-slate-900 font-semibold'
                : 'border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0e151e] text-slate-600 dark:text-slate-300'
            }`}
          >
            <span>All 4 Perspectives</span>
          </button>
        )}
        {perspectiveSummary.map((s) => {
          const active = activeSeries.some((a) => a.key === s.key);
          return (
            <button
              key={s.key}
              type="button"
              onClick={() => toggleSeries(s)}
              aria-pressed={active}
              className={`inline-flex items-center gap-2 px-3 py-1.5 rounded-lg border text-xs transition-all cursor-pointer whitespace-nowrap ${
                active
                  ? 'border-slate-300 dark:border-slate-600 bg-slate-50 dark:bg-[#0e151e] text-slate-900 dark:text-slate-100 font-semibold'
                  : 'border-slate-200 dark:border-slate-800 bg-transparent text-slate-400 dark:text-slate-500 opacity-60'
              }`}
            >
              <span
                className="w-2.5 h-2.5 rounded-sm shrink-0"
                style={{ backgroundColor: s.color }}
              />
              <span>{s.shortLabel}</span>
              <span className="font-mono tabular-nums text-[11px] text-slate-500 dark:text-slate-400">
                {s.latest.toFixed(1)}%
              </span>
              <span
                className={`font-mono tabular-nums text-[10.5px] ${
                  s.change >= 0
                    ? 'text-emerald-600 dark:text-emerald-400'
                    : 'text-rose-600 dark:text-rose-400'
                }`}
              >
                {s.change >= 0 ? '+' : ''}
                {s.change.toFixed(1)}
              </span>
            </button>
          );
        })}
      </div>

      {/* Recharts Interactive Canvas */}
      <div className="w-full h-[310px]">
        <ResponsiveContainer width="100%" height="100%">
          {chartMode === 'yoy' ? (
            <BarChart data={multiYearData} margin={{ top: 10, right: 18, left: -12, bottom: 4 }}>
              <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
              <XAxis
                dataKey="perspective"
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.45 }}
                tickLine={false}
              />
              <YAxis
                domain={[60, 100]}
                tickFormatter={(v) => `${v}%`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip
                formatter={(val: unknown) => [`${Number(val).toFixed(1)}%`, 'Score']}
                contentStyle={{ fontSize: '12px', borderRadius: '8px', borderColor: '#cbd5e1' }}
              />
              <ReferenceLine y={85} stroke="#94a3b8" strokeDasharray="5 4" />
              <Bar dataKey="y2016" name="2016 EFY" fill="#94a3b8" radius={[4, 4, 0, 0]} maxBarSize={32} />
              <Bar dataKey="y2017" name="2017 EFY" fill="#0284c7" radius={[4, 4, 0, 0]} maxBarSize={32} />
              <Bar dataKey="y2018" name="2018 EFY" fill="#16a34a" radius={[4, 4, 0, 0]} maxBarSize={32} />
            </BarChart>
          ) : chartMode === 'line' ? (
            <LineChart
              data={filteredData}
              margin={{ top: 10, right: 18, left: -12, bottom: 4 }}
              onClick={(state) => {
                if (state?.activeLabel) {
                  setActiveQuarter(String(state.activeLabel));
                  setShowCommentary(true);
                }
              }}
            >
              <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
              <XAxis
                dataKey="quarter"
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.45 }}
                tickLine={false}
              />
              <YAxis
                domain={[65, 100]}
                tickFormatter={(v) => `${v}%`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip
                content={
                  <PerspectiveTooltip
                    commentCount={commentCountByQuarter.get(activeQuarter) ?? 0}
                  />
                }
              />
              {showTarget && (
                <ReferenceLine
                  y={85}
                  stroke="#94a3b8"
                  strokeDasharray="5 4"
                  label={{
                    value: '85% Baseline',
                    position: 'insideTopRight',
                    fill: '#64748b',
                    fontSize: 10,
                  }}
                />
              )}
              {showTarget && (
                <Line
                  type="monotone"
                  dataKey="target"
                  name="Quarterly Target"
                  stroke="#94a3b8"
                  strokeWidth={1.5}
                  strokeDasharray="4 4"
                  dot={false}
                  activeDot={{ r: 4 }}
                />
              )}
              {activeSeries.map((s) => (
                <Line
                  key={s.key}
                  type="monotone"
                  dataKey={s.key}
                  name={s.label}
                  stroke={s.color}
                  strokeWidth={focusMeta ? 3 : 2.5}
                  dot={{ r: 4, strokeWidth: 2, fill: '#ffffff' }}
                  activeDot={{ r: 6, strokeWidth: 2 }}
                  animationDuration={500}
                />
              ))}
            </LineChart>
          ) : chartMode === 'area' ? (
            <AreaChart
              data={filteredData}
              margin={{ top: 10, right: 18, left: -12, bottom: 4 }}
              onClick={(state) => {
                if (state?.activeLabel) {
                  setActiveQuarter(String(state.activeLabel));
                  setShowCommentary(true);
                }
              }}
            >
              <defs>
                {PERSPECTIVE_SERIES.map((s) => (
                  <linearGradient key={s.key} id={`grad-${s.key}`} x1="0" y1="0" x2="0" y2="1">
                    <stop offset="5%" stopColor={s.color} stopOpacity={0.28} />
                    <stop offset="95%" stopColor={s.color} stopOpacity={0.03} />
                  </linearGradient>
                ))}
              </defs>
              <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
              <XAxis
                dataKey="quarter"
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.45 }}
                tickLine={false}
              />
              <YAxis
                domain={[65, 100]}
                tickFormatter={(v) => `${v}%`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip content={<PerspectiveTooltip />} />
              {showTarget && <ReferenceLine y={85} stroke="#94a3b8" strokeDasharray="5 4" />}
              {activeSeries.map((s) => (
                <Area
                  key={s.key}
                  type="monotone"
                  dataKey={s.key}
                  name={s.label}
                  stroke={s.color}
                  strokeWidth={2.4}
                  fill={`url(#grad-${s.key})`}
                  activeDot={{ r: 5 }}
                  animationDuration={500}
                />
              ))}
            </AreaChart>
          ) : chartMode === 'bar' ? (
            <BarChart
              data={filteredData}
              margin={{ top: 10, right: 18, left: -12, bottom: 4 }}
              onClick={(state) => {
                if (state?.activeLabel) {
                  setActiveQuarter(String(state.activeLabel));
                  setShowCommentary(true);
                }
              }}
            >
              <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
              <XAxis
                dataKey="quarter"
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.45 }}
                tickLine={false}
              />
              <YAxis
                domain={[60, 100]}
                tickFormatter={(v) => `${v}%`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip content={<PerspectiveTooltip />} />
              {showTarget && <ReferenceLine y={85} stroke="#94a3b8" strokeDasharray="5 4" />}
              {activeSeries.map((s) => (
                <Bar
                  key={s.key}
                  dataKey={s.key}
                  name={s.label}
                  fill={s.color}
                  radius={[4, 4, 0, 0]}
                  maxBarSize={focusMeta ? 42 : 22}
                  animationDuration={450}
                />
              ))}
            </BarChart>
          ) : (
            <ComposedChart
              data={varianceChartData}
              margin={{ top: 10, right: 18, left: -12, bottom: 4 }}
              onClick={(state) => {
                if (state?.activeLabel) {
                  setActiveQuarter(String(state.activeLabel));
                  setShowCommentary(true);
                }
              }}
            >
              <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
              <XAxis
                dataKey="quarter"
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.45 }}
                tickLine={false}
              />
              <YAxis
                yAxisId="delta"
                domain={[-12, 12]}
                tickFormatter={(v) => `${v > 0 ? '+' : ''}${v}`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <YAxis
                yAxisId="score"
                orientation="right"
                domain={[65, 100]}
                tickFormatter={(v) => `${v}%`}
                tick={{ fontSize: 11, fill: '#64748b' }}
                axisLine={false}
                tickLine={false}
              />
              <Tooltip content={<PerspectiveTooltip varianceMode />} />
              <ReferenceLine yAxisId="delta" y={0} stroke="#64748b" strokeWidth={1.2} />
              <Bar
                yAxisId="delta"
                dataKey="varianceDelta"
                name="Variance vs Target"
                radius={[4, 4, 0, 0]}
                maxBarSize={36}
                animationDuration={450}
              >
                {varianceChartData.map((entry) => (
                  <Cell
                    key={entry.quarter}
                    fill={entry.varianceDelta >= 0 ? '#16a34a' : '#dc2626'}
                    fillOpacity={0.85}
                  />
                ))}
              </Bar>
              <Line
                yAxisId="score"
                type="monotone"
                dataKey="focusScore"
                name={focusMeta ? focusMeta.label : 'Composite Score'}
                stroke={focusMeta?.color ?? '#0f172a'}
                strokeWidth={2.5}
                dot={{ r: 4, strokeWidth: 2, fill: '#ffffff' }}
              />
            </ComposedChart>
          )}
        </ResponsiveContainer>
      </div>

      {/* Quarter Selector & Inline Variance Commentary Strip */}
      <div className="rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] p-3.5 space-y-3 no-print">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex flex-wrap items-center gap-1.5">
            <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400 mr-1">
              Quarter Notes:
            </span>
            {data.map((q) => {
              const count = commentCountByQuarter.get(q.quarter) ?? 0;
              const selected = activeQuarter === q.quarter;
              return (
                <button
                  key={q.quarter}
                  type="button"
                  onClick={() => {
                    setActiveQuarter(q.quarter);
                    setShowCommentary(true);
                  }}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border text-[11px] font-medium cursor-pointer transition-colors ${
                    selected
                      ? 'border-[#16a34a] bg-white dark:bg-[#131b24] text-[#15803d] dark:text-emerald-300 font-semibold'
                      : 'border-slate-200 dark:border-slate-700 bg-transparent text-slate-600 dark:text-slate-300 hover:border-slate-400'
                  }`}
                >
                  <span>{q.quarter}</span>
                  {count > 0 && (
                    <span className="px-1.5 py-0.2 rounded-full bg-sky-100 dark:bg-sky-900/50 text-sky-700 dark:text-sky-300 font-mono text-[10px] font-bold">
                      {count}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
          <button
            type="button"
            onClick={() => setShowCommentary((v) => !v)}
            className="text-[11px] font-semibold text-slate-600 dark:text-slate-300 hover:text-[#16a34a] cursor-pointer"
          >
            {showCommentary ? 'Hide Commentary' : 'Show Commentary'}
          </button>
        </div>

        {showCommentary && (
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-3 pt-2 border-t border-slate-200/80 dark:border-slate-800">
            <div className="lg:col-span-7 space-y-2">
              {activeQuarterComments.length === 0 ? (
                <p className="text-xs text-slate-500 dark:text-slate-400 italic">
                  No variance commentary logged for {activeQuarter}. Add an executive note on the right.
                </p>
              ) : (
                activeQuarterComments.map((c) => (
                  <div
                    key={c.id}
                    className="rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] px-3 py-2 text-xs space-y-1"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span className="font-semibold text-slate-900 dark:text-slate-100">
                          {c.perspective}
                        </span>
                        <span className="text-slate-400">·</span>
                        <span className="text-slate-500 dark:text-slate-400">{c.author}</span>
                        <span className="text-slate-400 font-mono text-[10.5px]">{c.createdAt}</span>
                      </div>
                      <button
                        type="button"
                        aria-label="Remove variance note"
                        onClick={() => setComments((prev) => prev.filter((x) => x.id !== c.id))}
                        className="text-slate-400 hover:text-red-600 cursor-pointer"
                      >
                        <Trash2 className="w-3.5 h-3.5" />
                      </button>
                    </div>
                    <p className="text-slate-700 dark:text-slate-200">{c.note}</p>
                    {c.correctiveAction && (
                      <p className="text-[11px] text-emerald-700 dark:text-emerald-400">
                        Action: {c.correctiveAction}
                      </p>
                    )}
                  </div>
                ))
              )}
            </div>

            <form onSubmit={handleAddComment} className="lg:col-span-5 space-y-2 text-xs">
              <textarea
                rows={2}
                required
                value={draftNote}
                onChange={(e) => setDraftNote(e.target.value)}
                placeholder={`Log variance explanation for ${activeQuarter} (${focusMeta ? focusMeta.shortLabel : 'All'})…`}
                className="w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
              />
              <div className="flex items-center gap-2">
                <input
                  type="text"
                  value={draftAction}
                  onChange={(e) => setDraftAction(e.target.value)}
                  placeholder="Corrective action (optional)…"
                  className="flex-1 min-w-0 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
                />
                <button
                  type="submit"
                  className="inline-flex items-center gap-1 px-3 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold cursor-pointer whitespace-nowrap"
                >
                  <MessageSquarePlus className="w-3.5 h-3.5" />
                  <span>Save Note</span>
                </button>
              </div>
            </form>
          </div>
        )}
      </div>

      {/* Quarterly Perspective Comparison Strip (clickable to focus perspective) */}
      <div className="pt-3 border-t border-slate-100 dark:border-slate-800 grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
        {perspectiveSummary.map((p) => {
          const isFocused = activeSeries.length === 1 && activeSeries[0].key === p.key;
          return (
            <button
              key={p.key}
              type="button"
              onClick={() => toggleSeries(p)}
              className={`text-left rounded-lg border px-3 py-2 transition-colors cursor-pointer ${
                isFocused
                  ? 'border-[#16a34a] bg-[#ecfdf5]/60 dark:bg-emerald-950/30'
                  : 'border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] hover:border-slate-300 dark:hover:border-slate-700'
              }`}
            >
              <div className="flex items-center justify-between gap-2">
                <span className="inline-flex items-center gap-1.5 font-medium text-slate-700 dark:text-slate-200 truncate">
                  <span
                    className="w-2 h-2 rounded-full shrink-0"
                    style={{ backgroundColor: p.color }}
                  />
                  <span className="truncate">{p.shortLabel}</span>
                </span>
                <span className="font-mono text-[10.5px] text-slate-400">Wt {p.weight}</span>
              </div>
              <div className="mt-1 flex items-baseline justify-between gap-2 tabular-nums">
                <span className="text-base font-bold text-slate-900 dark:text-slate-100">
                  {p.latest.toFixed(1)}%
                </span>
                <span
                  className={`font-mono text-[11px] font-semibold ${
                    p.change >= 0
                      ? 'text-emerald-600 dark:text-emerald-400'
                      : 'text-rose-600 dark:text-rose-400'
                  }`}
                >
                  {p.change >= 0 ? '+' : ''}
                  {p.change.toFixed(1)} pts
                </span>
              </div>
              <div className="mt-0.5 flex items-center justify-between text-[10.5px] text-slate-500 dark:text-slate-400 tabular-nums">
                <span>Peak {p.peak.toFixed(1)}%</span>
                <span>
                  vs tgt {p.targetGap >= 0 ? '+' : ''}
                  {p.targetGap.toFixed(1)}
                </span>
              </div>
            </button>
          );
        })}
      </div>
    </section>
  );
}
