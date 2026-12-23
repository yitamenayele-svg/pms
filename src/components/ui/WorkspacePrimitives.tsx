import React, { useEffect, useMemo, useState } from 'react';
import {
  AlertCircle,
  AlertTriangle,
  ArrowDown,
  ArrowUp,
  CheckCircle2,
  Clock3,
  Download,
  Pencil,
  Plus,
  Search,
  Trash2,
  X,
  XCircle,
} from 'lucide-react';

export function exportRowsToCsv<T extends Record<string, unknown>>(
  rows: T[],
  filename: string
): void {
  if (!rows.length) return;
  const keys = Object.keys(rows[0]);
  const csv = [
    keys.join(','),
    ...rows.map((row) =>
      keys
        .map((k) => {
          const v = row[k];
          return v == null ? '' : `"${String(v).replace(/"/g, '""')}"`;
        })
        .join(',')
    ),
  ].join('\n');
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename.endsWith('.csv') ? filename : `${filename}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}

/**
 * Semantic text + icon status indicator (zero pill capsules).
 */
export function StatusText({ status }: { status: string }) {
  const normalized = String(status || 'DRAFT').toUpperCase();
  const isPositive = [
    'ACTIVE',
    'APPROVED',
    'VERIFIED',
    'COMPLETED',
    'FINALIZED',
    'ON_TRACK',
    'HEALTHY',
    'CLOSED',
    'PASS',
    'VALID',
    'READY_NOW',
    'SUCCEEDED',
    'ENABLED',
    'GRANTED',
  ].includes(normalized);
  const isWarning = [
    'DRAFT',
    'OPEN',
    'IN_PROGRESS',
    'PENDING',
    'SUBMITTED',
    'UNDER_REVIEW',
    'REVISION_REQUIRED',
    'VARIANCE_NOTE',
    'MITIGATING',
    'AT_RISK',
    'MODERATE',
    'RETURNED',
    'MONITORED',
    'EMERGING',
    'ONE_TO_TWO_YRS',
    'MASKED',
    'READ_ONLY',
  ].includes(normalized);
  const isCritical = [
    'REJECTED',
    'BLOCKED',
    'OFF_TRACK',
    'OVERDUE',
    'CRITICAL',
    'HIGH',
    'FAILED',
    'LOCKED',
    'FAIL',
    'INACTIVE',
    'REVOKED',
    'HIDDEN',
    'EXPIRED',
  ].includes(normalized);

  if (isPositive) {
    return (
      <span className="inline-flex items-center gap-1.5 text-xs font-semibold tracking-tight text-emerald-700 dark:text-emerald-400 whitespace-nowrap">
        <CheckCircle2 className="w-3.5 h-3.5 shrink-0" aria-hidden="true" />
        <span>{normalized.replaceAll('_', ' ')}</span>
      </span>
    );
  }
  if (isCritical) {
    return (
      <span className="inline-flex items-center gap-1.5 text-xs font-semibold tracking-tight text-red-700 dark:text-red-400 whitespace-nowrap">
        <XCircle className="w-3.5 h-3.5 shrink-0" aria-hidden="true" />
        <span>{normalized.replaceAll('_', ' ')}</span>
      </span>
    );
  }
  if (isWarning) {
    return (
      <span className="inline-flex items-center gap-1.5 text-xs font-semibold tracking-tight text-amber-700 dark:text-amber-400 whitespace-nowrap">
        <Clock3 className="w-3.5 h-3.5 shrink-0" aria-hidden="true" />
        <span>{normalized.replaceAll('_', ' ')}</span>
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1.5 text-xs font-semibold tracking-tight text-slate-600 dark:text-slate-400 whitespace-nowrap">
      <AlertCircle className="w-3.5 h-3.5 shrink-0" aria-hidden="true" />
      <span>{normalized.replaceAll('_', ' ')}</span>
    </span>
  );
}

export function ScoreValue({ value, suffix = '%' }: { value: number | null | undefined; suffix?: string }) {
  if (value == null || Number.isNaN(value)) {
    return <span className="text-slate-400 tabular-nums">—</span>;
  }
  const color =
    value >= 85
      ? 'text-emerald-700 dark:text-emerald-400'
      : value >= 70
      ? 'text-amber-700 dark:text-amber-400'
      : 'text-red-700 dark:text-red-400';

  return (
    <span className={`font-mono font-semibold text-xs tabular-nums ${color}`}>
      {value.toFixed(1)}
      {suffix}
    </span>
  );
}

export function Panel({
  title,
  subtitle,
  action,
  children,
  className = '',
}: {
  title: string;
  subtitle?: string;
  action?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <section
      className={`bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-4 sm:p-5 ${className}`}
    >
      <div className="flex flex-wrap items-start justify-between gap-3 mb-4">
        <div>
          <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
            {title}
          </h3>
          {subtitle && (
            <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">{subtitle}</p>
          )}
        </div>
        {action && <div className="shrink-0 flex flex-wrap items-center gap-2">{action}</div>}
      </div>
      {children}
    </section>
  );
}

export interface TabItem {
  id: string;
  label: string;
  count?: number | string;
  icon?: React.ReactNode;
}

export function TabBar({
  tabs,
  activeId,
  onChange,
  rightSlot,
}: {
  tabs: TabItem[];
  activeId: string;
  onChange: (id: string) => void;
  rightSlot?: React.ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 dark:border-slate-800 mb-5">
      <div className="flex flex-wrap items-center gap-1 -mb-px" role="tablist">
        {tabs.map((tab) => {
          const active = tab.id === activeId;
          return (
            <button
              key={tab.id}
              type="button"
              role="tab"
              aria-selected={active}
              onClick={() => onChange(tab.id)}
              className={`inline-flex items-center gap-2 px-3.5 py-2.5 text-xs sm:text-[13px] font-semibold border-b-2 transition-colors whitespace-nowrap shrink-0 cursor-pointer ${
                active
                  ? 'border-[#16a34a] text-[#15803d] dark:border-emerald-400 dark:text-emerald-300'
                  : 'border-transparent text-slate-500 dark:text-slate-400 hover:text-slate-800 dark:hover:text-slate-200 hover:border-slate-300 dark:hover:border-slate-700'
              }`}
            >
              {tab.icon}
              <span>{tab.label}</span>
              {tab.count !== undefined && (
                <span
                  className={`font-mono text-[11px] px-1.5 py-0.5 rounded ${
                    active
                      ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300'
                      : 'bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300'
                  }`}
                >
                  {tab.count}
                </span>
              )}
            </button>
          );
        })}
      </div>
      {rightSlot && <div className="pb-2 flex items-center gap-2">{rightSlot}</div>}
    </div>
  );
}

export function ToastBanner({
  message,
  tone = 'success',
  onDismiss,
}: {
  message: string | null;
  tone?: 'success' | 'warning' | 'error';
  onDismiss?: () => void;
}) {
  if (!message) return null;
  const styles = {
    success:
      'border-emerald-300 dark:border-emerald-800 bg-emerald-50/80 dark:bg-emerald-950/35 text-emerald-900 dark:text-emerald-200',
    warning:
      'border-amber-300 dark:border-amber-800 bg-amber-50/80 dark:bg-amber-950/35 text-amber-900 dark:text-amber-200',
    error:
      'border-red-300 dark:border-red-800 bg-red-50/80 dark:bg-red-950/35 text-red-900 dark:text-red-200',
  }[tone];

  return (
    <div className={`mb-4 px-3.5 py-2.5 rounded-xl border flex items-center justify-between gap-3 text-xs ${styles}`}>
      <div className="flex items-center gap-2">
        {tone === 'success' ? (
          <CheckCircle2 className="w-4 h-4 shrink-0" />
        ) : (
          <AlertTriangle className="w-4 h-4 shrink-0" />
        )}
        <span className="font-medium">{message}</span>
      </div>
      {onDismiss && (
        <button
          type="button"
          onClick={onDismiss}
          className="p-1 rounded hover:bg-black/5 dark:hover:bg-white/10 cursor-pointer"
          aria-label="Dismiss notification"
        >
          <X className="w-3.5 h-3.5" />
        </button>
      )}
    </div>
  );
}

export function PrimaryButton({
  children,
  onClick,
  type = 'button',
  disabled = false,
  className = '',
}: {
  children: React.ReactNode;
  onClick?: () => void;
  type?: 'button' | 'submit';
  disabled?: boolean;
  className?: string;
}) {
  return (
    <button
      type={type}
      disabled={disabled}
      onClick={onClick}
      className={`inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold bg-[#16a34a] text-white rounded-lg hover:bg-[#15803d] disabled:opacity-45 disabled:cursor-not-allowed cursor-pointer whitespace-nowrap shrink-0 transition-colors ${className}`}
    >
      {children}
    </button>
  );
}

export function SecondaryButton({
  children,
  onClick,
  type = 'button',
  disabled = false,
  className = '',
}: {
  children: React.ReactNode;
  onClick?: () => void;
  type?: 'button' | 'submit';
  disabled?: boolean;
  className?: string;
}) {
  return (
    <button
      type={type}
      disabled={disabled}
      onClick={onClick}
      className={`inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium bg-white dark:bg-[#0d141c] text-slate-700 dark:text-slate-200 border border-slate-200 dark:border-slate-700 rounded-lg hover:border-[#16a34a] dark:hover:border-emerald-400 disabled:opacity-45 disabled:cursor-not-allowed cursor-pointer whitespace-nowrap shrink-0 transition-colors ${className}`}
    >
      {children}
    </button>
  );
}

export function CrudToolbar({
  createLabel,
  onCreate,
  extraActions,
}: {
  createLabel?: string;
  onCreate?: () => void;
  extraActions?: React.ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-center gap-2 shrink-0">
      {extraActions}
      {createLabel && onCreate && (
        <PrimaryButton onClick={onCreate}>
          <Plus className="w-3.5 h-3.5" aria-hidden="true" />
          <span>{createLabel}</span>
        </PrimaryButton>
      )}
    </div>
  );
}

export function RowActions({
  onEdit,
  onDelete,
  deleteDisabled = false,
  editLabel = 'Edit',
  deleteLabel = 'Delete',
  extra,
}: {
  onEdit?: () => void;
  onDelete?: () => void;
  deleteDisabled?: boolean;
  editLabel?: string;
  deleteLabel?: string;
  extra?: React.ReactNode;
}) {
  return (
    <div className="inline-flex items-center gap-1.5 whitespace-nowrap" onClick={(e) => e.stopPropagation()}>
      {extra}
      {onEdit && (
        <button
          type="button"
          onClick={onEdit}
          title={editLabel}
          className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 hover:border-[#16a34a] hover:text-[#15803d] dark:hover:text-emerald-400 cursor-pointer whitespace-nowrap"
        >
          <Pencil className="w-3 h-3" aria-hidden="true" />
          <span>{editLabel}</span>
        </button>
      )}
      {onDelete && (
        <button
          type="button"
          disabled={deleteDisabled}
          onClick={onDelete}
          title={deleteLabel}
          className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 text-red-700 dark:text-red-400 hover:border-red-500 disabled:opacity-40 disabled:cursor-not-allowed cursor-pointer whitespace-nowrap"
        >
          <Trash2 className="w-3 h-3" aria-hidden="true" />
          <span>{deleteLabel}</span>
        </button>
      )}
    </div>
  );
}

export function FormField({
  label,
  hint,
  required,
  children,
  className = '',
}: {
  label: string;
  hint?: string;
  required?: boolean;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={className}>
      <label className="block text-xs font-semibold text-slate-700 dark:text-slate-200 mb-1">
        {label}
        {required && <span className="text-red-600 ml-0.5">*</span>}
      </label>
      {children}
      {hint && <p className="text-[11px] text-slate-500 dark:text-slate-400 mt-1">{hint}</p>}
    </div>
  );
}

export const INPUT_CLS =
  'w-full px-3 py-2 text-xs rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0d141c] text-slate-900 dark:text-slate-100 focus:outline-none focus:border-[#16a34a] dark:focus:border-emerald-400';

export interface TableColumn<T> {
  key: keyof T | string;
  label: string;
  align?: 'left' | 'right';
  sortValue?: (row: T) => string | number;
  render?: (row: T) => React.ReactNode;
  width?: string;
}

export function DataTable<T extends { id: string }>({
  rows,
  columns,
  searchPlaceholder = 'Filter rows…',
  exportFilename,
  onRowClick,
  emptyMessage = 'No records match the active filter criteria.',
  filters,
}: {
  rows: T[];
  columns: TableColumn<T>[];
  searchPlaceholder?: string;
  exportFilename?: string;
  onRowClick?: (row: T) => void;
  emptyMessage?: string;
  filters?: React.ReactNode;
}) {
  const [query, setQuery] = useState('');
  const [sortKey, setSortKey] = useState<string | null>(null);
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('desc');

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    const list = q
      ? rows.filter((r) =>
          Object.values(r).some((v) => v != null && String(v).toLowerCase().includes(q))
        )
      : rows;

    if (!sortKey) return list;
    const col = columns.find((c) => String(c.key) === sortKey);
    return [...list].sort((a, b) => {
      const av = col?.sortValue ? col.sortValue(a) : (a[sortKey as keyof T] as unknown);
      const bv = col?.sortValue ? col.sortValue(b) : (b[sortKey as keyof T] as unknown);
      if (typeof av === 'number' && typeof bv === 'number') {
        return sortDir === 'asc' ? av - bv : bv - av;
      }
      return sortDir === 'asc'
        ? String(av ?? '').localeCompare(String(bv ?? ''))
        : String(bv ?? '').localeCompare(String(av ?? ''));
    });
  }, [rows, query, sortKey, sortDir, columns]);

  function toggleSort(key: string) {
    if (sortKey === key) {
      setSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortKey(key);
      setSortDir('desc');
    }
  }

  return (
    <div>
      <div className="flex flex-wrap items-center justify-between gap-2.5 mb-3">
        <div className="flex flex-wrap items-center gap-2 flex-1 min-w-[200px]">
          <div className="relative w-full max-w-xs">
            <Search
              className="w-3.5 h-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder={searchPlaceholder}
              className="w-full pl-8 pr-3 py-1.5 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg text-slate-800 dark:text-slate-100 placeholder:text-slate-400 focus:outline-none focus:border-[#16a34a] dark:focus:border-emerald-400"
            />
          </div>
          {filters}
        </div>
        <div className="flex items-center gap-2 shrink-0">
          <span className="text-xs text-slate-500 dark:text-slate-400 tabular-nums">
            {filtered.length} of {rows.length} rows
          </span>
          {exportFilename && (
            <button
              type="button"
              onClick={() => exportRowsToCsv(filtered as unknown as Record<string, unknown>[], exportFilename)}
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 text-xs font-medium text-slate-700 dark:text-slate-200 bg-white dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg hover:border-[#16a34a] dark:hover:border-emerald-400 whitespace-nowrap shrink-0 cursor-pointer transition-colors"
            >
              <Download className="w-3.5 h-3.5" aria-hidden="true" />
              <span>Export CSV</span>
            </button>
          )}
        </div>
      </div>

      <div className="overflow-x-auto border border-slate-200 dark:border-slate-800 rounded-lg">
        <table className="w-full border-collapse text-left text-xs sm:text-[13px]">
          <thead>
            <tr className="bg-slate-50 dark:bg-[#0e151e] border-b border-slate-200 dark:border-slate-800">
              {columns.map((col) => {
                const keyStr = String(col.key);
                const active = sortKey === keyStr;
                return (
                  <th
                    key={keyStr}
                    style={{ width: col.width }}
                    className={`px-3 py-2.5 text-[11px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400 select-none ${
                      col.align === 'right' ? 'text-right' : 'text-left'
                    }`}
                  >
                    <button
                      type="button"
                      onClick={() => toggleSort(keyStr)}
                      className={`inline-flex items-center gap-1 hover:text-slate-800 dark:hover:text-slate-200 cursor-pointer ${
                        col.align === 'right' ? 'flex-row-reverse' : ''
                      }`}
                    >
                      <span>{col.label}</span>
                      {active &&
                        (sortDir === 'asc' ? (
                          <ArrowUp className="w-3 h-3 text-[#16a34a] dark:text-emerald-400" />
                        ) : (
                          <ArrowDown className="w-3 h-3 text-[#16a34a] dark:text-emerald-400" />
                        ))}
                    </button>
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100 dark:divide-slate-800/80">
            {filtered.length === 0 ? (
              <tr>
                <td colSpan={columns.length} className="px-4 py-8 text-center text-slate-500 dark:text-slate-400">
                  {emptyMessage}
                </td>
              </tr>
            ) : (
              filtered.map((row) => (
                <tr
                  key={row.id}
                  onClick={onRowClick ? () => onRowClick(row) : undefined}
                  className={`transition-colors ${
                    onRowClick
                      ? 'cursor-pointer hover:bg-emerald-50/60 dark:hover:bg-emerald-950/20'
                      : 'hover:bg-slate-50/80 dark:hover:bg-slate-800/30'
                  }`}
                >
                  {columns.map((col) => (
                    <td
                      key={String(col.key)}
                      className={`px-3 py-2.5 text-slate-700 dark:text-slate-200 ${
                        col.align === 'right' ? 'text-right tabular-nums' : 'text-left'
                      }`}
                    >
                      {col.render
                        ? col.render(row)
                        : String(row[col.key as keyof T] ?? '—')}
                    </td>
                  ))}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function ModalDialog({
  open,
  title,
  subtitle,
  onClose,
  children,
  maxWidth = 'max-w-2xl',
}: {
  open: boolean;
  title: string;
  subtitle?: string;
  onClose: () => void;
  children: React.ReactNode;
  maxWidth?: string;
}) {
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);

  if (!open) return null;

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-slate-950/55 backdrop-blur-[2px]"
      role="dialog"
      aria-modal="true"
      aria-label={title}
      onClick={onClose}
    >
      <div
        className={`w-full ${maxWidth} bg-white dark:bg-[#131b24] border border-slate-200 dark:border-slate-700 rounded-xl shadow-2xl overflow-hidden`}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-4 px-5 py-4 border-b border-slate-200 dark:border-slate-800">
          <div>
            <h3 className="text-base font-semibold text-slate-900 dark:text-slate-100">{title}</h3>
            {subtitle && (
              <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">{subtitle}</p>
            )}
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="p-1.5 rounded-lg text-slate-500 hover:text-slate-900 dark:hover:text-slate-100 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>
        <div className="p-5 max-h-[78vh] overflow-y-auto epms-scroll">{children}</div>
      </div>
    </div>
  );
}

export function ConfirmDialog({
  open,
  title,
  message,
  confirmLabel = 'Confirm Delete',
  tone = 'danger',
  onCancel,
  onConfirm,
}: {
  open: boolean;
  title: string;
  message: string;
  confirmLabel?: string;
  tone?: 'danger' | 'primary';
  onCancel: () => void;
  onConfirm: () => void;
}) {
  return (
    <ModalDialog open={open} title={title} onClose={onCancel} maxWidth="max-w-md">
      <div className="space-y-4">
        <p className="text-xs sm:text-[13px] text-slate-600 dark:text-slate-300 leading-relaxed">
          {message}
        </p>
        <div className="flex justify-end gap-2 pt-2">
          <SecondaryButton onClick={onCancel}>Cancel</SecondaryButton>
          <button
            type="button"
            onClick={onConfirm}
            className={`px-3.5 py-1.5 text-xs font-semibold rounded-lg text-white cursor-pointer whitespace-nowrap ${
              tone === 'danger'
                ? 'bg-red-600 hover:bg-red-700'
                : 'bg-[#16a34a] hover:bg-[#15803d]'
            }`}
          >
            {confirmLabel}
          </button>
        </div>
      </div>
    </ModalDialog>
  );
}
