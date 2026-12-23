import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { EXECUTIVE_DATASETS, STRATEGIC_RISKS } from '../data/epmsData';
import { ORG_UNITS } from '../data/epmsViewsData';
import type { StrategicRisk } from '../types/epms';

export type RiskSeverityFilter = 'ALL' | 'CRITICAL' | 'HIGH' | 'MODERATE' | 'LOW';
export type DatePreset = 'ALL' | 'Q1_FY26' | 'Q2_FY26' | 'H1_FY26' | 'FY26' | 'CUSTOM';

export interface GlobalFilterState {
  businessUnit: string; // 'ALL' or unit display name
  datePreset: DatePreset;
  dateFrom: string; // '' or YYYY-MM-DD
  dateTo: string;   // '' or YYYY-MM-DD
  riskSeverity: RiskSeverityFilter;
}

const STORAGE_KEY = 'epms.globalFilters.v1';

export const DEFAULT_GLOBAL_FILTERS: GlobalFilterState = {
  businessUnit: 'ALL',
  datePreset: 'ALL',
  dateFrom: '',
  dateTo: '',
  riskSeverity: 'ALL',
};

export const DATE_PRESETS: Array<{ id: DatePreset; label: string; from: string; to: string }> = [
  { id: 'ALL', label: 'All Dates', from: '', to: '' },
  { id: 'Q1_FY26', label: 'Q1 FY26', from: '2025-07-08', to: '2025-10-20' },
  { id: 'Q2_FY26', label: 'Q2 FY26', from: '2025-10-21', to: '2026-01-15' },
  { id: 'H1_FY26', label: 'H1 FY26', from: '2025-07-08', to: '2026-01-15' },
  { id: 'FY26', label: 'Full FY26', from: '2025-07-08', to: '2026-07-07' },
  { id: 'CUSTOM', label: 'Custom Range', from: '', to: '' },
];

export function countActiveGlobalFilters(f: GlobalFilterState): number {
  let count = 0;
  if (f.businessUnit !== 'ALL') count++;
  if (f.dateFrom || f.dateTo) count++;
  if (f.riskSeverity !== 'ALL') count++;
  return count;
}

function norm(v: string | undefined | null): string {
  return (v ?? '').trim().toLowerCase();
}

export function matchesBusinessUnit(f: GlobalFilterState, ...candidates: Array<string | undefined | null>): boolean {
  if (f.businessUnit === 'ALL') return true;
  const target = norm(f.businessUnit);
  if (!target) return true;
  return candidates.some((c) => {
    const val = norm(c);
    if (!val) return false;
    return val === target || val.includes(target) || target.includes(val);
  });
}

function extractDateOnly(raw: string | undefined | null): string {
  if (!raw) return '';
  const m = raw.trim().match(/^(\d{4}-\d{2}-\d{2})/);
  return m ? m[1] : '';
}

export function matchesDateRange(f: GlobalFilterState, rawDate: string | undefined | null): boolean {
  if (!f.dateFrom && !f.dateTo) return true;
  const d = extractDateOnly(rawDate);
  if (!d) return false;
  if (f.dateFrom && d < f.dateFrom) return false;
  if (f.dateTo && d > f.dateTo) return false;
  return true;
}

export function matchesRiskSeverity(f: GlobalFilterState, severity: StrategicRisk['severity']): boolean {
  if (f.riskSeverity === 'ALL') return true;
  return severity === f.riskSeverity;
}

/**
 * Maps a unit or scorecard subject to its highest matching strategic risk severity,
 * falling back to performance-score heuristic when no explicit risk record names the unit.
 */
export function resolveUnitRiskSeverity(unitName: string, scoreFallback?: number): StrategicRisk['severity'] {
  const rank: Record<StrategicRisk['severity'], number> = {
    LOW: 1,
    MODERATE: 2,
    HIGH: 3,
    CRITICAL: 4,
  };
  const target = norm(unitName);
  let highest: StrategicRisk['severity'] | null = null;
  for (const r of STRATEGIC_RISKS) {
    const owner = norm(r.ownerUnit);
    if (owner && target && (owner === target || owner.includes(target) || target.includes(owner))) {
      if (!highest || rank[r.severity] > rank[highest]) {
        highest = r.severity;
      }
    }
  }
  if (highest) return highest;
  if (scoreFallback == null) return 'LOW';
  if (scoreFallback < 78) return 'CRITICAL';
  if (scoreFallback < 84) return 'HIGH';
  if (scoreFallback < 90) return 'MODERATE';
  return 'LOW';
}

export function unitMatchesGlobalRiskFilter(
  f: GlobalFilterState,
  unitName: string,
  scoreFallback?: number
): boolean {
  if (f.riskSeverity === 'ALL') return true;
  const target = norm(unitName);
  const direct = STRATEGIC_RISKS.some((r) => {
    const owner = norm(r.ownerUnit);
    return (
      r.severity === f.riskSeverity &&
      owner &&
      target &&
      (owner === target || owner.includes(target) || target.includes(owner))
    );
  });
  if (direct) return true;
  return resolveUnitRiskSeverity(unitName, scoreFallback) === f.riskSeverity;
}

interface GlobalFilterContextValue {
  filters: GlobalFilterState;
  setFilters: React.Dispatch<React.SetStateAction<GlobalFilterState>>;
  setBusinessUnit: (unit: string) => void;
  setDatePreset: (preset: DatePreset) => void;
  setDateRange: (from: string, to: string) => void;
  setRiskSeverity: (severity: RiskSeverityFilter) => void;
  resetFilters: () => void;
  activeCount: number;
  businessUnitOptions: string[];
}

const GlobalFilterContext = createContext<GlobalFilterContextValue | null>(null);

function loadInitialFilters(): GlobalFilterState {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_GLOBAL_FILTERS;
    const parsed = JSON.parse(raw) as Partial<GlobalFilterState>;
    return {
      businessUnit: typeof parsed.businessUnit === 'string' ? parsed.businessUnit : 'ALL',
      datePreset: (parsed.datePreset as DatePreset) || 'ALL',
      dateFrom: typeof parsed.dateFrom === 'string' ? parsed.dateFrom : '',
      dateTo: typeof parsed.dateTo === 'string' ? parsed.dateTo : '',
      riskSeverity: (parsed.riskSeverity as RiskSeverityFilter) || 'ALL',
    };
  } catch {
    return DEFAULT_GLOBAL_FILTERS;
  }
}

export function GlobalFilterProvider({ children }: { children: React.ReactNode }) {
  const [filters, setFilters] = useState<GlobalFilterState>(loadInitialFilters);

  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(filters));
    } catch {
      // ignore quota / privacy errors
    }
  }, [filters]);

  const businessUnitOptions = useMemo(() => {
    const set = new Set<string>();
    for (const d of EXECUTIVE_DATASETS['cyc-2026:ALL'].departments) {
      if (d.department) set.add(d.department);
    }
    for (const u of ORG_UNITS) {
      if (u.name) set.add(u.name);
    }
    for (const r of STRATEGIC_RISKS) {
      if (r.ownerUnit) set.add(r.ownerUnit);
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, []);

  const value = useMemo<GlobalFilterContextValue>(
    () => ({
      filters,
      setFilters,
      setBusinessUnit: (businessUnit) => setFilters((prev) => ({ ...prev, businessUnit })),
      setDatePreset: (datePreset) => {
        const preset = DATE_PRESETS.find((p) => p.id === datePreset);
        if (!preset || datePreset === 'CUSTOM') {
          setFilters((prev) => ({ ...prev, datePreset: 'CUSTOM' }));
          return;
        }
        setFilters((prev) => ({
          ...prev,
          datePreset,
          dateFrom: preset.from,
          dateTo: preset.to,
        }));
      },
      setDateRange: (dateFrom, dateTo) =>
        setFilters((prev) => ({
          ...prev,
          datePreset: !dateFrom && !dateTo ? 'ALL' : 'CUSTOM',
          dateFrom,
          dateTo,
        })),
      setRiskSeverity: (riskSeverity) => setFilters((prev) => ({ ...prev, riskSeverity })),
      resetFilters: () => setFilters(DEFAULT_GLOBAL_FILTERS),
      activeCount: countActiveGlobalFilters(filters),
      businessUnitOptions,
    }),
    [filters, businessUnitOptions]
  );

  return <GlobalFilterContext.Provider value={value}>{children}</GlobalFilterContext.Provider>;
}

export function useGlobalFilters(): GlobalFilterContextValue {
  const ctx = useContext(GlobalFilterContext);
  if (!ctx) {
    throw new Error('useGlobalFilters must be used inside GlobalFilterProvider');
  }
  return ctx;
}
