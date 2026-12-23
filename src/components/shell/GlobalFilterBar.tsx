import { Building2, Calendar, Filter, RotateCcw, ShieldAlert } from 'lucide-react';
import {
  DATE_PRESETS,
  useGlobalFilters,
  type DatePreset,
  type RiskSeverityFilter,
} from '../../context/GlobalFilterContext';

const SEVERITY_OPTIONS: Array<{
  id: RiskSeverityFilter;
  label: string;
  activeCls: string;
}> = [
  { id: 'ALL', label: 'All', activeCls: 'bg-slate-900 text-white dark:bg-slate-100 dark:text-slate-900' },
  { id: 'CRITICAL', label: 'Critical', activeCls: 'bg-red-600 text-white' },
  { id: 'HIGH', label: 'High', activeCls: 'bg-orange-500 text-white' },
  { id: 'MODERATE', label: 'Moderate', activeCls: 'bg-amber-500 text-white' },
  { id: 'LOW', label: 'Low', activeCls: 'bg-emerald-600 text-white' },
];

export function GlobalFilterBar() {
  const {
    filters,
    setBusinessUnit,
    setDatePreset,
    setDateRange,
    setRiskSeverity,
    resetFilters,
    activeCount,
    businessUnitOptions,
  } = useGlobalFilters();

  return (
    <div
      role="region"
      aria-label="Global Scorecard Filters"
      className="no-print sticky top-14 z-20 bg-white/95 dark:bg-[#131b24]/95 backdrop-blur border-b border-[#eaeef2] dark:border-[#22303e] px-4 sm:px-6 py-2"
    >
      <div className="max-w-[1600px] mx-auto flex flex-wrap items-center gap-x-3 gap-y-2">
        {/* Label */}
        <div className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400 shrink-0">
          <Filter className="w-3.5 h-3.5 text-[#16a34a] dark:text-emerald-400" />
          <span>Global Filters</span>
          {activeCount > 0 && (
            <span className="ml-0.5 px-1.5 py-0.5 rounded bg-[#ecfdf5] dark:bg-emerald-950/60 text-[#15803d] dark:text-emerald-300 font-mono text-[10px]">
              {activeCount}
            </span>
          )}
        </div>

        <span className="hidden sm:inline-block h-5 w-px bg-slate-200 dark:bg-slate-700" />

        {/* Business Unit */}
        <label className="inline-flex items-center gap-1.5 text-xs text-slate-600 dark:text-slate-300">
          <Building2 className="w-3.5 h-3.5 text-slate-400 shrink-0" />
          <select
            aria-label="Filter scorecards by business unit"
            value={filters.businessUnit}
            onChange={(e) => setBusinessUnit(e.target.value)}
            className="h-7 px-2 text-xs font-medium bg-[#f8fafc] dark:bg-[#0d141c] border border-[#dce3ea] dark:border-slate-700 rounded-md text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a] max-w-[205px]"
          >
            <option value="ALL">All Business Units</option>
            {businessUnitOptions.map((unit) => (
              <option key={unit} value={unit}>
                {unit}
              </option>
            ))}
          </select>
        </label>

        {/* Date Range Preset + From/To */}
        <div className="inline-flex flex-wrap items-center gap-1.5">
          <Calendar className="w-3.5 h-3.5 text-slate-400 shrink-0" />
          <select
            aria-label="Select date range preset"
            value={filters.datePreset}
            onChange={(e) => setDatePreset(e.target.value as DatePreset)}
            className="h-7 px-2 text-xs font-medium bg-[#f8fafc] dark:bg-[#0d141c] border border-[#dce3ea] dark:border-slate-700 rounded-md text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
          >
            {DATE_PRESETS.map((p) => (
              <option key={p.id} value={p.id}>
                {p.label}
              </option>
            ))}
          </select>
          <input
            type="date"
            aria-label="Filter start date"
            value={filters.dateFrom}
            max={filters.dateTo || undefined}
            onChange={(e) => setDateRange(e.target.value, filters.dateTo)}
            className="h-7 px-1.5 text-[11.5px] font-mono bg-[#f8fafc] dark:bg-[#0d141c] border border-[#dce3ea] dark:border-slate-700 rounded-md text-slate-700 dark:text-slate-200 focus:outline-none focus:border-[#16a34a]"
          />
          <span className="text-[11px] text-slate-400">to</span>
          <input
            type="date"
            aria-label="Filter end date"
            value={filters.dateTo}
            min={filters.dateFrom || undefined}
            onChange={(e) => setDateRange(filters.dateFrom, e.target.value)}
            className="h-7 px-1.5 text-[11.5px] font-mono bg-[#f8fafc] dark:bg-[#0d141c] border border-[#dce3ea] dark:border-slate-700 rounded-md text-slate-700 dark:text-slate-200 focus:outline-none focus:border-[#16a34a]"
          />
        </div>

        {/* Risk Severity Segmented Filter */}
        <div className="inline-flex items-center gap-1.5">
          <ShieldAlert className="w-3.5 h-3.5 text-slate-400 shrink-0" />
          <div
            role="group"
            aria-label="Filter by risk severity"
            className="inline-flex items-center p-0.5 rounded-md border border-[#dce3ea] dark:border-slate-700 bg-[#f8fafc] dark:bg-[#0d141c]"
          >
            {SEVERITY_OPTIONS.map((opt) => {
              const active = filters.riskSeverity === opt.id;
              return (
                <button
                  key={opt.id}
                  type="button"
                  onClick={() => setRiskSeverity(opt.id)}
                  aria-pressed={active}
                  className={`px-2 py-0.5 rounded text-[11px] font-semibold transition-colors cursor-pointer whitespace-nowrap ${
                    active
                      ? opt.activeCls
                      : 'text-slate-600 dark:text-slate-300 hover:bg-slate-200/70 dark:hover:bg-slate-800'
                  }`}
                >
                  {opt.label}
                </button>
              );
            })}
          </div>
        </div>

        {/* Reset Button */}
        {activeCount > 0 && (
          <button
            type="button"
            onClick={resetFilters}
            className="ml-auto inline-flex items-center gap-1 h-7 px-2.5 rounded-md border border-slate-300 dark:border-slate-600 bg-white dark:bg-[#0e151e] hover:bg-slate-50 dark:hover:bg-slate-800 text-[11.5px] font-semibold text-slate-700 dark:text-slate-200 cursor-pointer"
          >
            <RotateCcw className="w-3 h-3" />
            <span>Reset</span>
          </button>
        )}
      </div>
    </div>
  );
}
