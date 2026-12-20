import React, { useEffect, useMemo, useRef, useState } from 'react';
import * as XLSX from 'xlsx';
import {
  Activity,
  AlertTriangle,
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  BellRing,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Clock,
  Columns3,
  Download,
  FileSpreadsheet,
  FileText,
  History,
  Layers,
  Mail,
  MessageSquarePlus,
  Plus,
  Search,
  Send,
  Settings2,
  ShieldCheck,
  SlidersHorizontal,
  TrendingDown,
  TrendingUp,
  UserCheck,
  Zap,
} from 'lucide-react';
import {
  INITIAL_METRIC_DICTIONARY,
  KPI_CATALOGUE,
  STRATEGIC_OBJECTIVES,
  getKpiInspectionDetail,
  type KpiCatalogueRecord,
  type KpiInspectionDetail,
  type KpiVarianceNote,
} from '../../data/epmsViewsData';
import type { EpmsNotification } from '../../types/epms';
import { exportKpiMatrixPdf } from '../../utils/executiveExport';
import {
  DEFAULT_TOLERANCE_POLICY,
  buildAutomatedEmailTrigger,
  evaluateKpiTolerance,
  type EmailTriggerRecord,
  type TolerancePolicy,
} from '../../utils/kpiAlertEngine';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  filterByPerspective,
  findDuplicateKpis,
  findDuplicateObjectives,
  getPerspectiveMeta,
  normalizePerspective,
  validatePerspectiveAssociation,
  type CanonicalPerspectiveCode,
  type DuplicateMatchItem,
} from '../../utils/perspectiveValidation';
import { KpiSparklineCell } from './KpiSparklineCell';
import { DuplicateWarningBanner } from '../ui/DuplicateWarningBanner';
import { ModalDialog, ToastBanner, exportRowsToCsv } from '../ui/WorkspacePrimitives';

export type ThresholdBandKey = 'EXCEEDING' | 'ON_TRACK' | 'WATCH' | 'CRITICAL';

export interface ThresholdBandMeta {
  key: ThresholdBandKey;
  label: string;
  rangeLabel: string;
  cellBg: string;
  badgeCls: string;
  barColor: string;
  dotColor: string;
}

export const SCORE_THRESHOLD_BANDS: ThresholdBandMeta[] = [
  {
    key: 'EXCEEDING',
    label: 'Exceeding',
    rangeLabel: '>= 90%',
    cellBg: 'bg-emerald-50/75 dark:bg-emerald-950/30 text-emerald-800 dark:text-emerald-300',
    badgeCls:
      'bg-emerald-50 text-emerald-800 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800/70',
    barColor: '#16a34a',
    dotColor: '#16a34a',
  },
  {
    key: 'ON_TRACK',
    label: 'On Track',
    rangeLabel: '80 – 89.9%',
    cellBg: 'bg-teal-50/75 dark:bg-teal-950/30 text-teal-800 dark:text-teal-300',
    badgeCls:
      'bg-teal-50 text-teal-800 border-teal-200 dark:bg-teal-950/50 dark:text-teal-300 dark:border-teal-800/70',
    barColor: '#0d9488',
    dotColor: '#0d9488',
  },
  {
    key: 'WATCH',
    label: 'Watch',
    rangeLabel: '70 – 79.9%',
    cellBg: 'bg-amber-50/80 dark:bg-amber-950/30 text-amber-800 dark:text-amber-300',
    badgeCls:
      'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800/70',
    barColor: '#d97706',
    dotColor: '#d97706',
  },
  {
    key: 'CRITICAL',
    label: 'Critical',
    rangeLabel: '< 70%',
    cellBg: 'bg-red-50/80 dark:bg-red-950/30 text-red-800 dark:text-red-300',
    badgeCls:
      'bg-red-50 text-red-800 border-red-200 dark:bg-red-950/50 dark:text-red-300 dark:border-red-800/70',
    barColor: '#dc2626',
    dotColor: '#dc2626',
  },
];

export function classifyScoreThreshold(scorePct: number): ThresholdBandMeta {
  if (scorePct >= 90) return SCORE_THRESHOLD_BANDS[0];
  if (scorePct >= 80) return SCORE_THRESHOLD_BANDS[1];
  if (scorePct >= 70) return SCORE_THRESHOLD_BANDS[2];
  return SCORE_THRESHOLD_BANDS[3];
}

function InlineStatusBadge({ status }: { status: string }) {
  const s = status.toUpperCase();
  const isOk = s === 'ON_TRACK' || s === 'ACTIVE' || s === 'APPROVED';
  const isRisk = s === 'AT_RISK' || s === 'CRITICAL' || s === 'OVERDUE';

  return (
    <span
      className={`inline-flex items-center gap-1.5 px-2 py-0.5 rounded border text-[11px] font-semibold whitespace-nowrap ${
        isOk
          ? 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-300 dark:border-emerald-800/70'
          : isRisk
          ? 'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/40 dark:text-amber-300 dark:border-amber-800/70'
          : 'bg-slate-100 text-slate-700 border-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-700'
      }`}
    >
      {isOk ? (
        <CheckCircle2 className="w-3 h-3 text-[#16a34a]" />
      ) : (
        <AlertTriangle className="w-3 h-3 text-amber-600" />
      )}
      <span>{s.replace(/_/g, ' ')}</span>
    </span>
  );
}

type SortField = 'code' | 'name' | 'perspective' | 'weightPct' | 'target' | 'actual' | 'scorePct' | 'status';

export function ExecutiveKpiMatrix({
  initialRows = KPI_CATALOGUE,
  cycleCode = 'FY2025-26-BSC',
  title = 'Executive KPI Matrix',
  subtitle = 'DevExpress-styled grouped scorecard grid with inline QoQ sparklines, tolerance alerts & email escalation',
  onPushNotifications,
}: {
  initialRows?: KpiCatalogueRecord[];
  cycleCode?: string;
  title?: string;
  subtitle?: string;
  onPushNotifications?: (items: EpmsNotification[]) => void;
}) {
  const [rows, setRows] = useState<KpiCatalogueRecord[]>(initialRows);
  const [search, setSearch] = useState('');
  const [bandFilter, setBandFilter] = useState<'ALL' | ThresholdBandKey>('ALL');
  const [groupByPerspective, setGroupByPerspective] = useState(true);
  const [collapsedGroups, setCollapsedGroups] = useState<Record<string, boolean>>({});
  const [denseRows, setDenseRows] = useState(true);
  const [sortField, setSortField] = useState<SortField>('scorePct');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('desc');
  const [chooserOpen, setChooserOpen] = useState(false);
  const [visibleCols, setVisibleCols] = useState({
    objectiveCode: true,
    polarity: true,
    baseline: true,
    weightPct: true,
    frequency: false,
    qoqTrend: true,
  });

  const [selectedKpi, setSelectedKpi] = useState<KpiCatalogueRecord | null>(null);
  const [modalTab, setModalTab] = useState<'overview' | 'history' | 'variance' | 'owner'>('overview');
  const [simActual, setSimActual] = useState<string>('');
  const [exportNotice, setExportNotice] = useState<string | null>(null);
  const [customDetails, setCustomDetails] = useState<Record<string, KpiInspectionDetail>>({});
  const [noteForm, setNoteForm] = useState<{
    tag: KpiVarianceNote['tag'];
    note: string;
    correctiveAction: string;
  }>({ tag: 'VARIANCE', note: '', correctiveAction: '' });

  // Real-time tolerance alerts & automated email triggers state
  const [policy, setPolicy] = useState<TolerancePolicy>(DEFAULT_TOLERANCE_POLICY);
  const [emailOutbox, setEmailOutbox] = useState<EmailTriggerRecord[]>([]);
  const [liveAlertToast, setLiveAlertToast] = useState<{
    message: string;
    tone: 'warning' | 'error' | 'success';
  } | null>(null);
  const [outboxModalOpen, setOutboxModalOpen] = useState(false);
  const [selectedEmailPreview, setSelectedEmailPreview] = useState<EmailTriggerRecord | null>(null);
  const [policyModalOpen, setPolicyModalOpen] = useState(false);
  const [policyDraft, setPolicyDraft] = useState<TolerancePolicy>(DEFAULT_TOLERANCE_POLICY);
  const [lastTelemetryCheck, setLastTelemetryCheck] = useState<string>(() =>
    new Date().toLocaleTimeString()
  );
  const dispatchedRuleKeysRef = useRef<Set<string>>(new Set());

  // Add KPI Modal with mandatory BSC perspective classification & live duplicate checks
  const [perspectiveFilter, setPerspectiveFilter] = useState<'ALL' | CanonicalPerspectiveCode>('ALL');
  const [addKpiOpen, setAddKpiOpen] = useState(false);
  const [newKpiForm, setNewKpiForm] = useState({
    code: '',
    name: '',
    perspective: 'CUSTOMER' as CanonicalPerspectiveCode | '',
    objectiveCode: 'SO-C1',
    unitMeasure: '%',
    polarity: 'HIGHER_BETTER' as KpiCatalogueRecord['polarity'],
    weightPct: 6,
    baseline: 80,
    target: 95,
    actual: 88,
    frequency: 'QUARTERLY' as KpiCatalogueRecord['frequency'],
  });

  const filteredObjectivesForNewKpi = useMemo(
    () =>
      newKpiForm.perspective
        ? filterByPerspective(STRATEGIC_OBJECTIVES, newKpiForm.perspective)
        : [],
    [newKpiForm.perspective]
  );

  const orgKpiCataloguePool = useMemo(() => {
    const seen = new Set<string>();
    const combined: Array<{
      id: string;
      code: string;
      name: string;
      perspective: string;
      objectiveCode?: string;
      source: string;
    }> = [];
    for (const r of rows) {
      const key = r.code.trim().toUpperCase();
      seen.add(key);
      combined.push({
        id: r.id,
        code: r.code,
        name: r.name,
        perspective: r.perspective,
        objectiveCode: r.objectiveCode,
        source: 'MATRIX',
      });
    }
    for (const c of KPI_CATALOGUE) {
      const key = c.code.trim().toUpperCase();
      if (seen.has(key)) continue;
      seen.add(key);
      combined.push({
        id: c.id,
        code: c.code,
        name: c.name,
        perspective: c.perspective,
        objectiveCode: c.objectiveCode,
        source: 'CATALOGUE',
      });
    }
    return combined;
  }, [rows]);

  const newKpiDuplicateCheck = useMemo(
    () =>
      findDuplicateKpis(
        {
          code: newKpiForm.code,
          name: newKpiForm.name,
          perspective: newKpiForm.perspective,
        },
        orgKpiCataloguePool
      ),
    [newKpiForm.code, newKpiForm.name, newKpiForm.perspective, orgKpiCataloguePool]
  );

  const matchingOrgObjectives = useMemo(() => {
    if (!newKpiForm.perspective || newKpiForm.name.trim().length < 6) {
      return { perspectiveCode: null, hasExactDuplicate: false, hasSimilarMatch: false, matches: [] };
    }
    return findDuplicateObjectives(
      {
        title: newKpiForm.name,
        perspective: newKpiForm.perspective,
      },
      STRATEGIC_OBJECTIVES.map((o) => ({
        id: o.id,
        code: o.code,
        title: o.title,
        perspective: o.perspective,
        ownerUnit: o.ownerUnit,
        source: 'CATALOGUE',
      }))
    );
  }, [newKpiForm.name, newKpiForm.perspective]);

  function openAddKpiModal() {
    const initialPersp: CanonicalPerspectiveCode =
      perspectiveFilter !== 'ALL' ? perspectiveFilter : 'CUSTOMER';
    const matchingObjs = filterByPerspective(STRATEGIC_OBJECTIVES, initialPersp);
    setNewKpiForm({
      code: `KPI-${110 + rows.length}`,
      name: '',
      perspective: initialPersp,
      objectiveCode: matchingObjs[0]?.code ?? '',
      unitMeasure: '%',
      polarity: 'HIGHER_BETTER',
      weightPct: 6,
      baseline: 80,
      target: 95,
      actual: 88,
      frequency: 'QUARTERLY',
    });
    setAddKpiOpen(true);
  }

  function handleReuseMatrixKpi(match: DuplicateMatchItem) {
    const existing = rows.find(
      (r) => r.id === match.id || r.code.toUpperCase() === match.code.toUpperCase()
    );
    if (existing) {
      setAddKpiOpen(false);
      openKpiModal(existing);
      setExportNotice(`Reusing existing KPI ${existing.code} (${match.perspectiveLabel}).`);
      return;
    }
    const fromCatalogue = KPI_CATALOGUE.find(
      (k) => k.id === match.id || k.code.toUpperCase() === match.code.toUpperCase()
    );
    if (fromCatalogue) {
      setRows((prev) => [fromCatalogue, ...prev]);
      setAddKpiOpen(false);
      openKpiModal(fromCatalogue);
      setExportNotice(`Reused organizational KPI ${fromCatalogue.code} (${match.perspectiveLabel}).`);
    }
  }

  function handleCreateMatrixKpi(e: React.FormEvent) {
    e.preventDefault();
    if (!newKpiForm.code.trim() || !newKpiForm.name.trim()) return;
    const objRecord = STRATEGIC_OBJECTIVES.find((o) => o.code === newKpiForm.objectiveCode);
    const pv = validatePerspectiveAssociation('KPI', {
      perspective: newKpiForm.perspective,
      objectivePerspective: objRecord?.perspective,
      objectiveCode: newKpiForm.objectiveCode,
    });
    if (!pv.valid) {
      setLiveAlertToast({ tone: 'error', message: pv.error ?? 'Perspective classification is mandatory.' });
      return;
    }
    if (newKpiDuplicateCheck.hasExactDuplicate) {
      setLiveAlertToast({
        tone: 'error',
        message: `Duplicate KPI blocked: reuse existing ${newKpiDuplicateCheck.matches[0]?.code} under ${pv.canonicalLabel}.`,
      });
      return;
    }
    const rawScore =
      newKpiForm.polarity === 'HIGHER_BETTER'
        ? (Number(newKpiForm.actual) / Math.max(0.01, Number(newKpiForm.target))) * 100
        : (Number(newKpiForm.target) / Math.max(0.01, Number(newKpiForm.actual))) * 100;
    const scorePct = Math.min(120, Math.max(0, Number(rawScore.toFixed(1))));
    const created: KpiCatalogueRecord = {
      id: `kpi-${Date.now()}`,
      code: newKpiForm.code.trim(),
      name: newKpiForm.name.trim(),
      perspective: pv.canonicalLabel,
      objectiveCode: newKpiForm.objectiveCode,
      unitMeasure: newKpiForm.unitMeasure,
      polarity: newKpiForm.polarity,
      weightPct: Number(newKpiForm.weightPct),
      baseline: Number(newKpiForm.baseline),
      target: Number(newKpiForm.target),
      actual: Number(newKpiForm.actual),
      scorePct,
      frequency: newKpiForm.frequency,
      status: scorePct >= 80 ? 'ON_TRACK' : 'AT_RISK',
    };
    setRows((prev) => [created, ...prev]);
    setAddKpiOpen(false);
    setExportNotice(`Added ${created.code} under ${pv.canonicalLabel} (${created.objectiveCode}).`);
    runToleranceScan([created], customDetails, policy, 'AUTO_SCAN', `new-${Date.now()}`);
  }

  const bandCounts = useMemo(() => {
    const counts: Record<ThresholdBandKey, number> = {
      EXCEEDING: 0,
      ON_TRACK: 0,
      WATCH: 0,
      CRITICAL: 0,
    };
    rows.forEach((r) => {
      counts[classifyScoreThreshold(r.scorePct).key]++;
    });
    return counts;
  }, [rows]);

  const filteredRows = useMemo(() => {
    const q = search.trim().toLowerCase();
    return rows
      .filter((r) => {
        if (
          perspectiveFilter !== 'ALL' &&
          normalizePerspective(r.perspective) !== perspectiveFilter
        ) {
          return false;
        }
        if (bandFilter !== 'ALL' && classifyScoreThreshold(r.scorePct).key !== bandFilter) {
          return false;
        }
        if (!q) return true;
        return (
          r.code.toLowerCase().includes(q) ||
          r.name.toLowerCase().includes(q) ||
          r.perspective.toLowerCase().includes(q) ||
          r.objectiveCode.toLowerCase().includes(q) ||
          r.status.toLowerCase().includes(q)
        );
      })
      .sort((a, b) => {
        const av = a[sortField];
        const bv = b[sortField];
        let cmp = 0;
        if (typeof av === 'number' && typeof bv === 'number') {
          cmp = av - bv;
        } else {
          cmp = String(av).localeCompare(String(bv));
        }
        return sortDir === 'asc' ? cmp : -cmp;
      });
  }, [rows, perspectiveFilter, search, bandFilter, sortField, sortDir]);

  const groupedData = useMemo(() => {
    const map = new Map<string, KpiCatalogueRecord[]>();
    filteredRows.forEach((r) => {
      const pCode = normalizePerspective(r.perspective);
      const groupLabel = pCode ? PERSPECTIVE_LABEL_MAP[pCode] : r.perspective;
      const list = map.get(groupLabel) ?? [];
      list.push(r);
      map.set(groupLabel, list);
    });
    return Array.from(map.entries()).map(([perspective, items]) => {
      const avgScore = items.reduce((s, k) => s + k.scorePct, 0) / Math.max(1, items.length);
      const totalWeight = items.reduce((s, k) => s + k.weightPct, 0);
      return { perspective, items, avgScore, totalWeight };
    });
  }, [filteredRows]);

  function handleSort(field: SortField) {
    if (sortField === field) {
      setSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortField(field);
      setSortDir(field === 'scorePct' || field === 'weightPct' ? 'desc' : 'asc');
    }
  }

  function renderSortIcon(field: SortField) {
    if (sortField !== field) return <ArrowUpDown className="w-3 h-3 opacity-45" />;
    return sortDir === 'asc' ? (
      <ArrowUp className="w-3 h-3 text-[#16a34a]" />
    ) : (
      <ArrowDown className="w-3 h-3 text-[#16a34a]" />
    );
  }

  function handleExportExcel() {
    const sheetRows = filteredRows.map((k) => ({
      Code: k.code,
      KPI_Measure: k.name,
      Perspective: k.perspective,
      Objective: k.objectiveCode,
      Polarity: k.polarity === 'HIGHER_BETTER' ? 'Higher Better' : 'Lower Better',
      Weight_Pct: k.weightPct,
      Baseline: k.baseline,
      Target: k.target,
      Actual: k.actual,
      Unit: k.unitMeasure,
      Score_Pct: Number(k.scorePct.toFixed(1)),
      Threshold_Band: classifyScoreThreshold(k.scorePct).label,
      Status: k.status,
    }));
    const wb = XLSX.utils.book_new();
    const ws = XLSX.utils.json_to_sheet(sheetRows);
    XLSX.utils.book_append_sheet(wb, ws, 'Executive KPI Matrix');
    XLSX.writeFile(wb, `EPMS_Executive_KPI_Matrix_${cycleCode}.xlsx`);
  }

  function handleExportPdf() {
    const bandLabel =
      bandFilter === 'ALL'
        ? 'All Threshold Bands'
        : SCORE_THRESHOLD_BANDS.find((b) => b.key === bandFilter)?.label ?? bandFilter;
    const filename = exportKpiMatrixPdf({
      rows: filteredRows,
      cycleCode,
      filterLabel: search.trim() ? `${bandLabel} · Search "${search.trim()}"` : bandLabel,
    });
    setExportNotice(`Generated branded DevExpress PDF report (${filename}).`);
  }

  function resolveKpiDetail(kpi: KpiCatalogueRecord): KpiInspectionDetail {
    return customDetails[kpi.code] ?? getKpiInspectionDetail(kpi);
  }

  function runToleranceScan(
    targetRows: KpiCatalogueRecord[],
    detailsOverride: Record<string, KpiInspectionDetail>,
    activePolicy: TolerancePolicy,
    source: EmailTriggerRecord['triggerSource'],
    forceEventSuffix?: string
  ) {
    const newEmails: EmailTriggerRecord[] = [];
    const newNotifs: EpmsNotification[] = [];

    targetRows.forEach((kpi) => {
      const detail = detailsOverride[kpi.code] ?? getKpiInspectionDetail(kpi);
      const breach = evaluateKpiTolerance(kpi, detail, activePolicy);
      if (!breach) return;

      const dedupeKey = `${kpi.code}:${breach.ruleCode}:${forceEventSuffix ?? 'base'}`;
      if (!forceEventSuffix && dispatchedRuleKeysRef.current.has(dedupeKey)) {
        return;
      }
      dispatchedRuleKeysRef.current.add(dedupeKey);

      const { email, notification } = buildAutomatedEmailTrigger(
        kpi,
        detail,
        breach,
        activePolicy,
        source,
        forceEventSuffix
      );
      newEmails.push(email);
      newNotifs.push(notification);
    });

    setLastTelemetryCheck(new Date().toLocaleTimeString());

    if (newEmails.length > 0) {
      setEmailOutbox((prev) => [...newEmails, ...prev]);
      setSelectedEmailPreview((curr) => curr ?? newEmails[0]);
      onPushNotifications?.(newNotifs);
      const criticalCount = newEmails.filter((e) => e.severity === 'CRITICAL').length;
      const top = newEmails[0];
      setLiveAlertToast({
        tone: criticalCount > 0 ? 'error' : 'warning',
        message:
          newEmails.length === 1
            ? `Real-Time Alert: ${top.kpiCode} (${top.scorePct.toFixed(1)}%) breached tolerance. ${
                activePolicy.autoEmailEnabled
                  ? `Auto-email dispatched to ${top.toEmail}.`
                  : 'Email suppressed by policy.'
              }`
            : `${newEmails.length} KPIs deviated beyond tolerance bands. ${
                activePolicy.autoEmailEnabled
                  ? `${newEmails.length} automated escalation emails dispatched.`
                  : 'Alerts logged (auto-email paused).'
              }`,
      });
    }
  }

  // Initial scan on mount and whenever tolerance policy changes
  useEffect(() => {
    dispatchedRuleKeysRef.current.clear();
    runToleranceScan(rows, customDetails, policy, 'AUTO_SCAN');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [policy.watchFloorPct, policy.criticalFloorPct, policy.maxQoqDropPct, policy.autoEmailEnabled]);

  // Real-time background telemetry heartbeat check
  useEffect(() => {
    if (!policy.liveMonitorEnabled) return;
    const timer = window.setInterval(() => {
      setLastTelemetryCheck(new Date().toLocaleTimeString());
    }, 15000);
    return () => window.clearInterval(timer);
  }, [policy.liveMonitorEnabled]);

  const activeBreaches = useMemo(() => {
    return rows
      .map((kpi) => {
        const detail = customDetails[kpi.code] ?? getKpiInspectionDetail(kpi);
        const breach = evaluateKpiTolerance(kpi, detail, policy);
        return breach ? { kpi, detail, breach } : null;
      })
      .filter((x): x is NonNullable<typeof x> => x !== null);
  }, [rows, customDetails, policy]);

  function handleSimulateLiveDeviation() {
    // Pick a currently healthy KPI (e.g. KPI-301 or KPI-402) or cycle KPI-204 into critical deviation
    const candidate =
      rows.find((r) => r.code === 'KPI-301' && r.scorePct >= policy.watchFloorPct) ??
      rows.find((r) => r.scorePct >= policy.watchFloorPct) ??
      rows[0];
    if (!candidate) return;

    const simulatedActual =
      candidate.polarity === 'HIGHER_BETTER'
        ? Number((candidate.target * 0.66).toFixed(1))
        : Number((candidate.target * 1.48).toFixed(1));
    const rawScore =
      candidate.polarity === 'HIGHER_BETTER'
        ? (simulatedActual / Math.max(0.01, candidate.target)) * 100
        : (candidate.target / Math.max(0.01, simulatedActual)) * 100;
    const nextScore = Math.min(120, Math.max(0, Number(rawScore.toFixed(1))));
    const updatedRow: KpiCatalogueRecord = {
      ...candidate,
      actual: simulatedActual,
      scorePct: nextScore,
      status: nextScore >= 80 ? 'ON_TRACK' : 'AT_RISK',
    };
    const nextRows = rows.map((r) => (r.id === updatedRow.id ? updatedRow : r));
    const existingDetail = resolveKpiDetail(candidate);
    const stamp = new Date().toISOString().slice(0, 16).replace('T', ' ');
    const nextDetail: KpiInspectionDetail = {
      ...existingDetail,
      historicalLogs: [
        ...existingDetail.historicalLogs,
        {
          id: `hl-live-${Date.now()}`,
          period: 'Q2 FY26 (Live)',
          target: candidate.target,
          actual: simulatedActual,
          scorePct: nextScore,
          status: nextScore >= 80 ? 'ON_TRACK' : 'AT_RISK',
          loggedBy: 'HCMIS Live Telemetry',
          loggedAt: stamp,
        },
      ],
      varianceNotes: [
        {
          id: `vn-live-${Date.now()}`,
          date: stamp.slice(0, 10),
          author: 'EPMS Real-Time Alert Engine',
          role: 'Automated Tolerance Monitor',
          tag: 'VARIANCE',
          note: `Real-time telemetry detected score deviation to ${nextScore.toFixed(1)}% (${simulatedActual}${candidate.unitMeasure} vs target ${candidate.target}${candidate.unitMeasure}).`,
          correctiveAction: `Automated email escalation dispatched to ${existingDetail.ownerAccountability.primaryOwner}.`,
        },
        ...existingDetail.varianceNotes,
      ],
    };
    const nextDetails = { ...customDetails, [candidate.code]: nextDetail };
    setRows(nextRows);
    setCustomDetails(nextDetails);
    if (selectedKpi?.id === updatedRow.id) setSelectedKpi(updatedRow);
    runToleranceScan([updatedRow], nextDetails, policy, 'LIVE_TELEMETRY', `live-${Date.now()}`);
  }

  function openKpiModal(kpi: KpiCatalogueRecord) {
    setSelectedKpi(kpi);
    setModalTab('overview');
    setSimActual(String(kpi.actual));
    setNoteForm({ tag: 'VARIANCE', note: '', correctiveAction: '' });
  }

  function applyActualUpdate(e: React.FormEvent) {
    e.preventDefault();
    if (!selectedKpi) return;
    const nextActual = Number(simActual);
    if (!Number.isFinite(nextActual) || nextActual <= 0) return;

    const rawScore =
      selectedKpi.polarity === 'HIGHER_BETTER'
        ? (nextActual / Math.max(0.01, selectedKpi.target)) * 100
        : (selectedKpi.target / Math.max(0.01, nextActual)) * 100;
    const clampedScore = Math.min(120, Math.max(0, Number(rawScore.toFixed(1))));
    const nextStatus: KpiCatalogueRecord['status'] = clampedScore >= 80 ? 'ON_TRACK' : 'AT_RISK';

    const updated: KpiCatalogueRecord = {
      ...selectedKpi,
      actual: nextActual,
      scorePct: clampedScore,
      status: nextStatus,
    };

    const existingDetail = resolveKpiDetail(selectedKpi);
    const nowStamp = new Date().toISOString().slice(0, 16).replace('T', ' ');
    const nextDetail: KpiInspectionDetail = {
      ...existingDetail,
      historicalLogs: [
        ...existingDetail.historicalLogs,
        {
          id: `hl-sim-${Date.now()}`,
          period: 'Q2 FY26 (Sim)',
          target: selectedKpi.target,
          actual: nextActual,
          scorePct: clampedScore,
          status: nextStatus === 'ON_TRACK' ? 'ON_TRACK' : 'AT_RISK',
          loggedBy: 'Yitamen Ayele',
          loggedAt: nowStamp,
        },
      ],
    };
    const nextDetails = {
      ...customDetails,
      [selectedKpi.code]: nextDetail,
    };

    setCustomDetails(nextDetails);
    setRows((prev) => prev.map((r) => (r.id === updated.id ? updated : r)));
    setSelectedKpi(updated);
    runToleranceScan([updated], nextDetails, policy, 'ACTUAL_SIMULATION', `sim-${Date.now()}`);
  }

  function handleAddVarianceNote(e: React.FormEvent) {
    e.preventDefault();
    if (!selectedKpi || !noteForm.note.trim()) return;
    const existingDetail = resolveKpiDetail(selectedKpi);
    const newEntry: KpiVarianceNote = {
      id: `vn-user-${Date.now()}`,
      date: new Date().toISOString().slice(0, 10),
      author: 'Yitamen Ayele',
      role: 'Director General · Executive Governance',
      tag: noteForm.tag,
      note: noteForm.note.trim(),
      correctiveAction: noteForm.correctiveAction.trim() || undefined,
    };
    setCustomDetails((prev) => ({
      ...prev,
      [selectedKpi.code]: {
        ...existingDetail,
        varianceNotes: [newEntry, ...existingDetail.varianceNotes],
      },
    }));
    setNoteForm({ tag: 'VARIANCE', note: '', correctiveAction: '' });
  }

  const rowPad = denseRows ? 'py-2' : 'py-3';
  const totalColSpan =
    6 +
    (visibleCols.objectiveCode ? 1 : 0) +
    (visibleCols.polarity ? 1 : 0) +
    (visibleCols.baseline ? 1 : 0) +
    (visibleCols.weightPct ? 1 : 0) +
    (visibleCols.frequency ? 1 : 0) +
    (visibleCols.qoqTrend ? 1 : 0);

  const selectedFormula = selectedKpi
    ? INITIAL_METRIC_DICTIONARY.find((m) => m.code === selectedKpi.code)
    : null;
  const selectedDetail = selectedKpi ? resolveKpiDetail(selectedKpi) : null;

  function renderKpiRow(kpi: KpiCatalogueRecord) {
    const band = classifyScoreThreshold(kpi.scorePct);
    const barPct = Math.min(100, Math.max(0, kpi.scorePct));
    const detail = resolveKpiDetail(kpi);
    const breach = evaluateKpiTolerance(kpi, detail, policy);
    const delta =
      kpi.polarity === 'HIGHER_BETTER'
        ? kpi.actual - kpi.target
        : kpi.target - kpi.actual;

    return (
      <tr
        key={kpi.id}
        onClick={() => openKpiModal(kpi)}
        className="border-b border-[#eaeef2] dark:border-slate-800 hover:bg-emerald-50/40 dark:hover:bg-slate-800/45 transition-colors cursor-pointer"
      >
        <td className={`px-3 ${rowPad} font-mono text-xs font-bold text-slate-900 dark:text-slate-100 whitespace-nowrap`}>
          {kpi.code}
        </td>
        <td className={`px-3 ${rowPad} text-xs text-slate-800 dark:text-slate-100 font-medium min-w-[230px]`}>
          <div>{kpi.name}</div>
          {!groupByPerspective && (
            <div className="text-[11px] text-slate-500 dark:text-slate-400 mt-0.5">
              {kpi.perspective}
            </div>
          )}
        </td>
        {visibleCols.objectiveCode && (
          <td className={`px-3 ${rowPad} font-mono text-xs text-slate-600 dark:text-slate-300 whitespace-nowrap`}>
            {kpi.objectiveCode}
          </td>
        )}
        {visibleCols.polarity && (
          <td className={`px-3 ${rowPad} text-[11px] text-slate-600 dark:text-slate-300 whitespace-nowrap`}>
            <span className="inline-flex items-center gap-1">
              {kpi.polarity === 'HIGHER_BETTER' ? (
                <TrendingUp className="w-3 h-3 text-[#16a34a]" />
              ) : (
                <TrendingDown className="w-3 h-3 text-sky-600" />
              )}
              <span>{kpi.polarity === 'HIGHER_BETTER' ? 'Higher ↑' : 'Lower ↓'}</span>
            </span>
          </td>
        )}
        {visibleCols.weightPct && (
          <td className={`px-3 ${rowPad} text-right font-mono text-xs text-slate-700 dark:text-slate-300 tabular-nums whitespace-nowrap`}>
            {kpi.weightPct}%
          </td>
        )}
        {visibleCols.baseline && (
          <td className={`px-3 ${rowPad} text-right font-mono text-xs text-slate-500 dark:text-slate-400 tabular-nums whitespace-nowrap`}>
            {kpi.baseline}
            {kpi.unitMeasure === '%' ? '%' : ` ${kpi.unitMeasure}`}
          </td>
        )}
        <td className={`px-3 ${rowPad} text-right font-mono text-xs text-slate-700 dark:text-slate-200 tabular-nums whitespace-nowrap`}>
          {kpi.target}
          {kpi.unitMeasure === '%' ? '%' : ` ${kpi.unitMeasure}`}
        </td>
        <td className={`px-3 ${rowPad} text-right font-mono text-xs font-semibold text-slate-900 dark:text-slate-100 tabular-nums whitespace-nowrap`}>
          <div>
            {kpi.actual}
            {kpi.unitMeasure === '%' ? '%' : ` ${kpi.unitMeasure}`}
          </div>
          <div
            className={`text-[10.5px] ${
              delta >= 0 ? 'text-emerald-700 dark:text-emerald-400' : 'text-red-700 dark:text-red-400'
            }`}
          >
            {delta >= 0 ? '+' : ''}
            {delta.toFixed(1)} vs tgt
          </div>
        </td>
        {visibleCols.frequency && (
          <td className={`px-3 ${rowPad} font-mono text-[11px] text-slate-500 dark:text-slate-400 whitespace-nowrap`}>
            {kpi.frequency}
          </td>
        )}
        {/* Inline Recharts QoQ Sparkline Cell */}
        {visibleCols.qoqTrend && (
          <td className={`px-3 ${rowPad}`}>
            <KpiSparklineCell
              kpiCode={kpi.code}
              logs={detail.historicalLogs}
              bandColor={band.barColor}
              watchFloorPct={policy.watchFloorPct}
            />
          </td>
        )}
        {/* Color-Coded Score Threshold Cell */}
        <td className={`px-3 ${rowPad} min-w-[165px]`}>
          <div className="flex items-center justify-between gap-2">
            <span
              className={`inline-flex items-center gap-1.5 px-2 py-0.5 rounded border text-[11px] font-semibold whitespace-nowrap ${band.badgeCls}`}
            >
              <span
                className="w-2 h-2 rounded-full shrink-0"
                style={{ backgroundColor: band.dotColor }}
              />
              <span>{band.label}</span>
            </span>
            <span
              className={`px-2 py-0.5 rounded font-mono text-xs font-bold tabular-nums ${band.cellBg}`}
            >
              {kpi.scorePct.toFixed(1)}%
            </span>
          </div>
          <div className="relative h-1.5 mt-1.5 rounded-full bg-slate-100 dark:bg-slate-800 overflow-hidden">
            <div
              className="h-full rounded-full transition-all duration-300"
              style={{ width: `${barPct}%`, backgroundColor: band.barColor }}
            />
            <span
              title="90% Exceeding threshold"
              className="absolute top-0 bottom-0 w-px bg-slate-500/60"
              style={{ left: '90%' }}
            />
          </div>
        </td>
        <td className={`px-3 ${rowPad} whitespace-nowrap`}>
          <div className="flex items-center gap-1.5">
            <InlineStatusBadge status={kpi.status} />
            {breach && (
              <span
                title={breach.summary}
                className={`inline-flex items-center gap-1 px-1.5 py-0.5 rounded text-[10px] font-bold border ${
                  breach.severity === 'CRITICAL'
                    ? 'bg-red-50 text-red-700 border-red-200 dark:bg-red-950/50 dark:text-red-300 dark:border-red-800'
                    : 'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800'
                }`}
              >
                <Mail className="w-2.5 h-2.5" />
                <span>ALERT</span>
              </span>
            )}
          </div>
        </td>
      </tr>
    );
  }

  return (
    <section className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl overflow-hidden">
      {/* Header & Threshold Legend */}
      <div className="px-5 py-4 border-b border-[#eaeef2] dark:border-[#22303e] flex flex-wrap items-start justify-between gap-3">
        <div>
          <div className="flex items-center gap-2">
            <h3 className="text-sm sm:text-[15px] font-semibold text-slate-900 dark:text-slate-100 tracking-tight">
              {title}
            </h3>
            <span className="px-2 py-0.5 rounded bg-slate-100 dark:bg-slate-800 font-mono text-[11px] font-semibold text-slate-700 dark:text-slate-300">
              {filteredRows.length} / {rows.length} KPIs
            </span>
          </div>
          <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">{subtitle}</p>
        </div>

        {/* Color-Coded Score Threshold Filter Pills */}
        <div className="flex flex-wrap items-center gap-1.5 no-print">
          <button
            type="button"
            onClick={() => setBandFilter('ALL')}
            className={`px-2.5 py-1 rounded-md border text-[11.5px] font-medium cursor-pointer transition-colors whitespace-nowrap ${
              bandFilter === 'ALL'
                ? 'bg-slate-900 text-white border-slate-900 dark:bg-slate-100 dark:text-slate-900'
                : 'bg-white dark:bg-[#0d141c] border-slate-200 dark:border-slate-700 text-slate-600 dark:text-slate-300 hover:border-slate-400'
            }`}
          >
            All ({rows.length})
          </button>
          {SCORE_THRESHOLD_BANDS.map((b) => {
            const active = bandFilter === b.key;
            return (
              <button
                key={b.key}
                type="button"
                onClick={() => setBandFilter((prev) => (prev === b.key ? 'ALL' : b.key))}
                className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border text-[11.5px] font-medium cursor-pointer transition-colors whitespace-nowrap ${
                  active
                    ? b.badgeCls + ' ring-1 ring-current'
                    : 'bg-white dark:bg-[#0d141c] border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-300 hover:border-slate-400'
                }`}
              >
                <span className="w-2 h-2 rounded-full" style={{ backgroundColor: b.dotColor }} />
                <span>
                  {b.label} ({b.rangeLabel})
                </span>
                <span className="font-mono font-bold tabular-nums">{bandCounts[b.key]}</span>
              </button>
            );
          })}
        </div>
      </div>

      {/* DevExpress-Inspired DataGrid Toolbar */}
      <div className="px-4 py-2.5 bg-[#f8fafc] dark:bg-[#0f1720] border-b border-[#eaeef2] dark:border-[#22303e] flex flex-wrap items-center justify-between gap-2.5 no-print">
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setGroupByPerspective((g) => !g)}
            className={`inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border text-xs font-medium cursor-pointer whitespace-nowrap ${
              groupByPerspective
                ? 'bg-[#ecfdf5] dark:bg-emerald-950/50 border-[#16a34a]/50 text-[#15803d] dark:text-emerald-300'
                : 'bg-white dark:bg-[#131b24] border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200'
            }`}
          >
            <Layers className="w-3.5 h-3.5" />
            <span>{groupByPerspective ? 'Grouped: Perspective' : 'Flat Grid'}</span>
          </button>

          <button
            type="button"
            onClick={() => setDenseRows((d) => !d)}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <SlidersHorizontal className="w-3.5 h-3.5" />
            <span>{denseRows ? 'Compact Rows' : 'Comfortable Rows'}</span>
          </button>

          {/* Column Chooser Popover Trigger */}
          <div className="relative">
            <button
              type="button"
              onClick={() => setChooserOpen((o) => !o)}
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
            >
              <Columns3 className="w-3.5 h-3.5" />
              <span>Columns</span>
            </button>
            {chooserOpen && (
              <div className="absolute left-0 top-9 z-30 w-52 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] shadow-lg p-2.5 space-y-1.5 text-xs">
                <div className="font-semibold text-slate-700 dark:text-slate-200 pb-1 border-b border-slate-100 dark:border-slate-800">
                  Column Chooser
                </div>
                {(
                  [
                    ['objectiveCode', 'Objective Code'],
                    ['polarity', 'Polarity Direction'],
                    ['weightPct', 'KPI Weight %'],
                    ['baseline', 'Baseline Value'],
                    ['qoqTrend', 'QoQ Trend Sparkline'],
                    ['frequency', 'Reporting Frequency'],
                  ] as const
                ).map(([key, lbl]) => (
                  <label key={key} className="flex items-center gap-2 py-0.5 cursor-pointer text-slate-700 dark:text-slate-200">
                    <input
                      type="checkbox"
                      checked={visibleCols[key]}
                      onChange={(e) =>
                        setVisibleCols((prev) => ({ ...prev, [key]: e.target.checked }))
                      }
                      className="accent-[#16a34a]"
                    />
                    <span>{lbl}</span>
                  </label>
                ))}
              </div>
            )}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <select
            aria-label="Filter by Balanced Scorecard Perspective"
            value={perspectiveFilter}
            onChange={(e) =>
              setPerspectiveFilter(e.target.value as 'ALL' | CanonicalPerspectiveCode)
            }
            className="px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 focus:outline-none focus:border-[#16a34a]"
          >
            <option value="ALL">All BSC Perspectives</option>
            {CANONICAL_PERSPECTIVES.map((p) => (
              <option key={p.code} value={p.code}>
                {p.label}
              </option>
            ))}
          </select>

          <div className="relative">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input
              type="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Search KPI matrix…"
              className="pl-8 pr-3 py-1.5 w-48 sm:w-56 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
            />
          </div>

          <button
            type="button"
            onClick={openAddKpiModal}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-[#16a34a]/50 bg-[#ecfdf5] dark:bg-emerald-950/40 text-[#15803d] dark:text-emerald-300 hover:bg-emerald-100 dark:hover:bg-emerald-900/40 text-xs font-semibold cursor-pointer whitespace-nowrap"
          >
            <Plus className="w-3.5 h-3.5" />
            <span>New KPI</span>
          </button>

          <button
            type="button"
            onClick={handleExportExcel}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <FileSpreadsheet className="w-3.5 h-3.5 text-[#16a34a]" />
            <span>Excel</span>
          </button>

          <button
            type="button"
            onClick={() =>
              exportRowsToCsv(
                filteredRows.map((k) => ({
                  Code: k.code,
                  KPI: k.name,
                  Perspective: k.perspective,
                  Objective: k.objectiveCode,
                  WeightPct: k.weightPct,
                  Baseline: k.baseline,
                  Target: k.target,
                  Actual: k.actual,
                  ScorePct: Number(k.scorePct.toFixed(1)),
                  ThresholdBand: classifyScoreThreshold(k.scorePct).label,
                  Status: k.status,
                })),
                `EPMS_KPI_Matrix_${cycleCode}.csv`
              )
            }
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <Download className="w-3.5 h-3.5 text-[#16a34a]" />
            <span>CSV</span>
          </button>

          <button
            type="button"
            onClick={handleExportPdf}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white text-xs font-semibold cursor-pointer whitespace-nowrap"
            title="Export branded DevExpress PDF report with company header and timestamps"
          >
            <FileText className="w-3.5 h-3.5" />
            <span>Export PDF</span>
          </button>
        </div>
      </div>

      {/* Real-Time Threshold Alert Monitor & Automated Email Trigger Bar */}
      <div className="px-4 py-2.5 bg-slate-50/80 dark:bg-[#0b121a] border-b border-[#eaeef2] dark:border-[#22303e] flex flex-wrap items-center justify-between gap-2.5 no-print">
        <div className="flex flex-wrap items-center gap-2 text-xs">
          <span
            className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border font-semibold ${
              policy.liveMonitorEnabled
                ? 'bg-emerald-50 text-emerald-800 border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-300 dark:border-emerald-800/70'
                : 'bg-slate-100 text-slate-600 border-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-700'
            }`}
          >
            <span
              className={`w-2 h-2 rounded-full ${
                policy.liveMonitorEnabled ? 'bg-[#16a34a] animate-pulse' : 'bg-slate-400'
              }`}
            />
            <Activity className="w-3.5 h-3.5" />
            <span>
              Real-Time Tolerance Monitor: {policy.liveMonitorEnabled ? 'ACTIVE' : 'PAUSED'}
            </span>
          </span>

          <span className="px-2 py-1 rounded-md bg-white dark:bg-[#131b24] border border-slate-200 dark:border-slate-700 text-[11px] font-mono text-slate-600 dark:text-slate-300">
            Watch &lt; {policy.watchFloorPct}% · Critical &lt; {policy.criticalFloorPct}% · QoQ ≤{' '}
            {policy.maxQoqDropPct}p
          </span>

          {activeBreaches.length > 0 ? (
            <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md bg-red-50 text-red-700 border border-red-200 dark:bg-red-950/40 dark:text-red-300 dark:border-red-800/70 text-[11.5px] font-semibold">
              <BellRing className="w-3.5 h-3.5" />
              <span>{activeBreaches.length} Active Deviation(s)</span>
            </span>
          ) : (
            <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md bg-emerald-50 text-emerald-700 border border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-300 dark:border-emerald-800/70 text-[11.5px] font-semibold">
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>All KPIs Within Tolerance</span>
            </span>
          )}

          <span className="hidden xl:inline text-[11px] text-slate-400 dark:text-slate-500 font-mono">
            Checked {lastTelemetryCheck}
          </span>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={handleSimulateLiveDeviation}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-amber-300 dark:border-amber-800 bg-amber-50 dark:bg-amber-950/40 text-amber-800 dark:text-amber-300 hover:bg-amber-100 dark:hover:bg-amber-900/40 text-xs font-semibold cursor-pointer whitespace-nowrap"
            title="Simulate a live telemetry score deviation to test real-time alerts and automated email dispatch"
          >
            <Zap className="w-3.5 h-3.5" />
            <span>Simulate Deviation</span>
          </button>

          <button
            type="button"
            onClick={() => {
              setPolicyDraft(policy);
              setPolicyModalOpen(true);
            }}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <Settings2 className="w-3.5 h-3.5 text-slate-500" />
            <span>Tolerance Rules</span>
          </button>

          <button
            type="button"
            onClick={() => setOutboxModalOpen(true)}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-xs font-semibold text-slate-800 dark:text-slate-100 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <Mail className="w-3.5 h-3.5 text-[#16a34a]" />
            <span>Email Triggers</span>
            <span className="px-1.5 py-0.2 rounded bg-[#16a34a] text-white font-mono text-[10.5px] tabular-nums">
              {emailOutbox.length}
            </span>
          </button>
        </div>
      </div>

      {liveAlertToast && (
        <div className="px-4 pt-3 no-print">
          <ToastBanner
            message={liveAlertToast.message}
            tone={liveAlertToast.tone}
            onDismiss={() => setLiveAlertToast(null)}
          />
        </div>
      )}

      {exportNotice && (
        <div className="px-4 pt-3 no-print">
          <ToastBanner
            message={exportNotice}
            tone="success"
            onDismiss={() => setExportNotice(null)}
          />
        </div>
      )}

      {/* Data Grid Table */}
      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-left">
          <thead>
            <tr className="bg-[#f1f5f9] dark:bg-[#0d141c] border-b border-[#d0d7de] dark:border-slate-700 text-[11px] font-bold uppercase tracking-wider text-slate-600 dark:text-slate-300">
              <th className="px-3 py-2.5 whitespace-nowrap">
                <button type="button" onClick={() => handleSort('code')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>Code</span>
                  {renderSortIcon('code')}
                </button>
              </th>
              <th className="px-3 py-2.5 whitespace-nowrap">
                <button type="button" onClick={() => handleSort('name')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>KPI Measure</span>
                  {renderSortIcon('name')}
                </button>
              </th>
              {visibleCols.objectiveCode && <th className="px-3 py-2.5 whitespace-nowrap">Objective</th>}
              {visibleCols.polarity && <th className="px-3 py-2.5 whitespace-nowrap">Polarity</th>}
              {visibleCols.weightPct && (
                <th className="px-3 py-2.5 text-right whitespace-nowrap">
                  <button type="button" onClick={() => handleSort('weightPct')} className="inline-flex items-center gap-1 cursor-pointer">
                    <span>Weight</span>
                    {renderSortIcon('weightPct')}
                  </button>
                </th>
              )}
              {visibleCols.baseline && <th className="px-3 py-2.5 text-right whitespace-nowrap">Baseline</th>}
              <th className="px-3 py-2.5 text-right whitespace-nowrap">
                <button type="button" onClick={() => handleSort('target')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>Target</span>
                  {renderSortIcon('target')}
                </button>
              </th>
              <th className="px-3 py-2.5 text-right whitespace-nowrap">
                <button type="button" onClick={() => handleSort('actual')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>Actual</span>
                  {renderSortIcon('actual')}
                </button>
              </th>
              {visibleCols.frequency && <th className="px-3 py-2.5 whitespace-nowrap">Cycle</th>}
              {visibleCols.qoqTrend && (
                <th className="px-3 py-2.5 whitespace-nowrap">QoQ Trend (6Q)</th>
              )}
              <th className="px-3 py-2.5 whitespace-nowrap">
                <button type="button" onClick={() => handleSort('scorePct')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>Score Threshold</span>
                  {renderSortIcon('scorePct')}
                </button>
              </th>
              <th className="px-3 py-2.5 whitespace-nowrap">
                <button type="button" onClick={() => handleSort('status')} className="inline-flex items-center gap-1 cursor-pointer">
                  <span>Status</span>
                  {renderSortIcon('status')}
                </button>
              </th>
            </tr>
          </thead>
          <tbody>
            {filteredRows.length === 0 ? (
              <tr>
                <td colSpan={totalColSpan} className="px-4 py-8 text-center text-xs text-slate-500 dark:text-slate-400">
                  No KPIs match the active search or threshold filter.
                </td>
              </tr>
            ) : groupByPerspective ? (
              groupedData.map((grp) => {
                const isCollapsed = !!collapsedGroups[grp.perspective];
                const grpBand = classifyScoreThreshold(grp.avgScore);
                return (
                  <React.Fragment key={grp.perspective}>
                    <tr className="bg-slate-50/90 dark:bg-[#101923] border-b border-slate-200 dark:border-slate-800">
                      <td colSpan={totalColSpan} className="px-3 py-2">
                        <button
                          type="button"
                          onClick={() =>
                            setCollapsedGroups((prev) => ({
                              ...prev,
                              [grp.perspective]: !prev[grp.perspective],
                            }))
                          }
                          className="w-full flex flex-wrap items-center justify-between gap-2 text-left cursor-pointer"
                        >
                          <span className="inline-flex items-center gap-2 text-xs font-bold text-slate-900 dark:text-slate-100">
                            {isCollapsed ? (
                              <ChevronRight className="w-3.5 h-3.5 text-slate-500" />
                            ) : (
                              <ChevronDown className="w-3.5 h-3.5 text-slate-500" />
                            )}
                            <span>{grp.perspective}</span>
                            <span className="font-normal text-slate-500 dark:text-slate-400">
                              ({grp.items.length} KPIs · {grp.totalWeight}% total weight)
                            </span>
                          </span>
                          <span className={`px-2 py-0.5 rounded border text-[11px] font-mono font-bold tabular-nums ${grpBand.badgeCls}`}>
                            Group Mean: {grp.avgScore.toFixed(1)}% ({grpBand.label})
                          </span>
                        </button>
                      </td>
                    </tr>
                    {!isCollapsed && grp.items.map(renderKpiRow)}
                  </React.Fragment>
                );
              })
            ) : (
              filteredRows.map(renderKpiRow)
            )}
          </tbody>
        </table>
      </div>

      {/* Footer Summary Strip */}
      <div className="px-4 py-2.5 bg-[#f8fafc] dark:bg-[#0f1720] border-t border-[#eaeef2] dark:border-[#22303e] flex flex-wrap items-center justify-between gap-2 text-[11.5px] text-slate-500 dark:text-slate-400">
        <span>Click any KPI row to inspect formula specification and test threshold sensitivity.</span>
        <span className="font-mono tabular-nums font-semibold text-slate-700 dark:text-slate-200">
          Weighted Mean:{' '}
          {(
            filteredRows.reduce((s, r) => s + r.scorePct * r.weightPct, 0) /
            Math.max(
              1,
              filteredRows.reduce((s, r) => s + r.weightPct, 0)
            )
          ).toFixed(1)}
          %
        </span>
      </div>

      {/* Detailed KPI Inspection Modal: Overview, Historical Logs, Variance Notes, Owner Accountability */}
      <ModalDialog
        open={!!selectedKpi}
        title={selectedKpi ? `${selectedKpi.code} — ${selectedKpi.name}` : ''}
        subtitle={
          selectedKpi
            ? `${selectedKpi.perspective} · Linked Objective ${selectedKpi.objectiveCode} · Weight ${selectedKpi.weightPct}%`
            : ''
        }
        maxWidth="max-w-3xl"
        onClose={() => setSelectedKpi(null)}
      >
        {selectedKpi && selectedDetail && (
          <div className="space-y-4 text-xs">
            {/* Modal Navigation Tabs */}
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-200 dark:border-slate-800 pb-2.5">
              <div className="flex flex-wrap items-center gap-1.5">
                {(
                  [
                    { id: 'overview', label: 'Overview & Simulator', icon: <SlidersHorizontal className="w-3.5 h-3.5" /> },
                    {
                      id: 'history',
                      label: `Historical Logs (${selectedDetail.historicalLogs.length})`,
                      icon: <History className="w-3.5 h-3.5" />,
                    },
                    {
                      id: 'variance',
                      label: `Variance Notes (${selectedDetail.varianceNotes.length})`,
                      icon: <MessageSquarePlus className="w-3.5 h-3.5" />,
                    },
                    {
                      id: 'owner',
                      label: 'Owner Accountability',
                      icon: <UserCheck className="w-3.5 h-3.5" />,
                    },
                  ] as const
                ).map((t) => (
                  <button
                    key={t.id}
                    type="button"
                    onClick={() => setModalTab(t.id)}
                    className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md font-semibold transition-colors cursor-pointer whitespace-nowrap ${
                      modalTab === t.id
                        ? 'bg-[#16a34a] text-white'
                        : 'bg-slate-100 dark:bg-slate-800/80 text-slate-700 dark:text-slate-300 hover:bg-slate-200 dark:hover:bg-slate-700'
                    }`}
                  >
                    {t.icon}
                    <span>{t.label}</span>
                  </button>
                ))}
              </div>

              <button
                type="button"
                onClick={() => {
                  const filename = exportKpiMatrixPdf({
                    rows: [selectedKpi],
                    cycleCode,
                    filterLabel: `Single Metric Dossier (${selectedKpi.code})`,
                  });
                  setExportNotice(`Exported KPI dossier PDF (${filename}).`);
                }}
                className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 hover:border-[#16a34a] font-semibold cursor-pointer whitespace-nowrap"
              >
                <FileText className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Metric PDF</span>
              </button>
            </div>

            {/* Tab 1: Overview & Simulator */}
            {modalTab === 'overview' && (
              <div className="space-y-4">
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-slate-500 dark:text-slate-400">Baseline</div>
                    <div className="font-mono font-bold text-sm text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                      {selectedKpi.baseline}
                      {selectedKpi.unitMeasure}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-slate-500 dark:text-slate-400">Target</div>
                    <div className="font-mono font-bold text-sm text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                      {selectedKpi.target}
                      {selectedKpi.unitMeasure}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-slate-500 dark:text-slate-400">Current Actual</div>
                    <div className="font-mono font-bold text-sm text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                      {selectedKpi.actual}
                      {selectedKpi.unitMeasure}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-slate-500 dark:text-slate-400">Threshold Band</div>
                    <div className="font-mono font-bold text-sm text-[#16a34a] dark:text-emerald-400 mt-0.5 tabular-nums">
                      {selectedKpi.scorePct.toFixed(1)}% ({classifyScoreThreshold(selectedKpi.scorePct).label})
                    </div>
                  </div>
                </div>

                {selectedFormula && (
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e] space-y-1">
                    <div className="font-semibold text-slate-800 dark:text-slate-200">
                      Calculation Formula & Telemetry Source
                    </div>
                    <div className="font-mono text-[11px] text-[#15803d] dark:text-emerald-300">
                      {selectedFormula.formula}
                    </div>
                    <div className="text-[11px] text-slate-500 dark:text-slate-400">
                      Source: {selectedFormula.dataSource} · Forecast Confidence: {selectedFormula.confidencePct}%
                    </div>
                  </div>
                )}

                <form
                  onSubmit={applyActualUpdate}
                  className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 flex flex-wrap items-end gap-3"
                >
                  <label className="flex-1 min-w-[180px]">
                    <span className="block font-semibold text-slate-700 dark:text-slate-200 mb-1">
                      Simulate / Log Actual Value ({selectedKpi.unitMeasure})
                    </span>
                    <input
                      type="number"
                      step="0.1"
                      value={simActual}
                      onChange={(e) => setSimActual(e.target.value)}
                      className="w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono text-xs text-slate-900 dark:text-slate-100"
                    />
                  </label>
                  <button
                    type="submit"
                    className="px-4 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold cursor-pointer whitespace-nowrap"
                  >
                    Recalculate &amp; Log Score
                  </button>
                </form>
              </div>
            )}

            {/* Tab 2: Historical Logs */}
            {modalTab === 'history' && (
              <div className="space-y-3">
                {/* Visual Quarter-by-Quarter Score Trajectory Bar */}
                <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e]">
                  <div className="flex items-center justify-between mb-2">
                    <span className="font-semibold text-slate-800 dark:text-slate-100">
                      Multi-Quarter Score Progression
                    </span>
                    <span className="text-[11px] text-slate-500 dark:text-slate-400">
                      90% Exceeding Threshold Line
                    </span>
                  </div>
                  <div className="grid grid-cols-3 sm:grid-cols-6 gap-2">
                    {selectedDetail.historicalLogs.map((log) => {
                      const band = classifyScoreThreshold(log.scorePct);
                      return (
                        <div
                          key={log.id}
                          className="p-2 rounded-md border border-slate-200 dark:border-slate-800 bg-white dark:bg-[#131b24]"
                        >
                          <div className="text-[10.5px] font-semibold text-slate-500 dark:text-slate-400">
                            {log.period}
                          </div>
                          <div className="font-mono text-xs font-bold tabular-nums mt-0.5 text-slate-900 dark:text-slate-100">
                            {log.scorePct.toFixed(1)}%
                          </div>
                          <div className="h-1.5 rounded-full bg-slate-100 dark:bg-slate-800 mt-1.5 overflow-hidden">
                            <div
                              className="h-full rounded-full"
                              style={{
                                width: `${Math.min(100, log.scorePct)}%`,
                                backgroundColor: band.barColor,
                              }}
                            />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                </div>

                {/* Historical Logs Table */}
                <div className="overflow-x-auto border border-slate-200 dark:border-slate-800 rounded-lg">
                  <table className="w-full border-collapse text-left">
                    <thead>
                      <tr className="bg-slate-50 dark:bg-[#0d141c] border-b border-slate-200 dark:border-slate-800 text-[10.5px] uppercase text-slate-500 dark:text-slate-400">
                        <th className="px-3 py-2">Period</th>
                        <th className="px-3 py-2 text-right">Target</th>
                        <th className="px-3 py-2 text-right">Reported Actual</th>
                        <th className="px-3 py-2 text-right">Score %</th>
                        <th className="px-3 py-2">Band / Status</th>
                        <th className="px-3 py-2">Submitted By</th>
                        <th className="px-3 py-2">Timestamp</th>
                      </tr>
                    </thead>
                    <tbody>
                      {selectedDetail.historicalLogs.map((log) => {
                        const band = classifyScoreThreshold(log.scorePct);
                        return (
                          <tr
                            key={log.id}
                            className="border-b border-slate-100 dark:border-slate-800/80 last:border-b-0"
                          >
                            <td className="px-3 py-2 font-mono font-semibold text-slate-900 dark:text-slate-100">
                              {log.period}
                            </td>
                            <td className="px-3 py-2 text-right font-mono tabular-nums text-slate-600 dark:text-slate-300">
                              {log.target}
                              {selectedKpi.unitMeasure === '%' ? '%' : ` ${selectedKpi.unitMeasure}`}
                            </td>
                            <td className="px-3 py-2 text-right font-mono font-semibold tabular-nums text-slate-900 dark:text-slate-100">
                              {log.actual}
                              {selectedKpi.unitMeasure === '%' ? '%' : ` ${selectedKpi.unitMeasure}`}
                            </td>
                            <td className="px-3 py-2 text-right font-mono font-bold tabular-nums">
                              <span className={`px-1.5 py-0.5 rounded ${band.cellBg}`}>
                                {log.scorePct.toFixed(1)}%
                              </span>
                            </td>
                            <td className="px-3 py-2">
                              <InlineStatusBadge status={log.status} />
                            </td>
                            <td className="px-3 py-2 text-slate-700 dark:text-slate-300">
                              {log.loggedBy}
                            </td>
                            <td className="px-3 py-2 font-mono text-[11px] text-slate-500 dark:text-slate-400 whitespace-nowrap">
                              {log.loggedAt}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              </div>
            )}

            {/* Tab 3: Variance Notes & Corrective Actions */}
            {modalTab === 'variance' && (
              <div className="space-y-3">
                <div className="space-y-2.5 max-h-64 overflow-y-auto pr-1">
                  {selectedDetail.varianceNotes.map((vn) => {
                    const tagColors = {
                      VERIFIED:
                        'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800',
                      VARIANCE:
                        'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800',
                      ROOT_CAUSE:
                        'bg-red-50 text-red-700 border-red-200 dark:bg-red-950/50 dark:text-red-300 dark:border-red-800',
                      ACTION_PLAN:
                        'bg-sky-50 text-sky-700 border-sky-200 dark:bg-sky-950/50 dark:text-sky-300 dark:border-sky-800',
                    }[vn.tag];
                    return (
                      <div
                        key={vn.id}
                        className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0e151e] space-y-1.5"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div className="flex items-center gap-2">
                            <span className={`px-2 py-0.5 rounded border text-[10.5px] font-bold ${tagColors}`}>
                              {vn.tag.replace(/_/g, ' ')}
                            </span>
                            <span className="font-semibold text-slate-900 dark:text-slate-100">
                              {vn.author}
                            </span>
                            <span className="text-slate-500 dark:text-slate-400">· {vn.role}</span>
                          </div>
                          <span className="font-mono text-[11px] text-slate-500 dark:text-slate-400">
                            {vn.date}
                          </span>
                        </div>
                        <p className="text-slate-700 dark:text-slate-200 leading-relaxed">
                          {vn.note}
                        </p>
                        {vn.correctiveAction && (
                          <div className="px-2.5 py-1.5 rounded bg-emerald-50/70 dark:bg-emerald-950/30 border border-emerald-200/80 dark:border-emerald-900/60 text-emerald-800 dark:text-emerald-200 text-[11.5px]">
                            <span className="font-semibold">Corrective Action:</span>{' '}
                            {vn.correctiveAction}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>

                {/* Add Variance Note Form */}
                <form
                  onSubmit={handleAddVarianceNote}
                  className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 space-y-2.5"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="font-semibold text-slate-800 dark:text-slate-100">
                      Record Governance Variance Note
                    </span>
                    <select
                      value={noteForm.tag}
                      onChange={(e) =>
                        setNoteForm((f) => ({
                          ...f,
                          tag: e.target.value as KpiVarianceNote['tag'],
                        }))
                      }
                      className="px-2.5 py-1 rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-xs font-medium text-slate-800 dark:text-slate-100"
                    >
                      <option value="VARIANCE">VARIANCE</option>
                      <option value="ROOT_CAUSE">ROOT CAUSE</option>
                      <option value="ACTION_PLAN">ACTION PLAN</option>
                      <option value="VERIFIED">VERIFIED</option>
                    </select>
                  </div>
                  <textarea
                    rows={2}
                    required
                    value={noteForm.note}
                    onChange={(e) => setNoteForm((f) => ({ ...f, note: e.target.value }))}
                    placeholder="Enter performance variance explanation or audit observation…"
                    className="w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-900 dark:text-slate-100"
                  />
                  <div className="flex flex-wrap items-center gap-2">
                    <input
                      type="text"
                      value={noteForm.correctiveAction}
                      onChange={(e) =>
                        setNoteForm((f) => ({ ...f, correctiveAction: e.target.value }))
                      }
                      placeholder="Optional corrective action or escalation milestone…"
                      className="flex-1 min-w-[200px] px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-900 dark:text-slate-100"
                    />
                    <button
                      type="submit"
                      className="px-3.5 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold cursor-pointer whitespace-nowrap"
                    >
                      Append Variance Note
                    </button>
                  </div>
                </form>
              </div>
            )}

            {/* Tab 4: Owner Accountability */}
            {modalTab === 'owner' && (
              <div className="space-y-3">
                <div className="p-4 rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] flex flex-wrap items-center justify-between gap-4">
                  <div className="flex items-center gap-3">
                    <div className="w-11 h-11 rounded-full bg-[#16a34a] text-white font-bold flex items-center justify-center text-sm shrink-0">
                      {selectedDetail.ownerAccountability.primaryOwner
                        .split(' ')
                        .map((n) => n[0])
                        .slice(0, 2)
                        .join('')}
                    </div>
                    <div>
                      <div className="text-sm font-bold text-slate-900 dark:text-slate-100">
                        {selectedDetail.ownerAccountability.primaryOwner}
                      </div>
                      <div className="text-xs text-slate-600 dark:text-slate-300">
                        {selectedDetail.ownerAccountability.ownerRole} ·{' '}
                        {selectedDetail.ownerAccountability.directorate}
                      </div>
                      <div className="inline-flex items-center gap-1.5 text-[11px] text-[#15803d] dark:text-emerald-400 mt-1 font-mono">
                        <Mail className="w-3 h-3" />
                        <span>{selectedDetail.ownerAccountability.ownerEmail}</span>
                      </div>
                    </div>
                  </div>
                  <InlineStatusBadge status={selectedKpi.status} />
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-[11px] text-slate-500 dark:text-slate-400">
                      Executive Sponsor (Escalation Tier)
                    </div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100 mt-1">
                      {selectedDetail.ownerAccountability.executiveSponsor}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-[11px] text-slate-500 dark:text-slate-400">
                      Data Steward &amp; Telemetry Custodian
                    </div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100 mt-1">
                      {selectedDetail.ownerAccountability.dataSteward}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-[11px] text-slate-500 dark:text-slate-400 inline-flex items-center gap-1">
                      <ShieldCheck className="w-3.5 h-3.5 text-[#16a34a]" />
                      <span>Evidence Verification Standard</span>
                    </div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100 mt-1">
                      {selectedDetail.ownerAccountability.verificationLevel}
                    </div>
                  </div>
                  <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                    <div className="text-[11px] text-slate-500 dark:text-slate-400 inline-flex items-center gap-1">
                      <Clock className="w-3.5 h-3.5 text-sky-600" />
                      <span>Reporting SLA &amp; Cutoff</span>
                    </div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100 mt-1">
                      {selectedDetail.ownerAccountability.slaCadence}
                    </div>
                  </div>
                </div>
              </div>
            )}
          </div>
        )}
      </ModalDialog>

      {/* Automated Email Trigger Outbox & Alert Audit Modal */}
      <ModalDialog
        open={outboxModalOpen}
        title="Automated Email Triggers & Threshold Escalation Log"
        subtitle="Real-time SMTP/TLS notifications dispatched automatically when KPI scores breach defined tolerance bands."
        maxWidth="max-w-3xl"
        onClose={() => setOutboxModalOpen(false)}
      >
        <div className="space-y-4 text-xs">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-2">
              <span className="px-2.5 py-1 rounded bg-slate-100 dark:bg-slate-800 font-mono font-semibold text-slate-800 dark:text-slate-200">
                Total Dispatches: {emailOutbox.length}
              </span>
              <span className="px-2.5 py-1 rounded bg-emerald-50 dark:bg-emerald-950/40 text-emerald-700 dark:text-emerald-300 font-semibold">
                CC Executive: {policy.ccExecutiveEmail}
              </span>
            </div>
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => {
                  dispatchedRuleKeysRef.current.clear();
                  runToleranceScan(rows, customDetails, policy, 'AUTO_SCAN', `manual-${Date.now()}`);
                }}
                className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold cursor-pointer whitespace-nowrap"
              >
                <Send className="w-3.5 h-3.5" />
                <span>Re-Scan &amp; Dispatch</span>
              </button>
              <button
                type="button"
                onClick={() =>
                  exportRowsToCsv(
                    emailOutbox.map((e) => ({
                      MessageId: e.messageId,
                      KPI: e.kpiCode,
                      Severity: e.severity,
                      Rule: e.ruleCode,
                      ScorePct: e.scorePct,
                      Threshold: e.toleranceThreshold,
                      To: e.toEmail,
                      CC: e.ccEmails.join('; '),
                      Subject: e.subject,
                      Status: e.deliveryStatus,
                      TriggeredAt: e.triggeredAt,
                    })),
                    `EPMS_Email_Alerts_${cycleCode}.csv`
                  )
                }
                className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 hover:border-[#16a34a] font-semibold cursor-pointer whitespace-nowrap"
              >
                <Download className="w-3.5 h-3.5 text-[#16a34a]" />
                <span>Export Log CSV</span>
              </button>
            </div>
          </div>

          {emailOutbox.length === 0 ? (
            <div className="p-6 text-center rounded-lg border border-dashed border-slate-200 dark:border-slate-700 text-slate-500">
              No KPI tolerance breaches have triggered email alerts yet.
            </div>
          ) : (
            <div className="grid grid-cols-1 lg:grid-cols-12 gap-3">
              <div className="lg:col-span-6 space-y-2 max-h-72 overflow-y-auto pr-1">
                {emailOutbox.map((em) => {
                  const active = selectedEmailPreview?.id === em.id;
                  return (
                    <button
                      key={em.id}
                      type="button"
                      onClick={() => setSelectedEmailPreview(em)}
                      className={`w-full text-left p-2.5 rounded-lg border transition-colors cursor-pointer ${
                        active
                          ? 'border-[#16a34a] bg-emerald-50/50 dark:bg-emerald-950/30'
                          : 'border-slate-200 dark:border-slate-800 hover:bg-slate-50 dark:hover:bg-slate-800/40'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-mono font-bold text-slate-900 dark:text-slate-100">
                          {em.kpiCode} · {em.scorePct.toFixed(1)}%
                        </span>
                        <span
                          className={`px-1.5 py-0.5 rounded text-[10px] font-bold ${
                            em.severity === 'CRITICAL'
                              ? 'bg-red-100 text-red-700 dark:bg-red-950/60 dark:text-red-300'
                              : 'bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300'
                          }`}
                        >
                          {em.severity}
                        </span>
                      </div>
                      <div className="text-[11px] font-medium text-slate-700 dark:text-slate-200 truncate mt-1">
                        To: {em.toName} ({em.toEmail})
                      </div>
                      <div className="flex items-center justify-between text-[10.5px] text-slate-500 dark:text-slate-400 mt-1 font-mono">
                        <span>{em.deliveryStatus.replace(/_/g, ' ')}</span>
                        <span>{em.triggeredAt}</span>
                      </div>
                    </button>
                  );
                })}
              </div>

              <div className="lg:col-span-6 p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e] space-y-2">
                {selectedEmailPreview ? (
                  <>
                    <div className="font-semibold text-slate-900 dark:text-slate-100">
                      {selectedEmailPreview.subject}
                    </div>
                    <div className="space-y-0.5 text-[11px] text-slate-600 dark:text-slate-300 font-mono">
                      <div>
                        <strong>Message-ID:</strong> {selectedEmailPreview.messageId}
                      </div>
                      <div>
                        <strong>To:</strong> {selectedEmailPreview.toEmail}
                      </div>
                      <div>
                        <strong>CC:</strong>{' '}
                        {selectedEmailPreview.ccEmails.length
                          ? selectedEmailPreview.ccEmails.join(', ')
                          : '—'}
                      </div>
                      <div>
                        <strong>Trigger:</strong> {selectedEmailPreview.triggerSource} ·{' '}
                        {selectedEmailPreview.ruleCode}
                      </div>
                    </div>
                    <pre className="p-2.5 rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24] text-[11px] font-mono whitespace-pre-wrap text-slate-800 dark:text-slate-200 leading-relaxed">
                      {selectedEmailPreview.bodyPreview}
                    </pre>
                  </>
                ) : (
                  <div className="text-slate-500">Select a dispatch record to preview payload.</div>
                )}
              </div>
            </div>
          )}
        </div>
      </ModalDialog>

      {/* Tolerance Band & Auto-Email Policy Configuration Modal */}
      <ModalDialog
        open={policyModalOpen}
        title="Configure KPI Tolerance Bands & Auto-Email Rules"
        subtitle="Define breach floors and automated executive email recipients for real-time KPI governance."
        onClose={() => setPolicyModalOpen(false)}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            setPolicy(policyDraft);
            setPolicyModalOpen(false);
            setLiveAlertToast({
              tone: 'success',
              message: `Tolerance policy saved (Watch < ${policyDraft.watchFloorPct}%, Critical < ${policyDraft.criticalFloorPct}%).`,
            });
          }}
          className="space-y-4 text-xs"
        >
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Watch Floor (%)
              </span>
              <input
                type="number"
                min={50}
                max={95}
                step={1}
                value={policyDraft.watchFloorPct}
                onChange={(e) =>
                  setPolicyDraft((p) => ({ ...p, watchFloorPct: Number(e.target.value) || 80 }))
                }
                className="mt-1 w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Critical Floor (%)
              </span>
              <input
                type="number"
                min={30}
                max={89}
                step={1}
                value={policyDraft.criticalFloorPct}
                onChange={(e) =>
                  setPolicyDraft((p) => ({ ...p, criticalFloorPct: Number(e.target.value) || 70 }))
                }
                className="mt-1 w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Max QoQ Drop (pts)
              </span>
              <input
                type="number"
                min={-25}
                max={0}
                step={0.5}
                value={policyDraft.maxQoqDropPct}
                onChange={(e) =>
                  setPolicyDraft((p) => ({ ...p, maxQoqDropPct: Number(e.target.value) || -2 }))
                }
                className="mt-1 w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
          </div>

          <label className="block">
            <span className="font-semibold text-slate-700 dark:text-slate-200">
              Executive Escalation CC Email
            </span>
            <input
              type="email"
              value={policyDraft.ccExecutiveEmail}
              onChange={(e) =>
                setPolicyDraft((p) => ({ ...p, ccExecutiveEmail: e.target.value }))
              }
              className="mt-1 w-full px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
            />
          </label>

          <div className="flex flex-wrap gap-4 pt-1">
            <label className="inline-flex items-center gap-2 cursor-pointer font-medium text-slate-700 dark:text-slate-200">
              <input
                type="checkbox"
                checked={policyDraft.autoEmailEnabled}
                onChange={(e) =>
                  setPolicyDraft((p) => ({ ...p, autoEmailEnabled: e.target.checked }))
                }
                className="accent-[#16a34a]"
              />
              <span>Automatically trigger SMTP escalation emails on breach</span>
            </label>
            <label className="inline-flex items-center gap-2 cursor-pointer font-medium text-slate-700 dark:text-slate-200">
              <input
                type="checkbox"
                checked={policyDraft.liveMonitorEnabled}
                onChange={(e) =>
                  setPolicyDraft((p) => ({ ...p, liveMonitorEnabled: e.target.checked }))
                }
                className="accent-[#16a34a]"
              />
              <span>Enable real-time tolerance telemetry heartbeat</span>
            </label>
          </div>

          <div className="flex justify-end gap-2 pt-2 border-t border-slate-200 dark:border-slate-800">
            <button
              type="button"
              onClick={() => setPolicyModalOpen(false)}
              className="px-3.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 font-semibold cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              className="px-4 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold cursor-pointer"
            >
              Save Tolerance Policy
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Add KPI Modal with Mandatory BSC Perspective Classification & Real-Time Duplicate Checks */}
      <ModalDialog
        open={addKpiOpen}
        title="Add KPI to Executive Matrix"
        subtitle="Mandatory Balanced Scorecard perspective assignment with filtered objective selection and live duplicate checks."
        maxWidth="max-w-xl"
        onClose={() => setAddKpiOpen(false)}
      >
        <form onSubmit={handleCreateMatrixKpi} className="space-y-3.5 text-xs">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 p-3 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50/70 dark:bg-[#0e151e]">
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                BSC Perspective <span className="text-red-500">*</span>
              </span>
              <select
                required
                value={newKpiForm.perspective}
                onChange={(e) => {
                  const nextPersp = e.target.value as CanonicalPerspectiveCode | '';
                  const matchingObjs = nextPersp
                    ? filterByPerspective(STRATEGIC_OBJECTIVES, nextPersp)
                    : [];
                  setNewKpiForm((f) => ({
                    ...f,
                    perspective: nextPersp,
                    objectiveCode: matchingObjs[0]?.code ?? '',
                  }));
                }}
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24]"
              >
                <option value="">Select perspective…</option>
                {CANONICAL_PERSPECTIVES.map((p) => (
                  <option key={p.code} value={p.code}>
                    {p.label}
                  </option>
                ))}
              </select>
            </label>

            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Strategic Objective (filtered) <span className="text-red-500">*</span>
              </span>
              <select
                required
                value={newKpiForm.objectiveCode}
                onChange={(e) =>
                  setNewKpiForm((f) => ({ ...f, objectiveCode: e.target.value }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#131b24]"
              >
                <option value="">Select objective…</option>
                {filteredObjectivesForNewKpi.map((o) => (
                  <option key={o.id} value={o.code}>
                    {o.code} — {o.title.slice(0, 42)}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <DuplicateWarningBanner
            entityLabel="KPI"
            result={newKpiDuplicateCheck}
            onReuse={handleReuseMatrixKpi}
            reuseLabel="Reuse & Inspect"
          />

          {!newKpiDuplicateCheck.hasExactDuplicate && matchingOrgObjectives.matches.length > 0 && (
            <div className="rounded-lg border border-sky-200 dark:border-sky-800/70 bg-sky-50/80 dark:bg-sky-950/35 px-3 py-2 text-[11.5px] text-sky-900 dark:text-sky-200 space-y-1.5">
              <div className="font-semibold">
                Matching Organizational Objective in {PERSPECTIVE_LABEL_MAP[newKpiForm.perspective as CanonicalPerspectiveCode]}
              </div>
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="truncate">
                  <strong className="font-mono">{matchingOrgObjectives.matches[0].code}</strong> —{' '}
                  {matchingOrgObjectives.matches[0].title}
                </span>
                <button
                  type="button"
                  onClick={() => {
                    const matched = matchingOrgObjectives.matches[0];
                    setNewKpiForm((f) => ({ ...f, objectiveCode: matched.code }));
                    setExportNotice(`Linked KPI to existing objective ${matched.code}.`);
                  }}
                  className="shrink-0 px-2 py-0.5 rounded bg-sky-700 hover:bg-sky-800 text-white text-[11px] font-semibold cursor-pointer"
                >
                  Link {matchingOrgObjectives.matches[0].code}
                </button>
              </div>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                KPI Code <span className="text-red-500">*</span>
              </span>
              <input
                type="text"
                required
                value={newKpiForm.code}
                onChange={(e) => setNewKpiForm((f) => ({ ...f, code: e.target.value }))}
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Polarity</span>
              <select
                value={newKpiForm.polarity}
                onChange={(e) =>
                  setNewKpiForm((f) => ({
                    ...f,
                    polarity: e.target.value as KpiCatalogueRecord['polarity'],
                  }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c]"
              >
                <option value="HIGHER_BETTER">HIGHER_BETTER</option>
                <option value="LOWER_BETTER">LOWER_BETTER</option>
              </select>
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Unit</span>
              <input
                type="text"
                value={newKpiForm.unitMeasure}
                onChange={(e) => setNewKpiForm((f) => ({ ...f, unitMeasure: e.target.value }))}
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c]"
              />
            </label>
          </div>

          <label className="block">
            <span className="font-semibold text-slate-700 dark:text-slate-200">
              KPI Name <span className="text-red-500">*</span>
            </span>
            <input
              type="text"
              required
              placeholder="e.g., Essential Medicines Line-Item Availability Rate"
              value={newKpiForm.name}
              onChange={(e) => setNewKpiForm((f) => ({ ...f, name: e.target.value }))}
              className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c]"
            />
          </label>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Weight %</span>
              <input
                type="number"
                step="0.5"
                value={newKpiForm.weightPct}
                onChange={(e) =>
                  setNewKpiForm((f) => ({ ...f, weightPct: Number(e.target.value) }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Baseline</span>
              <input
                type="number"
                step="0.1"
                value={newKpiForm.baseline}
                onChange={(e) =>
                  setNewKpiForm((f) => ({ ...f, baseline: Number(e.target.value) }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Target</span>
              <input
                type="number"
                step="0.1"
                value={newKpiForm.target}
                onChange={(e) =>
                  setNewKpiForm((f) => ({ ...f, target: Number(e.target.value) }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">Actual</span>
              <input
                type="number"
                step="0.1"
                value={newKpiForm.actual}
                onChange={(e) =>
                  setNewKpiForm((f) => ({ ...f, actual: Number(e.target.value) }))
                }
                className="mt-1 w-full px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] font-mono"
              />
            </label>
          </div>

          {newKpiForm.perspective && getPerspectiveMeta(newKpiForm.perspective) && (
            <div className="flex items-center justify-between text-[11px] text-slate-500 dark:text-slate-400">
              <span>
                Enforced classification:{' '}
                <strong className="text-slate-700 dark:text-slate-200">
                  {getPerspectiveMeta(newKpiForm.perspective)!.label}
                </strong>
              </span>
              <span>
                {filteredObjectivesForNewKpi.length} eligible objective(s) shown
              </span>
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2 border-t border-slate-200 dark:border-slate-800">
            <button
              type="button"
              onClick={() => setAddKpiOpen(false)}
              className="px-3.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 font-semibold cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={!newKpiForm.perspective || !newKpiForm.objectiveCode || newKpiDuplicateCheck.hasExactDuplicate}
              className="px-4 py-1.5 rounded-md bg-[#16a34a] hover:bg-[#15803d] text-white font-semibold disabled:opacity-45 cursor-pointer"
            >
              Add KPI
            </button>
          </div>
        </form>
      </ModalDialog>
    </section>
  );
}
