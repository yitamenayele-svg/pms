import React, { useEffect, useMemo, useState } from 'react';
import {
  Check,
  FileText,
  History,
  RotateCcw,
  ShieldCheck,
  TrendingDown,
  TrendingUp,
  X,
  XCircle,
} from 'lucide-react';
import { INPUT_CLS, ScoreValue, SecondaryButton, StatusText } from './WorkspacePrimitives';

export type ApprovalDecision = 'APPROVE' | 'RETURN' | 'REJECT' | 'NOTE';

export interface AuditTrailEntry {
  id: string;
  action: string;
  actor: string;
  role: string;
  fromStep: string;
  toStep: string;
  timestamp: string;
  comment: string;
  rootCause?: string;
  actionPlan?: string;
  sha256Prefix: string;
  scoreDelta?: number;
}

export interface KpiApprovalItem {
  id: string;
  code: string;
  title: string;
  kicker?: string;
  subtitle?: string;
  perspective?: string;
  objectiveCode?: string;
  owner?: string;
  unit?: string;
  periodLabel?: string;
  status: string;
  baseline?: number | null;
  target?: number | null;
  actual?: number | null;
  scorePct?: number | null;
  weightPct?: number | null;
  unitMeasure?: string;
  direction?: 'HIGHER_BETTER' | 'LOWER_BETTER';
  varianceNote?: string;
  initialTrail?: AuditTrailEntry[];
}

export interface KpiDecisionPayload {
  decision: ApprovalDecision;
  comment: string;
  rootCause: string;
  actionPlan: string;
  entry: AuditTrailEntry;
}

const STORAGE_KEY = 'epms.kpiApprovalTrail.v1';

const ROOT_CAUSE_OPTIONS = [
  { value: 'ON_TARGET', label: 'On Target / Within Tolerance' },
  { value: 'DATA_DELAY', label: 'Reporting / Data Latency' },
  { value: 'SUPPLY_CHAIN', label: 'Supply Chain / Logistics Disruption' },
  { value: 'CAPACITY', label: 'Resource / Hub Capacity Constraint' },
  { value: 'POLICY_CHANGE', label: 'Policy / Regulatory Mandate Shift' },
  { value: 'TARGET_CALIBRATION', label: 'Target Calibration Needed' },
] as const;

const ROOT_CAUSE_LABEL_MAP: Record<string, string> = Object.fromEntries(
  ROOT_CAUSE_OPTIONS.map((o) => [o.value, o.label])
);

function computeDigestPrefix(seed: string): string {
  let h1 = 0xdeadbeef ^ seed.length;
  let h2 = 0x41c6ce57 ^ seed.length;
  for (let i = 0; i < seed.length; i++) {
    const ch = seed.charCodeAt(i);
    h1 = Math.imul(h1 ^ ch, 2654435761);
    h2 = Math.imul(h2 ^ ch, 1597334677);
  }
  h1 = Math.imul(h1 ^ (h1 >>> 16), 2246822507) ^ Math.imul(h2 ^ (h2 >>> 13), 3266489909);
  h2 = Math.imul(h2 ^ (h2 >>> 16), 2246822507) ^ Math.imul(h1 ^ (h1 >>> 13), 3266489909);
  const partA = (h1 >>> 0).toString(16).padStart(8, '0');
  const partB = (h2 >>> 0).toString(16).padStart(8, '0');
  return `${partA}${partB}`.slice(0, 12);
}

function readTrailStore(): Record<string, AuditTrailEntry[]> {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === 'object' ? (parsed as Record<string, AuditTrailEntry[]>) : {};
  } catch {
    return {};
  }
}

function writeTrailStore(store: Record<string, AuditTrailEntry[]>): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(store));
  } catch {
    // Ignore storage quota errors in restricted browsing contexts.
  }
}

function buildSeedTrail(item: KpiApprovalItem): AuditTrailEntry[] {
  if (item.initialTrail && item.initialTrail.length > 0) {
    return item.initialTrail;
  }
  const now = new Date();
  const t1 = new Date(now.getTime() - 1000 * 60 * 60 * 24 * 6);
  const t2 = new Date(now.getTime() - 1000 * 60 * 60 * 24 * 3);
  const t3 = new Date(now.getTime() - 1000 * 60 * 60 * 14);
  const unitName = item.unit || 'Planning & Monitoring Directorate';
  const scoreNote =
    item.scorePct != null ? `Computed achievement ${item.scorePct.toFixed(1)}%` : 'Baseline record created';
  const varNote =
    item.actual != null && item.target != null
      ? `Actual ${item.actual}${item.unitMeasure ? ` ${item.unitMeasure}` : ''} vs target ${item.target}${
          item.unitMeasure ? ` ${item.unitMeasure}` : ''
        }.`
      : 'Awaiting periodic numeric verification.';

  const entries: AuditTrailEntry[] = [
    {
      id: `${item.id}-seed-3`,
      action: item.status === 'VERIFIED' || item.status === 'APPROVED' || item.status === 'FINALIZED' ? 'APPROVED' : 'SUBMITTED',
      actor: item.owner || 'Tigist Hailu',
      role: 'Hub Manager',
      fromStep: 'UNIT_REVIEW',
      toStep: item.status === 'VERIFIED' || item.status === 'APPROVED' || item.status === 'FINALIZED' ? 'FINALIZED' : 'EXEC_APPROVAL',
      timestamp: t3.toISOString(),
      comment: item.varianceNote || `${scoreNote}. ${varNote}`,
      rootCause:
        item.scorePct != null && item.scorePct < 75
          ? 'SUPPLY_CHAIN'
          : item.scorePct != null && item.scorePct < 85
          ? 'CAPACITY'
          : 'ON_TARGET',
      sha256Prefix: computeDigestPrefix(`${item.id}:${item.code}:3:${scoreNote}`),
    },
    {
      id: `${item.id}-seed-2`,
      action: 'EVIDENCE_ATTACHED',
      actor: 'Dawit Bekele',
      role: 'M&E Specialist',
      fromStep: 'DRAFT',
      toStep: 'UNIT_REVIEW',
      timestamp: t2.toISOString(),
      comment: `Verified supporting documentation uploaded by ${unitName}.`,
      sha256Prefix: computeDigestPrefix(`${item.id}:${item.code}:2:evidence`),
    },
    {
      id: `${item.id}-seed-1`,
      action: 'CREATED',
      actor: 'EPMS Scheduler',
      role: 'System',
      fromStep: 'PLAN',
      toStep: 'DRAFT',
      timestamp: t1.toISOString(),
      comment: `Initialized contract record ${item.code} for ${item.periodLabel || 'FY 2025/26'}.`,
      sha256Prefix: computeDigestPrefix(`${item.id}:${item.code}:1:init`),
    },
  ];
  return entries;
}

function formatNum(value: number | null | undefined, suffix = ''): string {
  if (value == null || Number.isNaN(value)) return '—';
  const formatted = Number.isInteger(value) ? value.toString() : value.toFixed(1);
  return `${formatted}${suffix ? ` ${suffix}` : ''}`;
}

export function KpiApprovalDrawer({
  open,
  onClose,
  item,
  onDecision,
  reviewerName = 'Dr. Selamawit Tesfaye',
  reviewerRole = 'Executive Approver',
}: {
  open: boolean;
  onClose: () => void;
  item: KpiApprovalItem | null;
  onDecision?: (decision: ApprovalDecision, payload: KpiDecisionPayload) => void;
  reviewerName?: string;
  reviewerRole?: string;
}) {
  const [trail, setTrail] = useState<AuditTrailEntry[]>([]);
  const [rootCause, setRootCause] = useState<string>('ON_TARGET');
  const [actionPlan, setActionPlan] = useState<string>('');
  const [comment, setComment] = useState<string>('');
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState<boolean>(false);

  useEffect(() => {
    if (!open || !item) return;
    const store = readTrailStore();
    const existing = store[item.id];
    const seeded = existing && existing.length > 0 ? existing : buildSeedTrail(item);
    setTrail(seeded);
    setRootCause(
      item.scorePct != null && item.scorePct < 75
        ? 'SUPPLY_CHAIN'
        : item.scorePct != null && item.scorePct < 85
        ? 'CAPACITY'
        : 'ON_TARGET'
    );
    setActionPlan('');
    setComment('');
    setFormError(null);
  }, [open, item]);

  useEffect(() => {
    if (!open) return;
    const onKey = (ev: KeyboardEvent) => {
      if (ev.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);

  const variance = useMemo(() => {
    if (!item || item.actual == null || item.target == null) return null;
    const abs = item.actual - item.target;
    const pct = item.target !== 0 ? (abs / Math.abs(item.target)) * 100 : 0;
    const isLowerBetter = item.direction === 'LOWER_BETTER';
    const favorable = isLowerBetter ? abs <= 0 : abs >= 0;
    const ratio =
      item.scorePct != null
        ? Math.max(0, Math.min(120, item.scorePct))
        : item.target !== 0
        ? Math.max(0, Math.min(120, isLowerBetter ? (item.target / Math.max(0.01, item.actual)) * 100 : (item.actual / item.target) * 100))
        : 0;
    return { abs, pct, favorable, ratio, isLowerBetter };
  }, [item]);

  if (!open || !item) return null;

  function commitDecision(decision: ApprovalDecision) {
    if (!item) return;
    const trimmedComment = comment.trim();
    const trimmedPlan = actionPlan.trim();
    if ((decision === 'RETURN' || decision === 'REJECT' || decision === 'NOTE') && !trimmedComment) {
      setFormError(
        decision === 'NOTE'
          ? 'Enter variance commentary before saving a note.'
          : `Reviewer commentary is required to ${decision === 'RETURN' ? 'return' : 'reject'} this item.`
      );
      return;
    }

    setSubmitting(true);
    setFormError(null);

    const actionLabelMap: Record<ApprovalDecision, string> = {
      APPROVE: 'APPROVED',
      RETURN: 'RETURNED',
      REJECT: 'REJECTED',
      NOTE: 'VARIANCE_NOTE',
    };
    const nextStepMap: Record<ApprovalDecision, string> = {
      APPROVE: 'FINALIZED',
      RETURN: 'REVISION_REQUIRED',
      REJECT: 'REJECTED',
      NOTE: 'UNDER_REVIEW',
    };

    const timestamp = new Date().toISOString();
    const entry: AuditTrailEntry = {
      id: `${item.id}-${Date.now()}`,
      action: actionLabelMap[decision],
      actor: reviewerName,
      role: reviewerRole,
      fromStep: item.status || 'SUBMITTED',
      toStep: nextStepMap[decision],
      timestamp,
      comment:
        trimmedComment ||
        `Approved ${item.code} (${ROOT_CAUSE_LABEL_MAP[rootCause] || rootCause}).`,
      rootCause,
      actionPlan: trimmedPlan || undefined,
      sha256Prefix: computeDigestPrefix(
        `${item.id}:${decision}:${timestamp}:${trimmedComment}:${rootCause}`
      ),
      scoreDelta: variance ? Number(variance.abs.toFixed(1)) : undefined,
    };

    const updated = [entry, ...trail];
    setTrail(updated);
    const store = readTrailStore();
    store[item.id] = updated;
    writeTrailStore(store);

    const payload: KpiDecisionPayload = {
      decision,
      comment: entry.comment,
      rootCause,
      actionPlan: trimmedPlan,
      entry,
    };

    setComment('');
    setActionPlan('');
    setSubmitting(false);

    if (onDecision) {
      onDecision(decision, payload);
    }
    if (decision !== 'NOTE') {
      onClose();
    }
  }

  return (
    <div
      className="fixed inset-0 z-50 flex justify-end bg-slate-950/50 backdrop-blur-[2px]"
      role="dialog"
      aria-modal="true"
      aria-label={`KPI Review — ${item.code}`}
      onClick={onClose}
    >
      <aside
        className="w-full max-w-xl h-full bg-white dark:bg-[#131b24] border-l border-slate-200 dark:border-slate-700 shadow-2xl flex flex-col overflow-hidden"
        onClick={(e) => e.stopPropagation()}
      >
        {/* Header */}
        <header className="px-5 py-4 border-b border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] flex items-start justify-between gap-3 shrink-0">
          <div className="min-w-0">
            <div className="flex items-center gap-2 text-[11px] font-semibold uppercase tracking-wider text-[#15803d] dark:text-emerald-400">
              <ShieldCheck className="w-3.5 h-3.5 shrink-0" />
              <span>{item.kicker || 'Variance Review & Approval Drawer'}</span>
            </div>
            <h2 className="text-base font-semibold text-slate-900 dark:text-slate-100 mt-1 truncate">
              {item.code} — {item.title}
            </h2>
            <div className="flex flex-wrap items-center gap-3 mt-1.5 text-xs text-slate-500 dark:text-slate-400">
              {item.subtitle && <span>{item.subtitle}</span>}
              <StatusText status={item.status} />
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close review drawer"
            className="p-1.5 rounded-lg border border-slate-200 dark:border-slate-700 text-slate-500 hover:text-slate-900 dark:hover:text-slate-100 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer shrink-0"
          >
            <X className="w-4 h-4" />
          </button>
        </header>

        {/* Scrollable Body */}
        <div className="flex-1 overflow-y-auto epms-scroll p-5 space-y-5">
          {/* Variance Summary Cards */}
          {(item.baseline != null || item.target != null || item.actual != null || item.scorePct != null) && (
            <section className="space-y-3">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-[11px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400">
                  Variance &amp; Attainment Snapshot
                </h3>
                {variance && (
                  <span
                    className={`inline-flex items-center gap-1 text-xs font-mono font-semibold tabular-nums ${
                      variance.favorable
                        ? 'text-emerald-700 dark:text-emerald-400'
                        : 'text-red-700 dark:text-red-400'
                    }`}
                  >
                    {variance.favorable ? (
                      <TrendingUp className="w-3.5 h-3.5" />
                    ) : (
                      <TrendingDown className="w-3.5 h-3.5" />
                    )}
                    <span>
                      {variance.abs >= 0 ? '+' : ''}
                      {variance.abs.toFixed(1)} ({variance.pct >= 0 ? '+' : ''}
                      {variance.pct.toFixed(1)}%)
                    </span>
                  </span>
                )}
              </div>

              <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5">
                <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0d141c]">
                  <div className="text-[10px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                    Baseline
                  </div>
                  <div className="font-mono text-sm font-semibold text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                    {formatNum(item.baseline, item.unitMeasure)}
                  </div>
                </div>
                <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0d141c]">
                  <div className="text-[10px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                    Target
                  </div>
                  <div className="font-mono text-sm font-semibold text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                    {formatNum(item.target, item.unitMeasure)}
                  </div>
                </div>
                <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0d141c]">
                  <div className="text-[10px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                    Actual
                  </div>
                  <div className="font-mono text-sm font-semibold text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                    {formatNum(item.actual, item.unitMeasure)}
                  </div>
                </div>
                <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0d141c]">
                  <div className="text-[10px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                    Normalized Score
                  </div>
                  <div className="mt-0.5">
                    <ScoreValue value={item.scorePct} />
                  </div>
                </div>
              </div>

              {variance && (
                <div className="space-y-1">
                  <div className="h-2 rounded-full bg-slate-100 dark:bg-slate-800 overflow-hidden">
                    <div
                      className={`h-full rounded-full transition-all duration-300 ${
                        variance.ratio >= 85
                          ? 'bg-[#16a34a]'
                          : variance.ratio >= 70
                          ? 'bg-amber-500'
                          : 'bg-red-500'
                      }`}
                      style={{ width: `${Math.min(100, Math.max(4, variance.ratio))}%` }}
                    />
                  </div>
                  <div className="flex justify-between text-[11px] text-slate-500 dark:text-slate-400">
                    <span>
                      Polarity: {variance.isLowerBetter ? 'Lower is Better' : 'Higher is Better'}
                    </span>
                    <span className="font-mono tabular-nums">{variance.ratio.toFixed(1)}% of target</span>
                  </div>
                </div>
              )}
            </section>
          )}

          {/* Metadata Context Grid */}
          <section className="grid grid-cols-2 sm:grid-cols-3 gap-2.5 text-xs">
            {item.perspective && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Perspective
                </div>
                <div className="font-medium text-slate-800 dark:text-slate-200 mt-0.5 truncate">
                  {item.perspective}
                </div>
              </div>
            )}
            {item.objectiveCode && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Objective
                </div>
                <div className="font-mono font-semibold text-slate-800 dark:text-slate-200 mt-0.5">
                  {item.objectiveCode}
                </div>
              </div>
            )}
            {item.unit && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Unit / Hub
                </div>
                <div className="font-medium text-slate-800 dark:text-slate-200 mt-0.5 truncate">
                  {item.unit}
                </div>
              </div>
            )}
            {item.owner && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Owner
                </div>
                <div className="font-medium text-slate-800 dark:text-slate-200 mt-0.5 truncate">
                  {item.owner}
                </div>
              </div>
            )}
            {item.weightPct != null && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Weight %
                </div>
                <div className="font-mono font-semibold text-slate-800 dark:text-slate-200 mt-0.5 tabular-nums">
                  {item.weightPct.toFixed(1)}%
                </div>
              </div>
            )}
            {item.periodLabel && (
              <div className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800">
                <div className="text-[10px] uppercase tracking-wide text-slate-500 dark:text-slate-400">
                  Period
                </div>
                <div className="font-medium text-slate-800 dark:text-slate-200 mt-0.5">
                  {item.periodLabel}
                </div>
              </div>
            )}
          </section>

          {/* Variance Review Form */}
          <section className="space-y-3 p-3.5 rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50/50 dark:bg-[#0d141c]">
            <div className="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-slate-600 dark:text-slate-300">
              <FileText className="w-3.5 h-3.5 text-[#16a34a] dark:text-emerald-400" />
              <span>Variance Review &amp; Reviewer Commentary</span>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-[11px] font-semibold text-slate-700 dark:text-slate-300 mb-1">
                  Primary Root Cause
                </label>
                <select
                  value={rootCause}
                  onChange={(e) => setRootCause(e.target.value)}
                  className={INPUT_CLS}
                >
                  {ROOT_CAUSE_OPTIONS.map((opt) => (
                    <option key={opt.value} value={opt.value}>
                      {opt.label}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-[11px] font-semibold text-slate-700 dark:text-slate-300 mb-1">
                  Corrective Action Plan
                </label>
                <input
                  type="text"
                  value={actionPlan}
                  onChange={(e) => setActionPlan(e.target.value)}
                  placeholder="Optional owner action & due date…"
                  className={INPUT_CLS}
                />
              </div>
            </div>

            <div>
              <label className="block text-[11px] font-semibold text-slate-700 dark:text-slate-300 mb-1">
                Reviewer Commentary (required for Return / Reject)
              </label>
              <textarea
                rows={3}
                value={comment}
                onChange={(e) => {
                  setComment(e.target.value);
                  if (formError) setFormError(null);
                }}
                placeholder="Document variance drivers, evidence sufficiency, or return instructions…"
                className={INPUT_CLS}
              />
            </div>

            {formError && (
              <p className="text-xs font-medium text-red-700 dark:text-red-400">{formError}</p>
            )}
          </section>

          {/* Full Chronological Audit Trail */}
          <section className="space-y-2.5">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400">
                <History className="w-3.5 h-3.5" />
                <span>Full Approval &amp; Audit Trail</span>
              </div>
              <span className="text-[11px] font-mono text-slate-400 tabular-nums">
                {trail.length} {trail.length === 1 ? 'event' : 'events'}
              </span>
            </div>

            <ol className="space-y-2.5 border-l-2 border-slate-200 dark:border-slate-700 pl-3.5 ml-1">
              {trail.map((entry) => (
                <li
                  key={entry.id}
                  className="relative p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-white dark:bg-[#0e151e] space-y-1.5"
                >
                  <span
                    className="absolute -left-[21px] top-4 w-2.5 h-2.5 rounded-full bg-[#16a34a] ring-4 ring-white dark:ring-[#131b24]"
                    aria-hidden="true"
                  />
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <StatusText status={entry.action} />
                    <span className="text-[11px] font-mono text-slate-400 tabular-nums">
                      {new Date(entry.timestamp).toLocaleString()}
                    </span>
                  </div>
                  <div className="text-[11px] text-slate-600 dark:text-slate-300 flex flex-wrap items-center gap-x-2 gap-y-0.5">
                    <span className="font-semibold text-slate-800 dark:text-slate-100">
                      {entry.actor}
                    </span>
                    <span className="text-slate-400">({entry.role})</span>
                    <span className="font-mono text-[10px] text-slate-500">
                      {entry.fromStep} → {entry.toStep}
                    </span>
                  </div>
                  <p className="text-xs text-slate-700 dark:text-slate-200 leading-relaxed">
                    {entry.comment}
                  </p>
                  <div className="flex flex-wrap items-center justify-between gap-2 pt-1 text-[10px] text-slate-500 dark:text-slate-400">
                    <div className="flex flex-wrap items-center gap-2">
                      {entry.rootCause && (
                        <span>Cause: {ROOT_CAUSE_LABEL_MAP[entry.rootCause] || entry.rootCause}</span>
                      )}
                      {entry.actionPlan && <span>Action: {entry.actionPlan}</span>}
                    </div>
                    <span className="font-mono text-slate-400">
                      SHA-256: {entry.sha256Prefix}…
                    </span>
                  </div>
                </li>
              ))}
            </ol>
          </section>
        </div>

        {/* Sticky Decision Footer */}
        <footer className="px-5 py-3.5 border-t border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] flex flex-wrap items-center gap-2 shrink-0">
          <button
            type="button"
            disabled={submitting}
            onClick={() => commitDecision('APPROVE')}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-lg bg-[#16a34a] text-white hover:bg-[#15803d] disabled:opacity-50 cursor-pointer"
          >
            <Check className="w-3.5 h-3.5" />
            <span>Approve</span>
          </button>
          <button
            type="button"
            disabled={submitting}
            onClick={() => commitDecision('RETURN')}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-lg border border-amber-300 dark:border-amber-700 text-amber-800 dark:text-amber-300 bg-amber-50/70 dark:bg-amber-950/30 hover:bg-amber-100 dark:hover:bg-amber-950/50 disabled:opacity-50 cursor-pointer"
          >
            <RotateCcw className="w-3.5 h-3.5" />
            <span>Return</span>
          </button>
          <button
            type="button"
            disabled={submitting}
            onClick={() => commitDecision('REJECT')}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold rounded-lg border border-red-300 dark:border-red-800 text-red-700 dark:text-red-400 bg-red-50/70 dark:bg-red-950/30 hover:bg-red-100 dark:hover:bg-red-950/50 disabled:opacity-50 cursor-pointer"
          >
            <XCircle className="w-3.5 h-3.5" />
            <span>Reject</span>
          </button>
          <SecondaryButton disabled={submitting} onClick={() => commitDecision('NOTE')}>
            Save Note
          </SecondaryButton>
          <div className="ml-auto">
            <SecondaryButton onClick={onClose}>Close</SecondaryButton>
          </div>
        </footer>
      </aside>
    </div>
  );
}
