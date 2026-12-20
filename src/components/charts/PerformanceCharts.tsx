import React, { useEffect, useState } from 'react';
import { motion, useReducedMotion } from 'motion/react';
import { TrendingDown, TrendingUp } from 'lucide-react';
import type { PerspectivePerformance, StrategicRisk, TrendPoint } from '../../types/epms';

function useAnimatedNumber(target: number, durationMs = 650): number {
  const prefersReduced = useReducedMotion();
  const [val, setVal] = useState(prefersReduced ? target : 0);

  useEffect(() => {
    if (prefersReduced) {
      setVal(target);
      return;
    }
    let raf = 0;
    const start = performance.now();
    const initial = val;
    const tick = (now: number) => {
      const progress = Math.min(1, (now - start) / durationMs);
      const eased = 1 - Math.pow(1 - progress, 3);
      setVal(initial + (target - initial) * eased);
      if (progress < 1) {
        raf = requestAnimationFrame(tick);
      }
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [target, durationMs, prefersReduced]);

  return val;
}

export type PastelTone = 'mint' | 'rose' | 'aqua' | 'amber' | 'sky' | 'lavender' | 'teal' | 'emerald' | 'red';

const PASTEL_TONE_STYLES: Record<
  PastelTone,
  { card: string; label: string; value: string; delta: string; icon: string }
> = {
  mint: {
    card: 'bg-[#e7f8ee] border-[#cef0dc] dark:bg-emerald-950/35 dark:border-emerald-900/60',
    label: 'text-[#15803d] dark:text-emerald-300',
    value: 'text-[#0b5e2e] dark:text-emerald-100',
    delta: 'text-[#16a34a] dark:text-emerald-400',
    icon: 'text-[#16a34a] dark:text-emerald-400',
  },
  emerald: {
    card: 'bg-[#e7f8ee] border-[#cef0dc] dark:bg-emerald-950/35 dark:border-emerald-900/60',
    label: 'text-[#15803d] dark:text-emerald-300',
    value: 'text-[#0b5e2e] dark:text-emerald-100',
    delta: 'text-[#16a34a] dark:text-emerald-400',
    icon: 'text-[#16a34a] dark:text-emerald-400',
  },
  rose: {
    card: 'bg-[#fdeced] border-[#f9d2d5] dark:bg-rose-950/35 dark:border-rose-900/60',
    label: 'text-[#b91c1c] dark:text-rose-300',
    value: 'text-[#991b1b] dark:text-rose-100',
    delta: 'text-[#dc2626] dark:text-rose-400',
    icon: 'text-[#dc2626] dark:text-rose-400',
  },
  red: {
    card: 'bg-[#fdeced] border-[#f9d2d5] dark:bg-rose-950/35 dark:border-rose-900/60',
    label: 'text-[#b91c1c] dark:text-rose-300',
    value: 'text-[#991b1b] dark:text-rose-100',
    delta: 'text-[#dc2626] dark:text-rose-400',
    icon: 'text-[#dc2626] dark:text-rose-400',
  },
  aqua: {
    card: 'bg-[#e3f9f6] border-[#c2f0ea] dark:bg-teal-950/35 dark:border-teal-900/60',
    label: 'text-[#0f766e] dark:text-teal-300',
    value: 'text-[#115e59] dark:text-teal-100',
    delta: 'text-[#0d9488] dark:text-teal-400',
    icon: 'text-[#0f766e] dark:text-teal-400',
  },
  teal: {
    card: 'bg-[#e3f9f6] border-[#c2f0ea] dark:bg-teal-950/35 dark:border-teal-900/60',
    label: 'text-[#0f766e] dark:text-teal-300',
    value: 'text-[#115e59] dark:text-teal-100',
    delta: 'text-[#0d9488] dark:text-teal-400',
    icon: 'text-[#0f766e] dark:text-teal-400',
  },
  amber: {
    card: 'bg-[#fef6dc] border-[#f9e7b1] dark:bg-amber-950/35 dark:border-amber-900/60',
    label: 'text-[#b45309] dark:text-amber-300',
    value: 'text-[#92400e] dark:text-amber-100',
    delta: 'text-[#d97706] dark:text-amber-400',
    icon: 'text-[#b45309] dark:text-amber-400',
  },
  sky: {
    card: 'bg-[#eef4ff] border-[#d3e2fd] dark:bg-blue-950/35 dark:border-blue-900/60',
    label: 'text-[#1d4ed8] dark:text-blue-300',
    value: 'text-[#1e40af] dark:text-blue-100',
    delta: 'text-[#2563eb] dark:text-blue-400',
    icon: 'text-[#1d4ed8] dark:text-blue-400',
  },
  lavender: {
    card: 'bg-[#f4edff] border-[#e3d4fc] dark:bg-violet-950/35 dark:border-violet-900/60',
    label: 'text-[#6d28d9] dark:text-violet-300',
    value: 'text-[#5b21b6] dark:text-violet-100',
    delta: 'text-[#7c3aed] dark:text-violet-400',
    icon: 'text-[#6d28d9] dark:text-violet-400',
  },
};

export function AnimatedKpiCard({
  label,
  value,
  decimals = 1,
  suffix = '%',
  secondaryValue,
  deltaText,
  deltaPositive,
  accent = 'mint',
  icon,
  delayIndex = 0,
}: {
  label: string;
  value: number;
  decimals?: number;
  suffix?: string;
  secondaryValue?: string;
  deltaText: string;
  deltaPositive?: boolean;
  accent?: PastelTone;
  icon?: React.ReactNode;
  delayIndex?: number;
}) {
  const animated = useAnimatedNumber(value, 680);
  const prefersReduced = useReducedMotion();
  const palette = PASTEL_TONE_STYLES[accent] ?? PASTEL_TONE_STYLES.mint;

  const fallbackIcon =
    deltaPositive === false ? (
      <TrendingDown className="w-4 h-4" />
    ) : (
      <TrendingUp className="w-4 h-4" />
    );

  return (
    <motion.div
      initial={prefersReduced ? false : { opacity: 0, y: 10 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.25, delay: delayIndex * 0.04 }}
      className={`border ${palette.card} rounded-xl p-4 transition-all hover:-translate-y-0.5 hover:shadow-sm`}
    >
      <div className="flex items-start justify-between gap-2">
        <div className={`text-xs font-medium ${palette.label} truncate`}>{label}</div>
        <div className={`${palette.icon} shrink-0`} aria-hidden="true">
          {icon ?? fallbackIcon}
        </div>
      </div>
      <div className="mt-2.5 flex items-baseline gap-1.5">
        <span
          className={`text-2xl font-bold tracking-tight ${palette.value} tabular-nums font-display`}
        >
          {animated.toFixed(decimals)}
          {suffix}
        </span>
        {secondaryValue && (
          <span className={`text-[11px] font-mono ${palette.delta} tabular-nums`}>
            {secondaryValue}
          </span>
        )}
      </div>
      <div className={`mt-1.5 text-[11.5px] ${palette.delta} truncate`}>{deltaText}</div>
    </motion.div>
  );
}

/**
 * Animated SVG Circular Score Gauge (0-120% EPMS scale with Floor/Target/Stretch bands)
 */
export function RadialScoreGauge({
  value,
  title = 'Snapshot Mean Score',
  max = 120,
}: {
  value: number;
  title?: string;
  max?: number;
}) {
  const clamped = Math.max(0, Math.min(max, value));
  const animated = useAnimatedNumber(clamped, 750);

  const cx = 120;
  const cy = 112;
  const radius = 84;
  const startDeg = 135;
  const sweepDeg = 270;

  const toXY = (deg: number, r = radius) => {
    const rad = (deg * Math.PI) / 180;
    return { x: cx + r * Math.cos(rad), y: cy + r * Math.sin(rad) };
  };

  const describeArc = (fromPct: number, toPct: number) => {
    const a1 = startDeg + (fromPct / max) * sweepDeg;
    const a2 = startDeg + (toPct / max) * sweepDeg;
    const p1 = toXY(a1);
    const p2 = toXY(a2);
    const largeArc = a2 - a1 > 180 ? 1 : 0;
    return `M ${p1.x.toFixed(2)} ${p1.y.toFixed(2)} A ${radius} ${radius} 0 ${largeArc} 1 ${p2.x.toFixed(2)} ${p2.y.toFixed(2)}`;
  };

  const activeAngle = startDeg + (animated / max) * sweepDeg;
  const needleTip = toXY(activeAngle, radius - 14);

  const ratingBand =
    value >= 90 ? 'Exceeds Target' : value >= 80 ? 'On Target' : value >= 60 ? 'Needs Attention' : 'Critical Lag';
  const ratingColor =
    value >= 80
      ? 'text-emerald-700 dark:text-emerald-400'
      : value >= 60
      ? 'text-amber-700 dark:text-amber-400'
      : 'text-red-700 dark:text-red-400';

  return (
    <div className="flex flex-col items-center">
      <div className="text-xs font-semibold text-slate-600 dark:text-slate-300 mb-1">
        {title}
      </div>
      <svg viewBox="0 0 240 190" className="w-56 h-44 overflow-visible" role="img" aria-label={`${title}: ${value.toFixed(1)}%`}>
        {/* Floor Zone (0-60) */}
        <path d={describeArc(0, 60)} fill="none" stroke="#dc2626" strokeOpacity={0.28} strokeWidth={13} strokeLinecap="round" />
        {/* Warning Zone (60-80) */}
        <path d={describeArc(60, 80)} fill="none" stroke="#d98218" strokeOpacity={0.38} strokeWidth={13} />
        {/* Target/Stretch Zone (80-120) */}
        <path d={describeArc(80, max)} fill="none" stroke="#18794e" strokeOpacity={0.34} strokeWidth={13} strokeLinecap="round" />

        {/* Active Animated Progress Arc */}
        {animated > 0.5 && (
          <path
            d={describeArc(0, animated)}
            fill="none"
            stroke="#16a34a"
            strokeWidth={13}
            strokeLinecap="round"
            className="dark:stroke-emerald-400"
          />
        )}

        {/* Scale Ticks */}
        {[0, 30, 60, 80, 100, 120].map((tick) => {
          const ang = startDeg + (tick / max) * sweepDeg;
          const pos = toXY(ang, radius + 16);
          return (
            <text
              key={tick}
              x={pos.x}
              y={pos.y}
              textAnchor="middle"
              dominantBaseline="middle"
              className="fill-slate-400 dark:fill-slate-500 text-[9px] font-mono"
            >
              {tick}
            </text>
          );
        })}

        {/* Needle */}
        <line
          x1={cx}
          y1={cy}
          x2={needleTip.x}
          y2={needleTip.y}
          stroke="currentColor"
          strokeWidth={2.5}
          strokeLinecap="round"
          className="text-slate-800 dark:text-slate-100"
        />
        <circle cx={cx} cy={cy} r={5} className="fill-[#16a34a] dark:fill-emerald-400" />

        {/* Readout */}
        <text
          x={cx}
          y={cy + 36}
          textAnchor="middle"
          className="fill-slate-900 dark:fill-slate-100 text-[22px] font-bold tabular-nums font-display"
        >
          {animated.toFixed(1)}%
        </text>
        <text
          x={cx}
          y={cy + 54}
          textAnchor="middle"
          className="fill-slate-500 dark:fill-slate-400 text-[10px]"
        >
          Max cap {max}%
        </text>
      </svg>
      <div className={`text-xs font-semibold -mt-1 ${ratingColor}`}>{ratingBand}</div>
    </div>
  );
}

export function LinearPerspectiveGauges({
  perspectives,
}: {
  perspectives: PerspectivePerformance[];
}) {
  const prefersReduced = useReducedMotion();

  return (
    <div className="space-y-4">
      {perspectives.map((p, idx) => {
        const pct = Math.min(120, Math.max(0, p.avgScore));
        const widthPct = (pct / 120) * 100;
        const targetPct = (Math.min(120, p.targetScore) / 120) * 100;
        const barColor =
          p.avgScore >= 85
            ? 'bg-emerald-600 dark:bg-emerald-400'
            : p.avgScore >= 75
            ? 'bg-[#16a34a] dark:bg-emerald-400'
            : 'bg-amber-600 dark:bg-amber-400';

        return (
          <div key={p.id} className="space-y-1.5">
            <div className="flex flex-wrap items-baseline justify-between gap-2 text-xs">
              <div className="font-semibold text-slate-800 dark:text-slate-100">
                <span>{p.name}</span>
                <span className="ml-2 font-normal text-slate-500 dark:text-slate-400 tabular-nums">
                  {p.weightPct}% weight · {p.kpiLines} KPIs
                </span>
              </div>
              <div className="flex items-center gap-2 font-mono tabular-nums">
                <span className="text-[11px] text-emerald-700 dark:text-emerald-400">
                  +{p.trendDelta.toFixed(1)} YoY
                </span>
                <span className="font-bold text-slate-900 dark:text-slate-100">
                  {p.avgScore.toFixed(1)}%
                </span>
              </div>
            </div>
            <div className="relative h-3 rounded-md bg-slate-100 dark:bg-slate-800 overflow-hidden">
              <motion.div
                initial={prefersReduced ? false : { width: 0 }}
                animate={{ width: `${widthPct}%` }}
                transition={{ duration: 0.65, delay: idx * 0.08, ease: 'easeOut' }}
                className={`h-full rounded-md ${barColor}`}
              />
              {/* Target Marker */}
              <div
                title={`Target ${p.targetScore}%`}
                style={{ left: `${targetPct}%` }}
                className="absolute top-0 bottom-0 w-0.5 bg-slate-900/70 dark:bg-white/80"
              />
            </div>
          </div>
        );
      })}
    </div>
  );
}

export function ComparisonBarChart({
  data,
  barColor = '#16a34a',
  height = 240,
  unitSuffix = '%',
}: {
  data: { label: string; value: number; meta?: string }[];
  barColor?: string;
  height?: number;
  unitSuffix?: string;
}) {
  const [hoverIdx, setHoverIdx] = useState<number | null>(null);
  const prefersReduced = useReducedMotion();
  const maxVal = 110;

  return (
    <div className="relative">
      <div
        className="flex items-end gap-2 sm:gap-3 pt-6 pb-2 border-b border-slate-200 dark:border-slate-800"
        style={{ height }}
      >
        {data.map((item, idx) => {
          const pctHeight = Math.min(100, Math.max(4, (item.value / maxVal) * 100));
          const isHovered = hoverIdx === idx;
          return (
            <div
              key={item.label}
              onMouseEnter={() => setHoverIdx(idx)}
              onMouseLeave={() => setHoverIdx(null)}
              className="flex-1 h-full flex flex-col items-center justify-end group relative min-w-0"
            >
              {isHovered && (
                <div className="absolute -top-2 z-20 px-2.5 py-1.5 rounded-lg bg-slate-900 dark:bg-slate-100 text-white dark:text-slate-900 text-[11px] font-medium shadow-lg whitespace-nowrap pointer-events-none">
                  <div className="font-semibold">{item.label}</div>
                  <div className="font-mono tabular-nums">
                    {item.value.toFixed(1)}
                    {unitSuffix}
                    {item.meta ? ` · ${item.meta}` : ''}
                  </div>
                </div>
              )}

              <span className="text-[10.5px] font-mono font-semibold text-slate-600 dark:text-slate-300 mb-1 tabular-nums">
                {item.value.toFixed(0)}
                {unitSuffix}
              </span>

              <div className="w-full max-w-[44px] h-[calc(100%-26px)] flex items-end">
                <motion.div
                  initial={prefersReduced ? false : { height: 0 }}
                  animate={{ height: `${pctHeight}%` }}
                  transition={{ duration: 0.55, delay: idx * 0.04, ease: 'easeOut' }}
                  style={{ backgroundColor: barColor }}
                  className={`w-full rounded-t-md transition-opacity ${
                    hoverIdx !== null && !isHovered ? 'opacity-55' : 'opacity-100'
                  }`}
                />
              </div>
            </div>
          );
        })}
      </div>

      {/* Labels */}
      <div className="flex gap-2 sm:gap-3 pt-2">
        {data.map((item) => (
          <div
            key={item.label}
            title={item.label}
            className="flex-1 text-center text-[10.5px] text-slate-500 dark:text-slate-400 truncate"
          >
            {item.label}
          </div>
        ))}
      </div>
    </div>
  );
}

function buildSmoothPath(pts: { x: number; y: number }[]): string {
  if (pts.length === 0) return '';
  if (pts.length === 1) return `M ${pts[0].x.toFixed(1)} ${pts[0].y.toFixed(1)}`;
  let d = `M ${pts[0].x.toFixed(1)} ${pts[0].y.toFixed(1)}`;
  for (let i = 0; i < pts.length - 1; i++) {
    const p0 = pts[i === 0 ? i : i - 1];
    const p1 = pts[i];
    const p2 = pts[i + 1];
    const p3 = pts[i + 2 < pts.length ? i + 2 : i + 1];
    const cp1x = p1.x + (p2.x - p0.x) / 6;
    const cp1y = p1.y + (p2.y - p0.y) / 6;
    const cp2x = p2.x - (p3.x - p1.x) / 6;
    const cp2y = p2.y - (p3.y - p1.y) / 6;
    d += ` C ${cp1x.toFixed(1)} ${cp1y.toFixed(1)}, ${cp2x.toFixed(1)} ${cp2y.toFixed(1)}, ${p2.x.toFixed(1)} ${p2.y.toFixed(1)}`;
  }
  return d;
}

export function StrategicTrendChart({
  points,
  strokeColor = '#38a169',
  areaFill = false,
  seriesLabel = 'Strategic Achievement %',
  wide = false,
}: {
  points: TrendPoint[];
  strokeColor?: string;
  areaFill?: boolean;
  seriesLabel?: string;
  wide?: boolean;
}) {
  const [activeIdx, setActiveIdx] = useState<number | null>(null);
  const w = wide ? 920 : 520;
  const h = wide ? 240 : 210;
  const padL = 42;
  const padR = 22;
  const padT = 18;
  const padB = 30;
  const plotW = w - padL - padR;
  const plotH = h - padT - padB;
  const minY = 60;
  const maxY = 100;

  const coords = points.map((pt, idx) => {
    const x =
      points.length === 1
        ? padL + plotW / 2
        : padL + (idx / (points.length - 1)) * plotW;
    const y = padT + ((maxY - Math.min(maxY, Math.max(minY, pt.avgScore))) / (maxY - minY)) * plotH;
    const ty =
      padT + ((maxY - Math.min(maxY, Math.max(minY, pt.targetScore))) / (maxY - minY)) * plotH;
    return { x, y, ty, pt };
  });

  const linePath = buildSmoothPath(coords);
  const targetPath = buildSmoothPath(coords.map((c) => ({ x: c.x, y: c.ty })));
  const areaPath =
    coords.length > 0
      ? `${linePath} L ${coords[coords.length - 1].x.toFixed(1)} ${(padT + plotH).toFixed(1)} L ${coords[0].x.toFixed(1)} ${(padT + plotH).toFixed(1)} Z`
      : '';

  return (
    <div className="relative">
      <svg
        viewBox={`0 0 ${w} ${h}`}
        className={`w-full ${wide ? 'h-60' : 'h-52'} overflow-visible`}
        role="img"
        aria-label={seriesLabel}
      >
        {/* Horizontal Gridlines */}
        {[60, 70, 80, 90, 100].map((tick) => {
          const y = padT + ((maxY - tick) / (maxY - minY)) * plotH;
          return (
            <g key={tick}>
              <line
                x1={padL}
                y1={y}
                x2={w - padR}
                y2={y}
                stroke="currentColor"
                strokeWidth={1}
                className="text-slate-100 dark:text-slate-800"
              />
              <text
                x={padL - 10}
                y={y + 3.5}
                textAnchor="end"
                className="fill-slate-400 dark:fill-slate-500 text-[10.5px] font-mono"
              >
                {tick}%
              </text>
            </g>
          );
        })}

        {/* Area */}
        {areaFill && areaPath && (
          <path d={areaPath} fill={strokeColor} fillOpacity={0.09} />
        )}

        {/* Target Trajectory Dashed Line */}
        {targetPath && (
          <path
            d={targetPath}
            fill="none"
            stroke="#cbd5e1"
            strokeWidth={1.3}
            strokeDasharray="4 4"
          />
        )}

        {/* Smooth Actual Score Spline */}
        {linePath && (
          <path
            d={linePath}
            fill="none"
            stroke={strokeColor}
            strokeWidth={2.4}
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        )}

        {/* Data Nodes & Labels */}
        {coords.map((c, idx) => (
          <g
            key={c.pt.label}
            onMouseEnter={() => setActiveIdx(idx)}
            onMouseLeave={() => setActiveIdx(null)}
            className="cursor-pointer"
          >
            <circle
              cx={c.x}
              cy={c.y}
              r={activeIdx === idx ? 5.5 : 4}
              fill="#ffffff"
              stroke={strokeColor}
              strokeWidth={2.2}
            />
            <text
              x={c.x}
              y={h - 6}
              textAnchor="middle"
              className="fill-slate-500 dark:fill-slate-400 text-[10.5px]"
            >
              {c.pt.label}
            </text>
          </g>
        ))}
      </svg>

      {/* Centered Legend + Hover Readout */}
      <div className="mt-2 flex flex-wrap items-center justify-center gap-5 text-xs text-slate-600 dark:text-slate-400">
        <span className="inline-flex items-center gap-2 font-medium" style={{ color: strokeColor }}>
          <span className="inline-flex items-center">
            <span className="w-2.5 h-0.5 inline-block" style={{ backgroundColor: strokeColor }} />
            <span
              className="w-2 h-2 rounded-full border-2 bg-white inline-block -mx-0.5"
              style={{ borderColor: strokeColor }}
            />
            <span className="w-2.5 h-0.5 inline-block" style={{ backgroundColor: strokeColor }} />
          </span>
          <span>{seriesLabel}</span>
        </span>
        <span className="inline-flex items-center gap-1.5 text-slate-400">
          <span className="w-3.5 h-0.5 inline-block border-t border-dashed border-slate-400" />
          <span>Target Benchmark</span>
        </span>
        {activeIdx !== null && coords[activeIdx] && (
          <span className="font-mono font-semibold text-slate-800 dark:text-slate-100 tabular-nums">
            {coords[activeIdx].pt.label}: {coords[activeIdx].pt.avgScore.toFixed(1)}% (target{' '}
            {coords[activeIdx].pt.targetScore}%)
          </span>
        )}
      </div>
    </div>
  );
}

export function ApprovalDonutChart({
  approvals,
}: {
  approvals: { approved: number; pending: number; returned: number; rejected: number };
}) {
  const segments = [
    { label: 'Approved', count: approvals.approved, color: '#18794e' },
    { label: 'Pending Review', count: approvals.pending, color: '#d98218' },
    { label: 'Returned', count: approvals.returned, color: '#175cd3' },
    { label: 'Rejected', count: approvals.rejected, color: '#b42318' },
  ];
  const total = Math.max(1, segments.reduce((s, x) => s + x.count, 0));
  const r = 54;
  const circ = 2 * Math.PI * r;
  let offset = 0;

  return (
    <div className="flex flex-col sm:flex-row items-center gap-6">
      <svg viewBox="0 0 150 150" className="w-36 h-36 shrink-0" role="img" aria-label="Approval governance breakdown">
        <circle
          cx={75}
          cy={75}
          r={r}
          fill="none"
          stroke="currentColor"
          strokeWidth={18}
          className="text-slate-100 dark:text-slate-800"
        />
        {segments.map((seg) => {
          const dash = (seg.count / total) * circ;
          const curOffset = offset;
          offset += dash;
          if (seg.count === 0) return null;
          return (
            <circle
              key={seg.label}
              cx={75}
              cy={75}
              r={r}
              fill="none"
              stroke={seg.color}
              strokeWidth={18}
              strokeDasharray={`${dash} ${circ - dash}`}
              strokeDashoffset={-curOffset}
              transform="rotate(-90 75 75)"
            />
          );
        })}
        <text
          x={75}
          y={72}
          textAnchor="middle"
          className="fill-slate-900 dark:fill-slate-100 text-lg font-bold tabular-nums font-display"
        >
          {segments.reduce((s, x) => s + x.count, 0)}
        </text>
        <text
          x={75}
          y={89}
          textAnchor="middle"
          className="fill-slate-500 dark:fill-slate-400 text-[10px]"
        >
          KPI Cycles
        </text>
      </svg>

      <div className="flex-1 w-full space-y-2.5 text-xs">
        {segments.map((seg) => {
          const share = Math.round((seg.count / total) * 100);
          return (
            <div key={seg.label} className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2 min-w-0">
                <span
                  className="w-2.5 h-2.5 rounded-sm shrink-0"
                  style={{ backgroundColor: seg.color }}
                />
                <span className="text-slate-700 dark:text-slate-200 truncate">{seg.label}</span>
              </div>
              <div className="font-mono tabular-nums text-slate-900 dark:text-slate-100 font-semibold shrink-0">
                {seg.count}{' '}
                <span className="text-slate-400 font-normal">({share}%)</span>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}

export function RiskMatrixGrid({
  risks,
  onSelectCell,
}: {
  risks: StrategicRisk[];
  onSelectCell: (likelihood: number, impact: number, matching: StrategicRisk[]) => void;
}) {
  return (
    <div className="grid grid-cols-[34px_repeat(5,minmax(44px,1fr))] gap-1.5" role="grid" aria-label="5 by 5 risk exposure matrix">
      {[5, 4, 3, 2, 1].map((l) => (
        <React.Fragment key={l}>
          <div className="flex items-center justify-center text-[11px] font-bold text-slate-500 dark:text-slate-400 font-mono">
            L{l}
          </div>
          {[1, 2, 3, 4, 5].map((imp) => {
            const score = l * imp;
            const matching = risks.filter((r) => r.likelihood === l && r.impact === imp);
            const tone =
              score >= 15
                ? 'bg-red-100 text-red-900 border-red-200 dark:bg-red-950/55 dark:text-red-200 dark:border-red-900/60'
                : score >= 10
                ? 'bg-orange-100 text-orange-900 border-orange-200 dark:bg-orange-950/50 dark:text-orange-200 dark:border-orange-900/60'
                : score >= 5
                ? 'bg-amber-100 text-amber-900 border-amber-200 dark:bg-amber-950/45 dark:text-amber-200 dark:border-amber-900/60'
                : 'bg-emerald-100 text-emerald-900 border-emerald-200 dark:bg-emerald-950/45 dark:text-emerald-200 dark:border-emerald-900/60';

            return (
              <button
                key={`${l}-${imp}`}
                type="button"
                onClick={() => onSelectCell(l, imp, matching)}
                title={`Likelihood ${l} × Impact ${imp} = ${score} (${matching.length} risks)`}
                className={`min-h-[48px] rounded-lg border px-1 py-1.5 flex flex-col items-center justify-center transition-transform hover:scale-[1.03] cursor-pointer ${tone}`}
              >
                <span className="text-xs font-bold font-mono tabular-nums">{score}</span>
                <span className="text-[10px] opacity-85 tabular-nums">
                  {matching.length > 0 ? `${matching.length} risk${matching.length > 1 ? 's' : ''}` : '0'}
                </span>
              </button>
            );
          })}
        </React.Fragment>
      ))}
      <div />
      {[1, 2, 3, 4, 5].map((imp) => (
        <div
          key={`i-${imp}`}
          className="text-center text-[11px] font-bold text-slate-500 dark:text-slate-400 font-mono pt-1"
        >
          I{imp}
        </div>
      ))}
    </div>
  );
}
