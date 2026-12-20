import { Area, AreaChart, ReferenceLine, Tooltip, YAxis } from 'recharts';
import type { KpiHistoricalLog } from '../../data/epmsViewsData';

interface KpiSparklineCellProps {
  kpiCode: string;
  logs: KpiHistoricalLog[];
  bandColor: string;
  watchFloorPct?: number;
}

export function KpiSparklineCell({
  kpiCode,
  logs,
  bandColor,
  watchFloorPct = 80,
}: KpiSparklineCellProps) {
  const ordered = logs.slice(-6);
  const firstScore = ordered[0]?.scorePct ?? 0;
  const latestScore = ordered[ordered.length - 1]?.scorePct ?? 0;
  const prevScore = ordered.length >= 2 ? ordered[ordered.length - 2].scorePct : latestScore;
  const qoqDelta = Number((latestScore - prevScore).toFixed(1));
  const netSpanDelta = Number((latestScore - firstScore).toFixed(1));

  const minVal = Math.max(
    40,
    Math.floor(Math.min(...ordered.map((d) => d.scorePct), watchFloorPct) - 5)
  );
  const maxVal = Math.min(
    120,
    Math.ceil(Math.max(...ordered.map((d) => d.scorePct), 95) + 4)
  );
  const gradientId = `spark-grad-${kpiCode.replace(/[^a-zA-Z0-9_-]/g, '')}`;

  const qoqTone =
    qoqDelta > 0.2
      ? 'text-emerald-700 dark:text-emerald-400 bg-emerald-50/80 dark:bg-emerald-950/40 border-emerald-200/80 dark:border-emerald-800/70'
      : qoqDelta < -0.2
      ? 'text-red-700 dark:text-red-400 bg-red-50/80 dark:bg-red-950/40 border-red-200/80 dark:border-red-800/70'
      : 'text-slate-600 dark:text-slate-300 bg-slate-100 dark:bg-slate-800 border-slate-200 dark:border-slate-700';

  return (
    <div
      className="flex items-center gap-2 min-w-[178px]"
      onClick={(e) => e.stopPropagation()}
      title={`${ordered.map((d) => `${d.period}: ${d.scorePct.toFixed(1)}%`).join(' · ')}`}
    >
      <div className="shrink-0">
        <AreaChart
          width={108}
          height={32}
          data={ordered}
          margin={{ top: 3, right: 2, left: 2, bottom: 2 }}
        >
          <defs>
            <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
              <stop offset="5%" stopColor={bandColor} stopOpacity={0.34} />
              <stop offset="95%" stopColor={bandColor} stopOpacity={0.02} />
            </linearGradient>
          </defs>
          <YAxis domain={[minVal, maxVal]} hide />
          <ReferenceLine
            y={watchFloorPct}
            stroke="#94a3b8"
            strokeDasharray="2 2"
            strokeOpacity={0.65}
          />
          <Tooltip
            cursor={{ stroke: bandColor, strokeWidth: 1, strokeDasharray: '2 2' }}
            content={({ active, payload }) => {
              if (!active || !payload || !payload.length) return null;
              const point = payload[0].payload as KpiHistoricalLog;
              return (
                <div className="rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] px-2 py-1 shadow-md text-[10.5px] leading-tight z-50">
                  <div className="font-semibold text-slate-700 dark:text-slate-200">
                    {point.period}
                  </div>
                  <div className="font-mono font-bold tabular-nums" style={{ color: bandColor }}>
                    {point.scorePct.toFixed(1)}%
                  </div>
                </div>
              );
            }}
          />
          <Area
            type="monotone"
            dataKey="scorePct"
            stroke={bandColor}
            strokeWidth={1.85}
            fill={`url(#${gradientId})`}
            dot={{ r: 1.5, fill: bandColor, strokeWidth: 0 }}
            activeDot={{ r: 3.2, fill: bandColor, stroke: '#ffffff', strokeWidth: 1 }}
            isAnimationActive={false}
          />
        </AreaChart>
      </div>

      <div className="flex flex-col items-end leading-tight shrink-0">
        <span
          className={`inline-flex items-center px-1.5 py-0.5 rounded border font-mono text-[10px] font-bold tabular-nums ${qoqTone}`}
        >
          {qoqDelta >= 0 ? '+' : ''}
          {qoqDelta.toFixed(1)}p QoQ
        </span>
        <span className="text-[9.5px] font-mono text-slate-400 dark:text-slate-500 mt-0.5 tabular-nums">
          {netSpanDelta >= 0 ? '+' : ''}
          {netSpanDelta.toFixed(1)}p {ordered.length}Q
        </span>
      </div>
    </div>
  );
}
