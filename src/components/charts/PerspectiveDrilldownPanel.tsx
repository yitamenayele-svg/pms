import React, { useEffect, useMemo, useState } from 'react';
import {
  ArrowLeft,
  Building2,
  ChevronRight,
  Lock,
  Mail,
  ShieldCheck,
  Target,
  User,
  Users,
} from 'lucide-react';
import { ModalDialog } from '../ui/WorkspacePrimitives';
import type { PerspectivePerformance, UserRole } from '../../types/epms';
import {
  INITIAL_EMPLOYEES,
  ORG_UNITS,
  type EmployeeRecord,
  type KpiCatalogueRecord,
  type OrgUnitRecord,
  type StrategicObjectiveRecord,
} from '../../data/epmsViewsData';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  filterByPerspective,
  type CanonicalPerspectiveCode,
} from '../../utils/perspectiveValidation';
import {
  matchesBusinessUnit,
  unitMatchesGlobalRiskFilter,
  useGlobalFilters,
} from '../../context/GlobalFilterContext';

interface RoleScopeInfo {
  label: string;
  description: string;
  mode: 'ENTERPRISE' | 'HUB' | 'SELF';
  scopedUnitName: string | null;
  scopedEmployeeEmail: string | null;
}

export function resolveRoleScope(role: UserRole): RoleScopeInfo {
  if (
    role === 'DirectorGeneral' ||
    role === 'PlanningDirector' ||
    role === 'SystemAdmin' ||
    role === 'Auditor'
  ) {
    return {
      label: role === 'DirectorGeneral' ? 'Enterprise Scope · Director General' : `Enterprise Scope · ${role}`,
      description: 'Full visibility across all 4 BSC perspectives, regional hubs, directorates, and individual scorecards.',
      mode: 'ENTERPRISE',
      scopedUnitName: null,
      scopedEmployeeEmail: null,
    };
  }
  if (role === 'BranchManager') {
    return {
      label: 'Hub Scope · Regional Hub Manager',
      description: 'Scoped strictly to Addis Ababa Central Hub & assigned hub staff.',
      mode: 'HUB',
      scopedUnitName: 'Addis Ababa Central Hub',
      scopedEmployeeEmail: null,
    };
  }
  if (role === 'HrOfficer') {
    return {
      label: 'People Scope · HR Officer',
      description: 'Cross-unit visibility focused on employee performance attainment and hub bench readiness.',
      mode: 'ENTERPRISE',
      scopedUnitName: null,
      scopedEmployeeEmail: null,
    };
  }
  return {
    label: 'Individual Scope · Staff / Manager',
    description: 'Scoped to your assigned operational unit and individual scorecard records.',
    mode: 'SELF',
    scopedUnitName: 'Mekelle Regional Hub',
    scopedEmployeeEmail: 'hagos.g@epss.gov.et',
  };
}

function deterministicOffset(seed: string): number {
  let h = 0;
  for (let i = 0; i < seed.length; i++) {
    h = (h * 31 + seed.charCodeAt(i)) | 0;
  }
  return ((Math.abs(h) % 90) - 45) / 10; // -4.5 .. +4.4
}

export function PerspectiveDrilldownPanel({
  role,
  perspectives,
  objectives,
  kpis,
  selectedPerspective,
  onSelectPerspective,
  initialUnitName,
  onBackToExecutive,
}: {
  role: UserRole;
  perspectives: PerspectivePerformance[];
  objectives: StrategicObjectiveRecord[];
  kpis: KpiCatalogueRecord[];
  selectedPerspective: CanonicalPerspectiveCode;
  onSelectPerspective: (p: CanonicalPerspectiveCode) => void;
  initialUnitName?: string;
  onBackToExecutive?: () => void;
}) {
  const scope = useMemo(() => resolveRoleScope(role), [role]);
  const { filters: globalFilters } = useGlobalFilters();
  const [selectedUnitId, setSelectedUnitId] = useState<string | null>(null);
  const [selectedEmployee, setSelectedEmployee] = useState<(EmployeeRecord & { perspectiveScore: number }) | null>(null);

  useEffect(() => {
    if (!initialUnitName) return;
    const target = initialUnitName.toLowerCase();
    const match = ORG_UNITS.find(
      (u) => u.name.toLowerCase().includes(target) || target.includes(u.name.toLowerCase()) || u.code.toLowerCase() === target
    );
    if (match) setSelectedUnitId(match.id);
  }, [initialUnitName]);

  const visibleUnits = useMemo(() => {
    let base: Array<OrgUnitRecord & { perspectiveScore: number; kpiCount: number }> =
      ORG_UNITS.map((u) => {
        const score = Math.min(
          100,
          Math.max(58, Number((u.scorePct + deterministicOffset(`${selectedPerspective}:${u.code}`)).toFixed(1)))
        );
        const kpiCount = Math.max(2, Math.round(filterByPerspective(kpis, selectedPerspective).length));
        return { ...u, perspectiveScore: score, kpiCount };
      }).sort((a, b) => b.perspectiveScore - a.perspectiveScore);

    if (scope.mode === 'HUB' && scope.scopedUnitName) {
      base = base.filter((u) => u.name === scope.scopedUnitName);
    } else if (scope.mode === 'SELF' && scope.scopedUnitName) {
      base = base.filter((u) => u.name === scope.scopedUnitName);
    }
    return base.filter(
      (u) =>
        matchesBusinessUnit(globalFilters, u.name, u.code) &&
        unitMatchesGlobalRiskFilter(globalFilters, u.name, u.perspectiveScore)
    );
  }, [globalFilters, kpis, scope.mode, scope.scopedUnitName, selectedPerspective]);

  const activeUnit = useMemo(() => {
    if (selectedUnitId) {
      const found = visibleUnits.find((u) => u.id === selectedUnitId);
      if (found) return found;
    }
    return visibleUnits[0] ?? null;
  }, [selectedUnitId, visibleUnits]);

  const visibleEmployees = useMemo(() => {
    let list: EmployeeRecord[] = INITIAL_EMPLOYEES;
    if (scope.mode === 'SELF' && scope.scopedEmployeeEmail) {
      list = list.filter((e) => e.email === scope.scopedEmployeeEmail);
    } else if (activeUnit) {
      const inUnit = list.filter((e) => e.unitName === activeUnit.name);
      list = inUnit.length > 0 ? inUnit : list.slice(0, 3);
    }
    return list.map((e) => ({
      ...e,
      perspectiveScore: Math.min(
        100,
        Math.max(
          52,
          Number((e.scorePct + deterministicOffset(`${selectedPerspective}:${e.employeeCode}`)).toFixed(1))
        )
      ),
    }));
  }, [activeUnit, scope.mode, scope.scopedEmployeeEmail, selectedPerspective]);

  const perspectiveLabel = PERSPECTIVE_LABEL_MAP[selectedPerspective];
  const perspObjectivesCount = filterByPerspective(objectives, selectedPerspective).length;
  const perspKpisCount = filterByPerspective(kpis, selectedPerspective).length;

  return (
    <section className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-5 space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
            Executive Drilldown: Perspective &rarr; Hub / Unit &rarr; Employee
          </h3>
          <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">
            Click any Balanced Scorecard perspective and hub to inspect contributing employee scorecards
          </p>
        </div>

        <div className="flex items-center gap-2 flex-wrap">
          {onBackToExecutive && (
            <button
              type="button"
              onClick={onBackToExecutive}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0e151e] hover:bg-slate-50 text-[11.5px] font-semibold text-slate-700 dark:text-slate-200 cursor-pointer"
            >
              <ArrowLeft className="w-3.5 h-3.5" />
              <span>Executive Dashboard</span>
            </button>
          )}
          <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] text-[11.5px] font-semibold text-slate-700 dark:text-slate-200">
            {scope.mode === 'ENTERPRISE' ? (
              <ShieldCheck className="w-3.5 h-3.5 text-[#16a34a]" />
            ) : (
              <Lock className="w-3.5 h-3.5 text-amber-600" />
            )}
            <span>{scope.label}</span>
          </span>
        </div>
      </div>

      {/* Breadcrumb Bar */}
      <div className="flex flex-wrap items-center gap-1.5 text-xs px-3 py-2 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200/80 dark:border-slate-800">
        <span className="inline-flex items-center gap-1 font-semibold text-[#15803d] dark:text-emerald-400">
          <Target className="w-3.5 h-3.5" />
          {perspectiveLabel}
        </span>
        <ChevronRight className="w-3.5 h-3.5 text-slate-400" />
        <span className="inline-flex items-center gap-1 font-semibold text-slate-800 dark:text-slate-200">
          <Building2 className="w-3.5 h-3.5 text-sky-600" />
          {activeUnit ? activeUnit.name : 'All Units'}
        </span>
        <ChevronRight className="w-3.5 h-3.5 text-slate-400" />
        <span className="inline-flex items-center gap-1 text-slate-600 dark:text-slate-300">
          <Users className="w-3.5 h-3.5 text-violet-600" />
          {visibleEmployees.length} Employee Scorecard(s)
        </span>
        <span className="ml-auto text-[11px] text-slate-500 dark:text-slate-400">
          {perspObjectivesCount} obj · {perspKpisCount} KPIs
        </span>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
        {/* Column 1: Perspective Selector */}
        <div className="lg:col-span-3 space-y-2">
          <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
            1. BSC Perspective
          </div>
          {CANONICAL_PERSPECTIVES.map((p) => {
            const matched = perspectives.find(
              (x) => x.name.toLowerCase().includes(p.label.split(' ')[0].toLowerCase())
            );
            const active = p.code === selectedPerspective;
            return (
              <button
                key={p.code}
                type="button"
                onClick={() => onSelectPerspective(p.code)}
                className={`w-full text-left rounded-lg border px-3 py-2.5 transition-all cursor-pointer ${
                  active
                    ? 'border-[#16a34a] bg-[#ecfdf5]/75 dark:bg-emerald-950/35 ring-1 ring-[#16a34a]/30'
                    : 'border-slate-200 dark:border-slate-800 bg-white dark:bg-[#0e151e] hover:border-slate-300 dark:hover:border-slate-700'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-slate-900 dark:text-slate-100">
                    <span className="w-2.5 h-2.5 rounded-full shrink-0" style={{ backgroundColor: p.dotColor }} />
                    <span className="truncate">{p.label}</span>
                  </span>
                  <span className="font-mono text-xs font-bold text-slate-900 dark:text-slate-100 tabular-nums">
                    {matched ? `${matched.avgScore.toFixed(1)}%` : '—'}
                  </span>
                </div>
                <div className="mt-1 flex items-center justify-between text-[11px] text-slate-500 dark:text-slate-400">
                  <span>{filterByPerspective(kpis, p.code).length} KPIs</span>
                  <span>Wt {matched?.weightPct ?? 25}%</span>
                </div>
              </button>
            );
          })}
        </div>

        {/* Column 2: Hub / Directorate List */}
        <div className="lg:col-span-5 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
              2. Regional Hubs &amp; Directorates ({visibleUnits.length})
            </span>
            {scope.mode !== 'ENTERPRISE' && (
              <span className="text-[10.5px] font-semibold text-amber-700 dark:text-amber-400">
                Role-Restricted
              </span>
            )}
          </div>
          <div className="space-y-1.5 max-h-[300px] overflow-y-auto pr-1">
            {visibleUnits.map((unit) => {
              const selected = activeUnit?.id === unit.id;
              const scoreColor =
                unit.perspectiveScore >= 90
                  ? 'bg-[#16a34a]'
                  : unit.perspectiveScore >= 82
                  ? 'bg-[#0284c7]'
                  : 'bg-[#d97706]';
              return (
                <button
                  key={unit.id}
                  type="button"
                  onClick={() => setSelectedUnitId(unit.id)}
                  className={`w-full text-left rounded-lg border px-3 py-2 transition-all cursor-pointer ${
                    selected
                      ? 'border-sky-500 bg-sky-50/70 dark:bg-sky-950/30'
                      : 'border-slate-200 dark:border-slate-800 bg-white dark:bg-[#0e151e] hover:border-slate-300 dark:hover:border-slate-700'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <div className="min-w-0">
                      <div className="text-xs font-semibold text-slate-900 dark:text-slate-100 truncate">
                        {unit.name}
                      </div>
                      <div className="text-[11px] text-slate-500 dark:text-slate-400 truncate">
                        {unit.code} · Head: {unit.headName} · {unit.headcount} staff
                      </div>
                    </div>
                    <span className="font-mono text-xs font-bold text-slate-900 dark:text-slate-100 tabular-nums shrink-0">
                      {unit.perspectiveScore.toFixed(1)}%
                    </span>
                  </div>
                  <div className="h-1.5 mt-1.5 rounded-full bg-slate-100 dark:bg-slate-800 overflow-hidden">
                    <div
                      className={`h-full rounded-full ${scoreColor}`}
                      style={{ width: `${Math.min(100, unit.perspectiveScore)}%` }}
                    />
                  </div>
                </button>
              );
            })}
          </div>
        </div>

        {/* Column 3: Individual Employees */}
        <div className="lg:col-span-4 space-y-2">
          <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
            3. Individual Scorecards
          </div>
          <div className="space-y-2 max-h-[300px] overflow-y-auto pr-1">
            {visibleEmployees.map((emp) => {
              const badgeCls =
                emp.perspectiveScore >= 90
                  ? 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800'
                  : emp.perspectiveScore >= 75
                  ? 'bg-sky-50 text-sky-700 border-sky-200 dark:bg-sky-950/50 dark:text-sky-300 dark:border-sky-800'
                  : 'bg-red-50 text-red-700 border-red-200 dark:bg-red-950/50 dark:text-red-300 dark:border-red-800';
              return (
                <button
                  key={emp.id}
                  type="button"
                  onClick={() => setSelectedEmployee(emp)}
                  className="w-full text-left rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0e151e] hover:border-[#16a34a] transition-colors p-3 text-xs space-y-1.5 cursor-pointer"
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-2 min-w-0">
                      <div className="w-7 h-7 rounded-full bg-slate-200 dark:bg-slate-800 flex items-center justify-center shrink-0">
                        <User className="w-3.5 h-3.5 text-slate-600 dark:text-slate-300" />
                      </div>
                      <div className="min-w-0">
                        <div className="font-semibold text-slate-900 dark:text-slate-100 truncate">
                          {emp.fullName}
                        </div>
                        <div className="text-[11px] text-slate-500 dark:text-slate-400 truncate">
                          {emp.positionTitle} · {emp.grade}
                        </div>
                      </div>
                    </div>
                    <span className={`px-2 py-0.5 rounded border font-mono text-[11px] font-bold tabular-nums shrink-0 ${badgeCls}`}>
                      {emp.perspectiveScore.toFixed(1)}%
                    </span>
                  </div>
                  <div className="flex items-center justify-between text-[11px] text-slate-500 dark:text-slate-400 pt-1 border-t border-slate-200/70 dark:border-slate-800">
                    <span className="truncate">{emp.unitName}</span>
                    <span className="font-mono shrink-0">{emp.employeeCode} · View →</span>
                  </div>
                </button>
              );
            })}
          </div>
          <p className="text-[11px] text-slate-500 dark:text-slate-400">
            {scope.description}
          </p>
        </div>
      </div>

      <ModalDialog
        open={!!selectedEmployee}
        title={selectedEmployee ? `${selectedEmployee.fullName} — Employee Scorecard` : 'Employee Scorecard'}
        subtitle={selectedEmployee ? `${selectedEmployee.positionTitle} · ${selectedEmployee.unitName}` : undefined}
        onClose={() => setSelectedEmployee(null)}
        maxWidth="max-w-xl"
      >
        {selectedEmployee && (
          <div className="space-y-4 text-xs">
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5">
              <div className="rounded-lg border border-slate-200 dark:border-slate-800 p-2.5 bg-slate-50 dark:bg-[#0e151e]">
                <div className="text-[10.5px] uppercase text-slate-500 font-semibold">Code</div>
                <div className="font-mono font-bold text-slate-900 dark:text-slate-100 mt-0.5">{selectedEmployee.employeeCode}</div>
              </div>
              <div className="rounded-lg border border-slate-200 dark:border-slate-800 p-2.5 bg-slate-50 dark:bg-[#0e151e]">
                <div className="text-[10.5px] uppercase text-slate-500 font-semibold">Grade</div>
                <div className="font-semibold text-slate-900 dark:text-slate-100 mt-0.5">{selectedEmployee.grade}</div>
              </div>
              <div className="rounded-lg border border-slate-200 dark:border-slate-800 p-2.5 bg-slate-50 dark:bg-[#0e151e]">
                <div className="text-[10.5px] uppercase text-slate-500 font-semibold">Overall</div>
                <div className="font-mono font-bold text-slate-900 dark:text-slate-100 mt-0.5">{selectedEmployee.scorePct.toFixed(1)}%</div>
              </div>
              <div className="rounded-lg border border-emerald-200 dark:border-emerald-800 p-2.5 bg-emerald-50/70 dark:bg-emerald-950/30">
                <div className="text-[10.5px] uppercase text-emerald-700 dark:text-emerald-400 font-semibold">Perspective</div>
                <div className="font-mono font-bold text-emerald-800 dark:text-emerald-300 mt-0.5">{selectedEmployee.perspectiveScore.toFixed(1)}%</div>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-3 text-[11.5px] text-slate-600 dark:text-slate-300 border border-slate-200 dark:border-slate-800 rounded-lg px-3 py-2">
              <span className="inline-flex items-center gap-1.5">
                <Mail className="w-3.5 h-3.5 text-slate-400" />
                {selectedEmployee.email}
              </span>
              <span>·</span>
              <span>Status: <strong>{selectedEmployee.status}</strong></span>
              <span>·</span>
              <span>Perspective: <strong>{perspectiveLabel}</strong></span>
            </div>

            <div>
              <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-2">
                Aligned KPIs ({perspectiveLabel})
              </div>
              <div className="space-y-1.5 max-h-52 overflow-y-auto pr-1">
                {filterByPerspective(kpis, selectedPerspective).slice(0, 6).map((kpi) => {
                  const pct = Math.min(100, Math.max(45, Number((selectedEmployee.perspectiveScore + deterministicOffset(`${selectedEmployee.employeeCode}:${kpi.code}`)).toFixed(1))));
                  return (
                    <div
                      key={kpi.id}
                      className="flex items-center justify-between gap-2 rounded-lg border border-slate-200 dark:border-slate-800 px-3 py-2 bg-white dark:bg-[#0e151e]"
                    >
                      <div className="min-w-0">
                        <div className="font-semibold text-slate-800 dark:text-slate-100 truncate">{kpi.name}</div>
                        <div className="text-[10.5px] text-slate-500 font-mono">{kpi.code} · {kpi.unitMeasure}</div>
                      </div>
                      <span className="font-mono font-bold text-slate-900 dark:text-slate-100 shrink-0 tabular-nums">{pct.toFixed(1)}%</span>
                    </div>
                  );
                })}
              </div>
            </div>

            <div className="flex justify-end pt-2 border-t border-slate-200 dark:border-slate-800">
              <button
                type="button"
                onClick={() => setSelectedEmployee(null)}
                className="px-3.5 py-1.5 rounded-lg bg-[#1e3a5f] text-white font-semibold hover:bg-[#162d4b] cursor-pointer"
              >
                Close Scorecard
              </button>
            </div>
          </div>
        )}
      </ModalDialog>
    </section>
  );
}
