import React, { useEffect, useRef, useState } from 'react';
import {
  Check,
  ChevronDown,
  FileSpreadsheet,
  FileText,
  Printer,
} from 'lucide-react';
import {
  exportExecutiveExcel,
  exportExecutivePdf,
  type ExecutiveReportScope,
} from '../../utils/executiveExport';
import type { CascadedGoalNode } from '../../data/goalAlignmentData';
import type { ExecutiveDataset, PlanningCycle } from '../../types/epms';

interface DevExpressExportToolbarProps {
  defaultScope?: ExecutiveReportScope;
  cycle?: PlanningCycle;
  periodLabel?: string;
  dataset?: ExecutiveDataset;
  cascadeNodes?: CascadedGoalNode[];
  showPrint?: boolean;
  onExported?: (message: string) => void;
}

const SCOPE_OPTIONS: { id: ExecutiveReportScope; label: string; desc: string }[] = [
  {
    id: 'full',
    label: 'Full Executive Pack',
    desc: 'Balanced Scorecard + 6-Tier Cascaded Metrics',
  },
  {
    id: 'scorecard',
    label: 'Balanced Scorecard Only',
    desc: 'KPIs, Perspective Quarters, Units & Risks',
  },
  {
    id: 'cascade',
    label: 'Cascaded Metrics Only',
    desc: 'Company → DG → DDG → ICT → Network → Individual',
  },
];

export function DevExpressExportToolbar({
  defaultScope = 'full',
  cycle,
  periodLabel,
  dataset,
  cascadeNodes,
  showPrint = true,
  onExported,
}: DevExpressExportToolbarProps) {
  const [scope, setScope] = useState<ExecutiveReportScope>(defaultScope);
  const [menuOpen, setMenuOpen] = useState(false);
  const [lastExport, setLastExport] = useState<string | null>(null);
  const containerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    function handleOutsideClick(e: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setMenuOpen(false);
      }
    }
    document.addEventListener('mousedown', handleOutsideClick);
    return () => document.removeEventListener('mousedown', handleOutsideClick);
  }, []);

  function runExport(format: 'pdf' | 'xlsx', chosenScope: ExecutiveReportScope = scope) {
    const payload = {
      scope: chosenScope,
      cycle,
      periodLabel,
      dataset,
      cascadeNodes,
    };
    const file =
      format === 'pdf' ? exportExecutivePdf(payload) : exportExecutiveExcel(payload);
    setMenuOpen(false);
    setLastExport(file);
    onExported?.(`Generated ${file}`);
  }

  const activeScopeMeta =
    SCOPE_OPTIONS.find((s) => s.id === scope) ?? SCOPE_OPTIONS[0];

  return (
    <div
      ref={containerRef}
      role="toolbar"
      aria-label="DevExpress Executive Export Toolbar"
      className="relative inline-flex flex-wrap items-center rounded-lg border border-[#d0d7de] dark:border-slate-700 bg-white dark:bg-[#131b24] shadow-xs divide-x divide-[#eaeef2] dark:divide-slate-700 no-print"
    >
      {/* Scope Selector (DevExtreme dxDropDownButton style) */}
      <div className="relative">
        <button
          type="button"
          onClick={() => setMenuOpen((o) => !o)}
          className="inline-flex items-center gap-1.5 px-2.5 py-1.5 text-xs font-medium text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800/70 rounded-l-lg cursor-pointer whitespace-nowrap"
          title="Select report dataset scope"
        >
          <span className="text-[10.5px] uppercase tracking-wider font-semibold text-slate-400 dark:text-slate-500">
            Pack:
          </span>
          <span className="font-semibold text-slate-800 dark:text-slate-100">
            {activeScopeMeta.label}
          </span>
          <ChevronDown className="w-3.5 h-3.5 text-slate-400" />
        </button>

        {menuOpen && (
          <div className="absolute right-0 sm:left-0 mt-1.5 w-72 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] shadow-xl z-40 py-1">
            <div className="px-3 py-1.5 text-[10.5px] font-bold uppercase tracking-wider text-slate-400 border-b border-slate-100 dark:border-slate-800">
              DevExpress Report Scope
            </div>
            {SCOPE_OPTIONS.map((opt) => (
              <button
                key={opt.id}
                type="button"
                onClick={() => {
                  setScope(opt.id);
                  setMenuOpen(false);
                }}
                className="w-full text-left px-3 py-2 flex items-start justify-between gap-2 hover:bg-slate-50 dark:hover:bg-slate-800/60 cursor-pointer"
              >
                <div>
                  <div className="text-xs font-semibold text-slate-800 dark:text-slate-100">
                    {opt.label}
                  </div>
                  <div className="text-[11px] text-slate-500 dark:text-slate-400">
                    {opt.desc}
                  </div>
                </div>
                {scope === opt.id && (
                  <Check className="w-3.5 h-3.5 text-[#16a34a] shrink-0 mt-0.5" />
                )}
              </button>
            ))}
            <div className="mt-1 pt-1 border-t border-slate-100 dark:border-slate-800 px-3 py-1.5 flex items-center justify-between gap-2">
              <button
                type="button"
                onClick={() => runExport('xlsx', scope)}
                className="text-[11px] font-semibold text-[#15803d] dark:text-emerald-400 hover:underline cursor-pointer"
              >
                Quick .xlsx
              </button>
              <button
                type="button"
                onClick={() => runExport('pdf', scope)}
                className="text-[11px] font-semibold text-[#15803d] dark:text-emerald-400 hover:underline cursor-pointer"
              >
                Quick .pdf
              </button>
            </div>
          </div>
        )}
      </div>

      {/* Export Excel (.xlsx) button */}
      <button
        type="button"
        onClick={() => runExport('xlsx', scope)}
        className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold text-[#15803d] dark:text-emerald-300 hover:bg-[#ecfdf5] dark:hover:bg-emerald-950/40 cursor-pointer whitespace-nowrap"
        title="Export selected report pack to Microsoft Excel (.xlsx)"
      >
        <FileSpreadsheet className="w-3.5 h-3.5" />
        <span>Export Excel</span>
      </button>

      {/* Export PDF button */}
      <button
        type="button"
        onClick={() => runExport('pdf', scope)}
        className={`inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-semibold bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer whitespace-nowrap ${
          showPrint ? '' : 'rounded-r-lg'
        }`}
        title="Generate executive PDF report"
      >
        <FileText className="w-3.5 h-3.5" />
        <span>Export PDF</span>
      </button>

      {showPrint && (
        <button
          type="button"
          onClick={() => window.print()}
          className="inline-flex items-center gap-1.5 px-2.5 py-1.5 text-xs font-medium text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800/70 rounded-r-lg cursor-pointer whitespace-nowrap"
          title="Print formatted view"
        >
          <Printer className="w-3.5 h-3.5" />
          <span>Print</span>
        </button>
      )}

      {lastExport && (
        <span className="sr-only" role="status">
          Downloaded {lastExport}
        </span>
      )}
    </div>
  );
}
