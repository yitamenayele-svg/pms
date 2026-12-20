import React, { useMemo, useState } from 'react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Line,
  LineChart,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { Activity, Layers } from 'lucide-react';
import { getKpiInspectionDetail, type KpiCatalogueRecord } from '../../data/epmsViewsData';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  filterByPerspective,
  type CanonicalPerspectiveCode,
} from '../../utils/perspectiveValidation';

const SERIES_COLORS = ['#16a34a', '#0284c7', '#7c3aed', '#d97706', '#0d9488', '#e11d48'];

interface KpiTrendRow {
  period: string;
  [kpiCode: string]: string | number;
}

function KpiHistoryTooltip({
  active,
  payload,
  label,
  nameByCode,
}: {
  active?: boolean;
  payload?: Array<{ dataKey?: string; value?: number; color?: string }>;
  label?: string;
  nameByCode: Map<string, string>;
}) {
  if (!active || !payload || payload.length === 0) return null;
  return (
    <div className="rounded-lg border border-slate-200 dark:border-slate-700 bg-white/95 dark:bg-[#0f1722]/95 px-3 py-2 shadow-lg text-xs max-w-[280px]">
      <div className="font-bold text-slate-900 dark:text-slate-100 pb-1 mb-1 border-b border-slate-100 dark:border-slate-800">
        {label}
      </div>
      <div className="space-y-1">
        {payload.map((entry) => {
          const code = String(entry.dataKey ?? '');
          return (
            <div key={code} className="flex items-center justify-between gap-3">
              <span className="flex items-center gap-1.5 text-slate-700 dark:text-slate-200 truncate">
                <span
                  className="w-2 h-2 rounded-full shrink-0"
                  style={{ backgroundColor: entry.color }}
                />
                <span className="font-mono font-semibold">{code}</span>
                <span className="truncate text-slate-500 dark:text-slate-400">
                  {nameByCode.get(code)?.slice(0, 18)}
                </span>
              </span>
              <span className="font-mono font-bold text-slate-900 dark:text-slate-100 tabular-nums shrink-0">
                {Number(entry.value ?? 0).toFixed(1)}%
              </span>
            </div>
          );
        })}
      </div>
    </div>
  );
}

export function PerspectiveKpiTrendChart({
  kpis,
  selectedPerspective,
  onSelectPerspective,
}: {
  kpis: KpiCatalogueRecord[];
  selectedPerspective: CanonicalPerspectiveCode;
  onSelectPerspective: (perspective: CanonicalPerspectiveCode) => void;
}) {
  const [hiddenCodes, setHiddenCodes] = useState<Set<string>>(() => new Set());

  const countsByPerspective = useMemo(() => {
    const out: Record<CanonicalPerspectiveCode, number> = {
      FINANCIAL: 0,
      CUSTOMER: 0,
      INTERNAL_PROCESS: 0,
      LEARNING_GROWTH: 0,
    };
    for (const p of CANONICAL_PERSPECTIVES) {
      out[p.code] = filterByPerspective(kpis, p.code).length;
    }
    return out;
  }, [kpis]);

  const perspectiveKpis = useMemo(
    () => filterByPerspective(kpis, selectedPerspective),
    [kpis, selectedPerspective]
  );

  const nameByCode = useMemo(() => {
    const m = new Map<string, string>();
    perspectiveKpis.forEach((k) => m.set(k.code, k.name));
    return m;
  }, [perspectiveKpis]);

  const { chartData, latestBars } = useMemo(() => {
    const periodOrder: string[] = [];
    const byPeriod = new Map<string, KpiTrendRow>();

    for (const kpi of perspectiveKpis) {
      const detail = getKpiInspectionDetail(kpi);
      for (const log of detail.historicalLogs) {
        if (!byPeriod.has(log.period)) {
          periodOrder.push(log.period);
          byPeriod.set(log.period, { period: log.period });
        }
        byPeriod.get(log.period)![kpi.code] = Number(log.scorePct.toFixed(1));
      }
    }

    const bars = perspectiveKpis
      .map((k) => ({
        code: k.code,
        name: k.name,
        scorePct: Number(k.scorePct.toFixed(1)),
        objectiveCode: k.objectiveCode,
      }))
      .sort((a, b) => b.scorePct - a.scorePct);

    return {
      chartData: periodOrder.map((p) => byPeriod.get(p)!),
      latestBars: bars,
    };
  }, [perspectiveKpis]);

  function toggleCode(code: string) {
    setHiddenCodes((prev) => {
      const next = new Set(prev);
      if (next.has(code)) next.delete(code);
      else next.add(code);
      return next;
    });
  }

  const visibleKpis = perspectiveKpis.filter((k) => !hiddenCodes.has(k.code));
  const perspectiveLabel = PERSPECTIVE_LABEL_MAP[selectedPerspective];

  return (
    <section className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-5 space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <div className="w-9 h-9 rounded-lg bg-sky-50 dark:bg-sky-950/40 text-sky-600 dark:text-sky-400 flex items-center justify-center shrink-0">
            <Activity className="w-4 h-4" />
          </div>
          <div>
            <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
              KPI Historical Drilldown — {perspectiveLabel}
            </h3>
            <p className="text-xs text-slate-500 dark:text-slate-400">
              Showing only KPIs strictly classified under {perspectiveLabel} ({perspectiveKpis.length} linked KPIs)
            </p>
          </div>
        </div>

        {/* Canonical Perspective Switcher */}
        <div className="inline-flex flex-wrap items-center gap-1 p-1 rounded-lg bg-slate-100 dark:bg-slate-800 border border-slate-200 dark:border-slate-700">
          {CANONICAL_PERSPECTIVES.map((p) => {
            const active = selectedPerspective === p.code;
            return (
              <button
                key={p.code}
                type="button"
                onClick={() => {
                  onSelectPerspective(p.code);
                  setHiddenCodes(new Set());
                }}
                className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md text-xs font-medium cursor-pointer whitespace-nowrap transition-colors ${
                  active
                    ? 'bg-white dark:bg-[#131b24] text-slate-900 dark:text-slate-100 shadow-xs'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900 dark:hover:text-white'
                }`}
              >
                <span className="w-2 h-2 rounded-full" style={{ backgroundColor: p.dotColor }} />
                <span>{p.shortCode}</span>
                <span className="font-mono text-[10.5px] opacity-70 tabular-nums">
                  {countsByPerspective[p.code]}
                </span>
              </button>
            );
          })}
        </div>
      </div>

      {perspectiveKpis.length === 0 ? (
        <div className="py-10 text-center text-xs text-slate-500 dark:text-slate-400 border border-dashed border-slate-200 dark:border-slate-700 rounded-lg">
          <Layers className="w-5 h-5 mx-auto mb-2 opacity-50" />
          No KPIs are currently assigned to {perspectiveLabel}.
        </div>
      ) : (
        <>
          {/* Clickable KPI Legend Filter Chips */}
          <div className="flex flex-wrap items-center gap-2">
            {perspectiveKpis.map((k, idx) => {
              const color = SERIES_COLORS[idx % SERIES_COLORS.length];
              const isHidden = hiddenCodes.has(k.code);
              return (
                <button
                  key={k.id}
                  type="button"
                  onClick={() => toggleCode(k.code)}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border text-[11px] font-medium cursor-pointer transition-all ${
                    isHidden
                      ? 'border-slate-200 dark:border-slate-800 text-slate-400 opacity-55'
                      : 'border-slate-300 dark:border-slate-600 bg-slate-50 dark:bg-[#0e151e] text-slate-800 dark:text-slate-100'
                  }`}
                >
                  <span className="w-2 h-2 rounded-full shrink-0" style={{ backgroundColor: color }} />
                  <span className="font-mono font-bold">{k.code}</span>
                  <span className="max-w-[160px] truncate">{k.name}</span>
                </button>
              );
            })}
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
            {/* Multi-KPI Quarterly Trend LineChart */}
            <div className="lg:col-span-7 rounded-lg border border-slate-200/80 dark:border-slate-800 p-3 bg-slate-50/40 dark:bg-[#0e151e]/50">
              <div className="text-[11px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-2">
                Quarterly KPI Score Trajectory (%)
              </div>
              <div className="w-full h-[250px]">
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={chartData} margin={{ top: 8, right: 16, left: -16, bottom: 4 }}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} vertical={false} />
                    <XAxis
                      dataKey="period"
                      tick={{ fontSize: 10.5, fill: '#64748b' }}
                      axisLine={{ stroke: '#cbd5e1', strokeOpacity: 0.4 }}
                      tickLine={false}
                    />
                    <YAxis
                      domain={[60, 110]}
                      tickFormatter={(v) => `${v}%`}
                      tick={{ fontSize: 10.5, fill: '#64748b' }}
                      axisLine={false}
                      tickLine={false}
                    />
                    <Tooltip content={<KpiHistoryTooltip nameByCode={nameByCode} />} />
                    <ReferenceLine
                      y={85}
                      stroke="#94a3b8"
                      strokeDasharray="4 4"
                      label={{ value: '85%', position: 'insideTopRight', fill: '#64748b', fontSize: 10 }}
                    />
                    {visibleKpis.map((k) => {
                      const colorIdx = perspectiveKpis.findIndex((item) => item.id === k.id);
                      const color = SERIES_COLORS[colorIdx % SERIES_COLORS.length];
                      return (
                        <Line
                          key={k.code}
                          type="monotone"
                          dataKey={k.code}
                          stroke={color}
                          strokeWidth={2.2}
                          connectNulls
                          dot={{ r: 3.5, strokeWidth: 2, fill: '#ffffff' }}
                          activeDot={{ r: 5.5 }}
                          animationDuration={450}
                        />
                      );
                    })}
                  </LineChart>
                </ResponsiveContainer>
              </div>
            </div>

            {/* Latest Attainment Ranking BarChart */}
            <div className="lg:col-span-5 rounded-lg border border-slate-200/80 dark:border-slate-800 p-3 bg-slate-50/40 dark:bg-[#0e151e]/50">
              <div className="text-[11px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-2">
                Current Attainment Snapshot (%)
              </div>
              <div className="w-full h-[250px]">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={latestBars}
                    layout="vertical"
                    margin={{ top: 4, right: 20, left: 6, bottom: 4 }}
                  >
                    <CartesianGrid strokeDasharray="3 3" stroke="#94a3b8" strokeOpacity={0.22} horizontal={false} />
                    <XAxis
                      type="number"
                      domain={[0, 110]}
                      tickFormatter={(v) => `${v}%`}
                      tick={{ fontSize: 10.5, fill: '#64748b' }}
                      axisLine={false}
                      tickLine={false}
                    />
                    <YAxis
                      type="category"
                      dataKey="code"
                      width={68}
                      tick={{ fontSize: 10.5, fill: '#475569' }}
                      axisLine={false}
                      tickLine={false}
                    />
                    <Tooltip
                      formatter={(val: unknown) => [`${Number(val).toFixed(1)}%`, 'Score']}
                      labelFormatter={(code) => `${code} — ${nameByCode.get(String(code)) ?? ''}`}
                      contentStyle={{
                        fontSize: '12px',
                        borderRadius: '8px',
                        borderColor: '#cbd5e1',
                      }}
                    />
                    <ReferenceLine x={90} stroke="#16a34a" strokeDasharray="4 3" />
                    <Bar dataKey="scorePct" radius={[0, 4, 4, 0]} maxBarSize={22}>
                      {latestBars.map((bar) => (
                        <Cell
                          key={bar.code}
                          fill={
                            bar.scorePct >= 90
                              ? '#16a34a'
                              : bar.scorePct >= 80
                              ? '#0284c7'
                              : bar.scorePct >= 70
                              ? '#d97706'
                              : '#dc2626'
                          }
                        />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </>
      )}
    </section>
  );
}
