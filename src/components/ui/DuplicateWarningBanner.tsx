import React from 'react';
import { AlertTriangle, CheckCircle2, ShieldAlert, ArrowUpRight } from 'lucide-react';
import type {
  DuplicateCheckResult,
  DuplicateMatchItem,
} from '../../utils/perspectiveValidation';

interface DuplicateWarningBannerProps {
  entityLabel: 'Objective' | 'KPI';
  result: DuplicateCheckResult;
  onReuse?: (match: DuplicateMatchItem) => void;
  reuseLabel?: string;
}

/**
 * Shared real-time duplicate warning & reuse prompt banner displayed inside
 * Strategy Designer, Executive KPI Matrix, and Strategy Planning forms.
 */
export function DuplicateWarningBanner({
  entityLabel,
  result,
  onReuse,
  reuseLabel,
}: DuplicateWarningBannerProps) {
  if (!result.hasExactDuplicate && !result.hasSimilarMatch) return null;

  const isExact = result.hasExactDuplicate;
  const containerCls = isExact
    ? 'bg-red-50/90 border-red-200 text-red-900 dark:bg-red-950/40 dark:border-red-800/70 dark:text-red-200'
    : 'bg-amber-50/90 border-amber-200 text-amber-900 dark:bg-amber-950/40 dark:border-amber-800/70 dark:text-amber-200';
  const itemCls = isExact
    ? 'bg-white/90 border-red-200/80 dark:bg-[#131b24] dark:border-red-900/60'
    : 'bg-white/90 border-amber-200/80 dark:bg-[#131b24] dark:border-amber-900/60';

  return (
    <div
      role="alert"
      className={`rounded-lg border p-3 text-xs space-y-2 ${containerCls}`}
    >
      <div className="flex items-start gap-2">
        {isExact ? (
          <ShieldAlert className="w-4 h-4 text-red-600 dark:text-red-400 shrink-0 mt-0.5" />
        ) : (
          <AlertTriangle className="w-4 h-4 text-amber-600 dark:text-amber-400 shrink-0 mt-0.5" />
        )}
        <div className="space-y-0.5 min-w-0">
          <div className="font-bold">
            {isExact
              ? `Duplicate ${entityLabel} Detected — Save Blocked`
              : `Similar Organizational ${entityLabel} Found — Consider Reusing`}
          </div>
          <div className="text-[11.5px] opacity-90">
            {isExact
              ? `An existing ${entityLabel.toLowerCase()} with the same code or title already exists under this Balanced Scorecard perspective. Reuse the existing organizational record instead of creating a duplicate.`
              : `To prevent duplicate reporting across Balanced Scorecard perspectives, please reuse an existing ${entityLabel.toLowerCase()} below if it covers the same intent.`}
          </div>
        </div>
      </div>

      <div className="space-y-1.5">
        {result.matches.map((m) => (
          <div
            key={`${m.source ?? 'local'}-${m.id}`}
            className={`rounded-md border px-2.5 py-2 flex flex-wrap items-center justify-between gap-2 ${itemCls}`}
          >
            <div className="min-w-0 flex-1 space-y-0.5">
              <div className="flex flex-wrap items-center gap-1.5">
                <span className="font-mono font-bold text-slate-900 dark:text-slate-100">
                  {m.code}
                </span>
                <span
                  className={`px-1.5 py-0.5 rounded text-[10px] font-bold uppercase ${
                    m.matchReason === 'SIMILAR_TITLE'
                      ? 'bg-amber-100 text-amber-800 dark:bg-amber-900/50 dark:text-amber-300'
                      : 'bg-red-100 text-red-700 dark:bg-red-900/50 dark:text-red-300'
                  }`}
                >
                  {m.matchReason === 'EXACT_CODE'
                    ? 'Exact Code'
                    : m.matchReason === 'EXACT_TITLE'
                    ? 'Exact Name'
                    : `${Math.round(m.similarity * 100)}% Match`}
                </span>
                <span className="text-[10.5px] text-slate-500 dark:text-slate-400">
                  {m.perspectiveLabel}
                </span>
                {m.objectiveCode && (
                  <span className="font-mono text-[10.5px] text-slate-500 dark:text-slate-400">
                    · Obj {m.objectiveCode}
                  </span>
                )}
              </div>
              <div className="text-slate-700 dark:text-slate-200 font-medium truncate">
                {m.title}
              </div>
            </div>
            {onReuse && (
              <button
                type="button"
                onClick={() => onReuse(m)}
                className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white text-[11px] font-semibold cursor-pointer whitespace-nowrap shrink-0"
              >
                <CheckCircle2 className="w-3 h-3" />
                <span>{reuseLabel ?? `Reuse ${m.code}`}</span>
                <ArrowUpRight className="w-3 h-3" />
              </button>
            )}
          </div>
        ))}
      </div>
    </div>
  );
}
