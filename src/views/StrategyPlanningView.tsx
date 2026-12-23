import React, { useEffect, useMemo, useState } from 'react';
import { Check, CheckCircle2, CopyPlus, Eye, FileEdit, Lock, Plus, RotateCcw, Send, TrendingUp, Unlock, XCircle } from 'lucide-react';
import { EXECUTIVE_DATASETS, FISCAL_PERIODS, PLANNING_CYCLES, USER_PROFILE } from '../data/epmsData';
import {
  CASCADE_LINKS,
  KPI_CATALOGUE,
  STRATEGIC_OBJECTIVES,
  type CascadeLinkRecord,
  type KpiCatalogueRecord,
  type StrategicObjectiveRecord,
} from '../data/epmsViewsData';
import { canUserApproveDraft, upsertDraft } from '../utils/draftStore';
import type { FiscalPeriod, PerspectivePerformance, PlanningCycle, UserRole } from '../types/epms';
import { KpiMetricStrip, ModuleHeader } from '../components/ui/ModuleWorkspace';
import {
  ConfirmDialog,
  CrudToolbar,
  DataTable,
  FormField,
  INPUT_CLS,
  ModalDialog,
  Panel,
  PrimaryButton,
  RowActions,
  ScoreValue,
  SecondaryButton,
  StatusText,
  ToastBanner,
} from '../components/ui/WorkspacePrimitives';
import { GoalAlignmentCascadeBoard } from '../components/cascading/GoalAlignmentCascadeBoard';
import { InteractiveStrategyMapCanvas } from '../components/strategy/InteractiveStrategyMapCanvas';
import { ExecutiveKpiMatrix } from '../components/charts/ExecutiveKpiMatrix';
import { PerspectiveTrendRechart } from '../components/charts/PerspectiveTrendRechart';
import { PerspectiveKpiTrendChart } from '../components/charts/PerspectiveKpiTrendChart';
import { PerspectiveDrilldownPanel } from '../components/charts/PerspectiveDrilldownPanel';
import { DuplicateWarningBanner } from '../components/ui/DuplicateWarningBanner';
import { KpiApprovalDrawer, type KpiApprovalItem } from '../components/ui/KpiApprovalDrawer';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  filterByPerspective,
  findDuplicateKpis,
  findDuplicateObjectives,
  normalizePerspective,
  validatePerspectiveAssociation,
  type CanonicalPerspectiveCode,
  type DuplicateMatchItem,
} from '../utils/perspectiveValidation';

export function StrategyPlanningView({
  viewId,
  role = 'DirectorGeneral',
  initialPerspective,
  initialUnitName,
  onBackToExecutive,
  onNavigate,
}: {
  viewId: string;
  role?: UserRole;
  initialPerspective?: CanonicalPerspectiveCode;
  initialUnitName?: string;
  onBackToExecutive?: () => void;
  onNavigate?: (viewId: string) => void;
}) {
  const [perspectives, setPerspectives] = useState<PerspectivePerformance[]>(
    EXECUTIVE_DATASETS['cyc-2026:ALL'].perspectives
  );
  const [objectives, setObjectives] = useState<StrategicObjectiveRecord[]>(STRATEGIC_OBJECTIVES);
  const [kpis, setKpis] = useState<KpiCatalogueRecord[]>(KPI_CATALOGUE);
  const [cascadeLinks, setCascadeLinks] = useState<CascadeLinkRecord[]>(CASCADE_LINKS);
  const [cycles, setCycles] = useState<PlanningCycle[]>(PLANNING_CYCLES);
  const [periods, setPeriods] = useState<FiscalPeriod[]>(FISCAL_PERIODS);

  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);
  const [selectedTrendPerspective, setSelectedTrendPerspective] = useState<'ALL' | CanonicalPerspectiveCode>(
    initialPerspective ?? 'ALL'
  );
  useEffect(() => {
    if (initialPerspective) {
      setSelectedTrendPerspective(initialPerspective);
    }
  }, [initialPerspective]);
  const [selectedObjective, setSelectedObjective] = useState<StrategicObjectiveRecord | null>(null);
  const [reviewKpi, setReviewKpi] = useState<KpiCatalogueRecord | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [cascadeTab, setCascadeTab] = useState<'alignment' | 'links'>('alignment');

  // Perspective Modal
  const [perspModal, setPerspModal] = useState<{ mode: 'create' | 'edit'; item?: PerspectivePerformance } | null>(null);
  const [perspForm, setPerspForm] = useState({ code: '', name: '', weightPct: 25, targetScore: 85 });

  // Objective Modal
  const [objModal, setObjModal] = useState<{ mode: 'create' | 'edit'; item?: StrategicObjectiveRecord } | null>(null);
  const [objForm, setObjForm] = useState({
    code: '',
    title: '',
    perspective: 'Customer & Health Impact',
    ownerUnit: 'Procurement & Tender',
    weightPct: 10,
    status: 'ON_TRACK' as StrategicObjectiveRecord['status'],
  });

  // KPI Modal
  const [kpiModal, setKpiModal] = useState<{ mode: 'create' | 'edit'; item?: KpiCatalogueRecord } | null>(null);
  const [kpiForm, setKpiForm] = useState({
    code: '',
    name: '',
    perspective: 'Customer & Health Impact',
    objectiveCode: 'SO-C1',
    unitMeasure: '%',
    polarity: 'HIGHER_BETTER' as KpiCatalogueRecord['polarity'],
    weightPct: 8,
    baseline: 80,
    target: 95,
    actual: 90,
    frequency: 'QUARTERLY' as KpiCatalogueRecord['frequency'],
  });

  // Cascade Modal
  const [cascadeModal, setCascadeModal] = useState<{ mode: 'create' | 'edit'; item?: CascadeLinkRecord } | null>(null);
  const [cascadeForm, setCascadeForm] = useState({
    parentPlan: 'FY2025-26-BSC',
    childUnit: 'Bahir Dar Regional Hub',
    perspective: 'CUSTOMER' as CanonicalPerspectiveCode,
    objectiveCode: 'SO-C1',
    cascadeMode: 'SHARED' as CascadeLinkRecord['cascadeMode'],
    sharedWeightPct: 15,
    completenessPct: 100,
    targetValue: '' as string,
    notes: '',
  });

  // Cycle Modal (Create / Edit / Clone)
  const [cycleModal, setCycleModal] = useState<{ mode: 'create' | 'edit' | 'clone'; item?: PlanningCycle } | null>(null);
  const [cycleForm, setCycleForm] = useState({
    code: '',
    label: 'FY 2026/27 Annual Plan (2019 EFY)',
    type: 'ANNUAL_PLAN' as PlanningCycle['type'],
    calendar: 'ET' as PlanningCycle['calendar'],
    ownerUnit: 'EPSS Enterprise HQ',
    startDate: '2026-07-08',
    endDate: '2027-07-07',
    status: 'DRAFT' as PlanningCycle['status'],
  });

  const perspectiveWeightSum = useMemo(
    () => perspectives.reduce((s, p) => s + Number(p.weightPct || 0), 0),
    [perspectives]
  );

  const committedCascadeLinks = useMemo(
    () => cascadeLinks.filter((c) => c.approvalStatus !== 'DRAFT' && c.approvalStatus !== 'REJECTED'),
    [cascadeLinks]
  );

  const cascadeWeightSum = useMemo(
    () => committedCascadeLinks.reduce((s, c) => s + Number(c.sharedWeightPct || 0), 0),
    [committedCascadeLinks]
  );

  const canApprove = canUserApproveDraft(role);

  // Real-time duplicate checks & perspective filtering for Objective / KPI / Cascade modals
  const objDuplicateCheck = useMemo(
    () =>
      findDuplicateObjectives(
        { code: objForm.code, title: objForm.title, perspective: objForm.perspective },
        objectives.map((o) => ({
          id: o.id,
          code: o.code,
          title: o.title,
          perspective: o.perspective,
          ownerUnit: o.ownerUnit,
          source: 'OBJECTIVE_CATALOGUE',
        })),
        objModal?.mode === 'edit' ? objModal.item?.id : null
      ),
    [objForm.code, objForm.title, objForm.perspective, objModal, objectives]
  );

  const filteredObjectivesForKpi = useMemo(
    () =>
      kpiForm.perspective
        ? filterByPerspective(objectives, kpiForm.perspective)
        : [],
    [kpiForm.perspective, objectives]
  );

  const kpiDuplicateCheck = useMemo(
    () =>
      findDuplicateKpis(
        { code: kpiForm.code, name: kpiForm.name, perspective: kpiForm.perspective },
        kpis.map((k) => ({
          id: k.id,
          code: k.code,
          name: k.name,
          perspective: k.perspective,
          objectiveCode: k.objectiveCode,
          source: 'KPI_CATALOGUE',
        })),
        kpiModal?.mode === 'edit' ? kpiModal.item?.id : null
      ),
    [kpiForm.code, kpiForm.name, kpiForm.perspective, kpiModal, kpis]
  );

  function handleReuseObjectiveMatch(match: DuplicateMatchItem) {
    const existing = objectives.find(
      (o) => o.id === match.id || o.code.toUpperCase() === match.code.toUpperCase()
    );
    if (existing) {
      openObjModal('edit', existing);
      notify(`Reusing existing objective ${existing.code} (${match.perspectiveLabel}).`, 'warning');
    }
  }

  function handleReuseKpiMatch(match: DuplicateMatchItem) {
    const existing = kpis.find(
      (k) => k.id === match.id || k.code.toUpperCase() === match.code.toUpperCase()
    );
    if (existing) {
      openKpiModal('edit', existing);
      notify(`Reusing existing KPI ${existing.code} (${match.perspectiveLabel}).`, 'warning');
    }
  }

  function notify(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
  }

  // --- Perspective CRUD ---
  function openPerspModal(mode: 'create' | 'edit', item?: PerspectivePerformance) {
    if (mode === 'edit' && item) {
      setPerspForm({ code: item.code, name: item.name, weightPct: item.weightPct, targetScore: item.targetScore });
    } else {
      setPerspForm({ code: `BSC-${perspectives.length + 1}`, name: '', weightPct: 10, targetScore: 85 });
    }
    setPerspModal({ mode, item });
  }

  function submitPerspForm(e: React.FormEvent) {
    e.preventDefault();
    if (!perspForm.name.trim()) return;
    if (perspModal?.mode === 'edit' && perspModal.item) {
      setPerspectives((prev) =>
        prev.map((p) =>
          p.id === perspModal.item!.id
            ? { ...p, code: perspForm.code.trim(), name: perspForm.name.trim(), weightPct: Number(perspForm.weightPct), targetScore: Number(perspForm.targetScore) }
            : p
        )
      );
      notify(`Updated perspective "${perspForm.name.trim()}".`);
    } else {
      const created: PerspectivePerformance = {
        id: `p-${Date.now()}`,
        code: perspForm.code.trim(),
        name: perspForm.name.trim(),
        weightPct: Number(perspForm.weightPct),
        avgScore: 85.0,
        targetScore: Number(perspForm.targetScore),
        kpiLines: 0,
        trendDelta: 0,
      };
      setPerspectives((prev) => [...prev, created]);
      notify(`Created perspective "${created.name}".`);
    }
    setPerspModal(null);
  }

  // --- Objective CRUD ---
  function openObjModal(mode: 'create' | 'edit', item?: StrategicObjectiveRecord) {
    if (mode === 'edit' && item) {
      setObjForm({
        code: item.code,
        title: item.title,
        perspective: normalizePerspective(item.perspective) ?? 'CUSTOMER',
        ownerUnit: item.ownerUnit,
        weightPct: item.weightPct,
        status: item.status,
      });
    } else {
      setObjForm({
        code: `SO-N${objectives.length + 1}`,
        title: '',
        perspective: 'CUSTOMER',
        ownerUnit: 'Procurement & Tender',
        weightPct: 10,
        status: 'ACTIVE',
      });
    }
    setObjModal({ mode, item });
  }

  function submitObjForm(e: React.FormEvent) {
    e.preventDefault();
    if (!objForm.code.trim() || !objForm.title.trim()) return;
    const pv = validatePerspectiveAssociation('OBJECTIVE', { perspective: objForm.perspective });
    if (!pv.valid) {
      notify(pv.error ?? 'Mandatory Balanced Scorecard perspective required.', 'error');
      return;
    }
    if (objDuplicateCheck.hasExactDuplicate) {
      notify(
        `Duplicate objective prevented: reuse existing ${objDuplicateCheck.matches[0]?.code} under ${pv.canonicalLabel}.`,
        'error'
      );
      return;
    }
    if (objModal?.mode === 'edit' && objModal.item) {
      setObjectives((prev) =>
        prev.map((o) =>
          o.id === objModal.item!.id
            ? {
                ...o,
                ...objForm,
                perspective: pv.canonicalLabel,
                code: objForm.code.trim(),
                title: objForm.title.trim(),
                weightPct: Number(objForm.weightPct),
              }
            : o
        )
      );
      notify(`Updated objective ${objForm.code} (${pv.canonicalLabel}).`);
    } else {
      const created: StrategicObjectiveRecord = {
        id: `obj-${Date.now()}`,
        code: objForm.code.trim(),
        title: objForm.title.trim(),
        perspective: pv.canonicalLabel,
        ownerUnit: objForm.ownerUnit,
        weightPct: Number(objForm.weightPct),
        kpisCount: 0,
        scorePct: 85.0,
        status: objForm.status,
      };
      setObjectives((prev) => [created, ...prev]);
      notify(`Created strategic objective ${created.code} under ${pv.canonicalLabel}.`);
    }
    setObjModal(null);
  }

  function saveObjAsDraft() {
    const code = objForm.code.trim() || `SO-DRF-${objectives.length + 1}`;
    const title = objForm.title.trim() || 'Untitled Strategic Objective Draft';
    const perspCanon = normalizePerspective(objForm.perspective);
    const perspLabel = perspCanon ? PERSPECTIVE_LABEL_MAP[perspCanon] : '';
    const refId = objModal?.mode === 'edit' && objModal.item ? objModal.item.id : `obj-drf-${Date.now()}`;
    const draftObj: StrategicObjectiveRecord = {
      id: refId,
      code,
      title,
      perspective: perspLabel || 'Unassigned',
      ownerUnit: objForm.ownerUnit.trim() || USER_PROFILE.unit,
      weightPct: Number(objForm.weightPct) || 0,
      kpisCount: objModal?.item?.kpisCount ?? 0,
      scorePct: objModal?.item?.scorePct ?? 0,
      status: 'DRAFT',
    };
    setObjectives((prev) =>
      prev.some((o) => o.id === refId) ? prev.map((o) => (o.id === refId ? draftObj : o)) : [draftObj, ...prev]
    );
    upsertDraft({
      id: `drf-${refId}`,
      code,
      title,
      kind: 'OBJECTIVE',
      status: 'DRAFT',
      perspective: perspCanon ?? '',
      parentPlan: 'FY2025-26-BSC',
      objectiveCode: code,
      childUnit: objForm.ownerUnit.trim(),
      ownerUnit: objForm.ownerUnit.trim() || USER_PROFILE.unit,
      createdBy: USER_PROFILE.fullName,
      createdByRole: role,
      weightPct: Number(objForm.weightPct) > 0 ? Number(objForm.weightPct) : null,
      targetValue: null,
      notes: 'Saved as draft from Strategic Objectives catalogue (excluded from official roll-ups).',
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      sourceRefId: refId,
    });
    setObjModal(null);
    notify(`Saved objective "${code}" as Draft. It will not affect official commitments until submitted.`);
  }

  // --- KPI CRUD ---
  function openKpiModal(mode: 'create' | 'edit', item?: KpiCatalogueRecord) {
    if (mode === 'edit' && item) {
      const pCode: CanonicalPerspectiveCode = normalizePerspective(item.perspective) ?? 'CUSTOMER';
      setKpiForm({
        code: item.code,
        name: item.name,
        perspective: pCode,
        objectiveCode: item.objectiveCode,
        unitMeasure: item.unitMeasure,
        polarity: item.polarity,
        weightPct: item.weightPct,
        baseline: item.baseline,
        target: item.target,
        actual: item.actual,
        frequency: item.frequency,
      });
    } else {
      const defaultPersp: CanonicalPerspectiveCode = 'CUSTOMER';
      const firstObj = filterByPerspective(objectives, defaultPersp)[0];
      setKpiForm({
        code: `KPI-${110 + kpis.length}`,
        name: '',
        perspective: defaultPersp,
        objectiveCode: firstObj?.code ?? '',
        unitMeasure: '%',
        polarity: 'HIGHER_BETTER',
        weightPct: 6,
        baseline: 80,
        target: 95,
        actual: 88,
        frequency: 'QUARTERLY',
      });
    }
    setKpiModal({ mode, item });
  }

  function submitKpiForm(e: React.FormEvent) {
    e.preventDefault();
    if (!kpiForm.code.trim() || !kpiForm.name.trim()) return;
    const objRecord = objectives.find((o) => o.code === kpiForm.objectiveCode);
    const pv = validatePerspectiveAssociation('KPI', {
      perspective: kpiForm.perspective,
      objectivePerspective: objRecord?.perspective,
      objectiveCode: kpiForm.objectiveCode,
    });
    if (!pv.valid) {
      notify(pv.error ?? 'Mandatory Balanced Scorecard perspective assignment required.', 'error');
      return;
    }
    if (kpiDuplicateCheck.hasExactDuplicate) {
      notify(
        `Duplicate KPI prevented: reuse existing ${kpiDuplicateCheck.matches[0]?.code} under ${pv.canonicalLabel}.`,
        'error'
      );
      return;
    }
    const scorePct =
      kpiForm.polarity === 'HIGHER_BETTER'
        ? Math.min(120, (Number(kpiForm.actual) / Math.max(0.1, Number(kpiForm.target))) * 100)
        : Math.min(120, (Number(kpiForm.target) / Math.max(0.1, Number(kpiForm.actual))) * 100);
    const status: KpiCatalogueRecord['status'] = scorePct >= 85 ? 'ON_TRACK' : 'AT_RISK';

    if (kpiModal?.mode === 'edit' && kpiModal.item) {
      setKpis((prev) =>
        prev.map((k) =>
          k.id === kpiModal.item!.id
            ? {
                ...k,
                ...kpiForm,
                perspective: pv.canonicalLabel,
                weightPct: Number(kpiForm.weightPct),
                baseline: Number(kpiForm.baseline),
                target: Number(kpiForm.target),
                actual: Number(kpiForm.actual),
                scorePct,
                status,
              }
            : k
        )
      );
      notify(`Updated KPI ${kpiForm.code} under ${pv.canonicalLabel} (score ${scorePct.toFixed(1)}%).`);
    } else {
      const created: KpiCatalogueRecord = {
        id: `kpi-${Date.now()}`,
        ...kpiForm,
        perspective: pv.canonicalLabel,
        weightPct: Number(kpiForm.weightPct),
        baseline: Number(kpiForm.baseline),
        target: Number(kpiForm.target),
        actual: Number(kpiForm.actual),
        scorePct,
        status,
      };
      setKpis((prev) => [created, ...prev]);
      notify(`Created KPI ${created.code} under ${pv.canonicalLabel}.`);
    }
    setKpiModal(null);
  }

  function saveKpiAsDraft() {
    const code = kpiForm.code.trim() || `KPI-DRF-${kpis.length + 1}`;
    const name = kpiForm.name.trim() || 'Untitled KPI Draft';
    const perspCanon = normalizePerspective(kpiForm.perspective);
    const perspLabel = perspCanon ? PERSPECTIVE_LABEL_MAP[perspCanon] : '';
    const refId = kpiModal?.mode === 'edit' && kpiModal.item ? kpiModal.item.id : `kpi-drf-${Date.now()}`;
    const draftKpi: KpiCatalogueRecord = {
      id: refId,
      code,
      name,
      perspective: perspLabel || 'Unassigned',
      objectiveCode: kpiForm.objectiveCode || '',
      unitMeasure: kpiForm.unitMeasure || '%',
      polarity: kpiForm.polarity,
      weightPct: Number(kpiForm.weightPct) || 0,
      baseline: Number(kpiForm.baseline) || 0,
      target: Number(kpiForm.target) || 0,
      actual: Number(kpiForm.actual) || 0,
      scorePct: 0,
      frequency: kpiForm.frequency,
      status: 'DRAFT',
    };
    setKpis((prev) =>
      prev.some((k) => k.id === refId) ? prev.map((k) => (k.id === refId ? draftKpi : k)) : [draftKpi, ...prev]
    );
    upsertDraft({
      id: `drf-${refId}`,
      code,
      title: name,
      kind: 'KPI',
      status: 'DRAFT',
      perspective: perspCanon ?? '',
      parentPlan: 'FY2025-26-BSC',
      objectiveCode: kpiForm.objectiveCode || '',
      childUnit: USER_PROFILE.unit,
      ownerUnit: USER_PROFILE.unit,
      createdBy: USER_PROFILE.fullName,
      createdByRole: role,
      weightPct: Number(kpiForm.weightPct) > 0 ? Number(kpiForm.weightPct) : null,
      targetValue: Number(kpiForm.target) > 0 ? Number(kpiForm.target) : null,
      unitMeasure: kpiForm.unitMeasure || '%',
      notes: 'Saved as draft from KPI Catalogue (no notifications or scoring roll-up triggered).',
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      sourceRefId: refId,
    });
    setKpiModal(null);
    notify(`Saved KPI "${code}" as Draft. Complete required fields and submit from Saved Drafts when ready.`);
  }

  const cascadePerspectiveObjectives = useMemo(
    () => filterByPerspective(objectives, cascadeForm.perspective),
    [objectives, cascadeForm.perspective]
  );

  const duplicateCascadeLink = useMemo(() => {
    if (!cascadeModal) return undefined;
    const planKey = cascadeForm.parentPlan.trim().toLowerCase();
    const unitKey = cascadeForm.childUnit.trim().toLowerCase();
    const objKey = cascadeForm.objectiveCode.trim().toUpperCase();
    if (!planKey || !unitKey || !objKey) return undefined;
    return cascadeLinks.find(
      (c) =>
        c.id !== cascadeModal.item?.id &&
        c.parentPlan.trim().toLowerCase() === planKey &&
        c.childUnit.trim().toLowerCase() === unitKey &&
        c.objectiveCode.trim().toUpperCase() === objKey
    );
  }, [cascadeForm.childUnit, cascadeForm.objectiveCode, cascadeForm.parentPlan, cascadeLinks, cascadeModal]);

  // --- Cascade CRUD ---
  function openCascadeModal(mode: 'create' | 'edit', item?: CascadeLinkRecord) {
    if (mode === 'edit' && item) {
      const matchedObj = objectives.find((o) => o.code === item.objectiveCode);
      const derivedPersp = normalizePerspective(matchedObj?.perspective) ?? 'CUSTOMER';
      setCascadeForm({
        parentPlan: item.parentPlan,
        childUnit: item.childUnit,
        perspective: derivedPersp,
        objectiveCode: item.objectiveCode,
        cascadeMode: item.cascadeMode,
        sharedWeightPct: item.sharedWeightPct,
        completenessPct: item.completenessPct,
        targetValue: item.targetValue != null ? String(item.targetValue) : '',
        notes: item.notes ?? '',
      });
    } else {
      const defaultObj = objectives[0];
      const defaultPersp = normalizePerspective(defaultObj?.perspective) ?? 'CUSTOMER';
      const matchingObjs = filterByPerspective(objectives, defaultPersp);
      setCascadeForm({
        parentPlan: 'FY2025-26-BSC',
        childUnit: 'Mekelle Regional Hub',
        perspective: defaultPersp,
        objectiveCode: matchingObjs[0]?.code ?? defaultObj?.code ?? '',
        cascadeMode: 'SHARED',
        sharedWeightPct: 10,
        completenessPct: 95,
        targetValue: '',
        notes: '',
      });
    }
    setCascadeModal({ mode, item });
  }

  function saveCascadeAsDraft() {
    // Partial drafts are intentionally allowed: skip strict reconciliation & target completeness checks.
    const refId = cascadeModal?.mode === 'edit' && cascadeModal.item ? cascadeModal.item.id : `cl-drf-${Date.now()}`;
    const parsedTarget = cascadeForm.targetValue.trim() !== '' ? Number(cascadeForm.targetValue) : null;
    const filledChecks = [
      cascadeForm.parentPlan.trim(),
      cascadeForm.childUnit.trim(),
      cascadeForm.objectiveCode.trim(),
      Number(cascadeForm.sharedWeightPct) > 0 ? 'w' : '',
      parsedTarget != null && !Number.isNaN(parsedTarget) ? 't' : '',
    ].filter(Boolean).length;
    const completenessPct = Math.round((filledChecks / 5) * 100);

    const draftLink: CascadeLinkRecord = {
      id: refId,
      parentPlan: cascadeForm.parentPlan.trim() || 'FY2025-26-BSC',
      childUnit: cascadeForm.childUnit.trim() || 'Unassigned Unit',
      objectiveCode: cascadeForm.objectiveCode.trim(),
      cascadeMode: cascadeForm.cascadeMode,
      sharedWeightPct: Number(cascadeForm.sharedWeightPct) || 0,
      completenessPct,
      targetValue: parsedTarget != null && !Number.isNaN(parsedTarget) ? parsedTarget : null,
      notes: cascadeForm.notes.trim(),
      approvalStatus: 'DRAFT',
    };

    setCascadeLinks((prev) =>
      prev.some((c) => c.id === refId) ? prev.map((c) => (c.id === refId ? draftLink : c)) : [draftLink, ...prev]
    );
    upsertDraft({
      id: `drf-${refId}`,
      code: draftLink.objectiveCode ? `CL-${draftLink.objectiveCode}` : 'CL-DRAFT',
      title: `${draftLink.childUnit} — ${draftLink.objectiveCode || 'Pending Objective'} Allocation`,
      kind: 'CASCADE_LINK',
      status: 'DRAFT',
      perspective: cascadeForm.perspective,
      parentPlan: draftLink.parentPlan,
      objectiveCode: draftLink.objectiveCode,
      childUnit: draftLink.childUnit,
      ownerUnit: USER_PROFILE.unit,
      createdBy: USER_PROFILE.fullName,
      createdByRole: role,
      cascadeMode: draftLink.cascadeMode,
      weightPct: draftLink.sharedWeightPct > 0 ? draftLink.sharedWeightPct : null,
      targetValue: draftLink.targetValue ?? null,
      unitMeasure: '%',
      notes: draftLink.notes || 'Saved as draft without triggering notifications or weight roll-ups.',
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      sourceRefId: refId,
    });
    setCascadeModal(null);
    notify(
      `Saved cascade allocation for ${draftLink.childUnit} as Draft (${completenessPct}% ready). No notifications or roll-ups triggered.`
    );
  }

  function submitCascadeForm(e: React.FormEvent) {
    e.preventDefault();
    if (!cascadeForm.parentPlan.trim() || !cascadeForm.childUnit.trim()) {
      notify('Parent plan and subordinate unit are required before formal submission.', 'error');
      return;
    }
    if (Number(cascadeForm.sharedWeightPct) <= 0 || Number(cascadeForm.sharedWeightPct) > 100) {
      notify('Shared weight % must be between 1 and 100 to submit.', 'error');
      return;
    }
    if (cascadeForm.targetValue.trim() === '' || Number.isNaN(Number(cascadeForm.targetValue))) {
      notify('Target value is required for formal submission. Use "Save as Draft" if still preparing.', 'error');
      return;
    }
    const selectedObj = objectives.find((o) => o.code === cascadeForm.objectiveCode);
    const pv = validatePerspectiveAssociation('OBJECTIVE', {
      perspective: cascadeForm.perspective,
      objectivePerspective: selectedObj?.perspective,
      objectiveCode: cascadeForm.objectiveCode,
    });
    if (!pv.valid) {
      notify(pv.error ?? 'Mandatory Balanced Scorecard perspective required.', 'error');
      return;
    }
    if (!selectedObj || normalizePerspective(selectedObj.perspective) !== pv.canonicalPerspective) {
      notify(
        `Select an objective classified under "${pv.canonicalLabel}" to preserve perspective alignment.`,
        'error'
      );
      return;
    }
    if (duplicateCascadeLink) {
      notify(
        `Duplicate cascade link blocked: ${cascadeForm.childUnit} is already linked to ${cascadeForm.objectiveCode} in ${cascadeForm.parentPlan}. Edit the existing link instead.`,
        'error'
      );
      return;
    }
    const parsedTarget = Number(cascadeForm.targetValue);
    const payload = {
      parentPlan: cascadeForm.parentPlan.trim(),
      childUnit: cascadeForm.childUnit.trim(),
      objectiveCode: cascadeForm.objectiveCode,
      cascadeMode: cascadeForm.cascadeMode,
      sharedWeightPct: Number(cascadeForm.sharedWeightPct),
      completenessPct: 100,
      targetValue: parsedTarget,
      notes: cascadeForm.notes.trim(),
    };
    if (cascadeModal?.mode === 'edit' && cascadeModal.item) {
      const updatedId = cascadeModal.item.id;
      setCascadeLinks((prev) =>
        prev.map((c) => (c.id === updatedId ? { ...c, ...payload, approvalStatus: 'SUBMITTED' } : c))
      );
      upsertDraft({
        id: `drf-${updatedId}`,
        code: `CL-${payload.objectiveCode}`,
        title: `${payload.childUnit} — ${payload.objectiveCode} Allocation`,
        kind: 'CASCADE_LINK',
        status: 'SUBMITTED',
        perspective: cascadeForm.perspective,
        parentPlan: payload.parentPlan,
        objectiveCode: payload.objectiveCode,
        childUnit: payload.childUnit,
        ownerUnit: USER_PROFILE.unit,
        createdBy: USER_PROFILE.fullName,
        createdByRole: role,
        cascadeMode: payload.cascadeMode,
        weightPct: payload.sharedWeightPct,
        targetValue: parsedTarget,
        unitMeasure: '%',
        notes: payload.notes,
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
        submittedAt: new Date().toISOString(),
        sourceRefId: updatedId,
      });
      notify(`Submitted cascade link for ${payload.childUnit} (${pv.canonicalLabel}) for review.`);
    } else {
      const created: CascadeLinkRecord = {
        id: `cl-${Date.now()}`,
        ...payload,
        approvalStatus: 'SUBMITTED',
      };
      setCascadeLinks((prev) => [created, ...prev]);
      notify(`Submitted cascade link to ${created.childUnit} under ${pv.canonicalLabel} for approval.`);
    }
    setCascadeModal(null);
  }

  // --- Cycle CRUD ---
  function openCycleModal(mode: 'create' | 'edit' | 'clone', item?: PlanningCycle) {
    if (mode === 'edit' && item) {
      setCycleForm({
        code: item.code,
        label: item.label,
        type: item.type,
        calendar: item.calendar,
        ownerUnit: item.ownerUnit,
        startDate: item.startDate,
        endDate: item.endDate,
        status: item.status,
      });
    } else if (mode === 'clone' && item) {
      setCycleForm({
        code: `FY${cycles.length + 2024}-CLONE`,
        label: `${item.label} (Cloned)`,
        type: item.type,
        calendar: item.calendar,
        ownerUnit: item.ownerUnit,
        startDate: '2026-07-08',
        endDate: '2027-07-07',
        status: 'DRAFT',
      });
    } else {
      setCycleForm({
        code: `FY${cycles.length + 2024}-BSC`,
        label: 'FY 2026/27 Annual Plan (2019 EFY)',
        type: 'ANNUAL_PLAN',
        calendar: 'ET',
        ownerUnit: 'EPSS Enterprise HQ',
        startDate: '2026-07-08',
        endDate: '2027-07-07',
        status: 'DRAFT',
      });
    }
    setCycleModal({ mode, item });
  }

  function submitCycleForm(e: React.FormEvent) {
    e.preventDefault();
    if (!cycleForm.label.trim() || !cycleForm.code.trim()) return;
    if (cycleModal?.mode === 'edit' && cycleModal.item) {
      setCycles((prev) =>
        prev.map((c) => (c.id === cycleModal.item!.id ? { ...c, ...cycleForm, label: cycleForm.label.trim() } : c))
      );
      notify(`Updated planning cycle "${cycleForm.label.trim()}".`);
    } else {
      const created: PlanningCycle = {
        id: `cyc-${Date.now()}`,
        code: cycleForm.code.trim(),
        label: cycleForm.label.trim(),
        type: cycleForm.type,
        status: cycleForm.status,
        calendar: cycleForm.calendar,
        ownerUnit: cycleForm.ownerUnit,
        startDate: cycleForm.startDate,
        endDate: cycleForm.endDate,
        perspectivesCount: perspectives.length,
        objectivesCount: objectives.length,
        kpisCount: kpis.length,
      };
      setCycles((prev) => [created, ...prev]);
      notify(
        cycleModal?.mode === 'clone'
          ? `Cloned architecture into "${created.label}".`
          : `Created planning cycle "${created.label}".`
      );
    }
    setCycleModal(null);
  }

  // STRATEGY MAP
  if (viewId === 'growth-strategy-map') {
    return (
      <div className="space-y-5">
        <ModuleHeader
          title="Enterprise Strategy Map"
          subtitle="Interactive Balanced Scorecard cause-and-effect canvas linking Financial, Customer, Internal Process, and Learning & Growth perspectives with cascading vector lines."
        />
        <InteractiveStrategyMapCanvas
          perspectives={perspectives}
          objectives={objectives}
          kpis={kpis}
        />
        <ExecutiveKpiMatrix
          initialRows={kpis}
          cycleCode="FY2025-26-BSC"
          title="Aligned Strategic KPI Threshold Matrix"
          subtitle="Color-coded performance score bands across all mapped strategy map objectives"
        />
      </div>
    );
  }

  // PERSPECTIVES
  if (viewId === 'planning-perspectives') {
    return (
      <div>
        <ModuleHeader
          title="Balanced Scorecard Perspectives"
          subtitle="Govern the enterprise BSC perspectives and verify perspective weight summation equals 100%."
          actions={<CrudToolbar createLabel="New Perspective" onCreate={() => openPerspModal('create')} />}
        />
        <KpiMetricStrip
          items={[
            { label: 'Active Perspectives', value: perspectives.length, note: 'Enterprise BSC pillars', tone: 'teal' },
            {
              label: 'Allocated Weight Sum',
              value: `${perspectiveWeightSum}%`,
              note: perspectiveWeightSum === 100 ? 'Balanced at 100.0%' : 'Reconciliation needed (Target 100%)',
              tone: perspectiveWeightSum === 100 ? 'emerald' : 'amber',
            },
            { label: 'Highest Performing', value: '91.6%', note: 'Customer & Health Impact', tone: 'emerald' },
            { label: 'Mapped KPIs', value: kpis.length, note: `Across ${objectives.length} strategic objectives`, tone: 'teal' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Perspective Weight & Achievement Matrix">
          <DataTable
            rows={perspectives}
            exportFilename="BSC_Perspectives"
            columns={[
              { key: 'code', label: 'Code', width: '90px' },
              { key: 'name', label: 'Perspective Name' },
              { key: 'weightPct', label: 'Weight %', align: 'right' },
              { key: 'kpiLines', label: 'KPI Count', align: 'right' },
              { key: 'targetScore', label: 'Target %', align: 'right' },
              { key: 'avgScore', label: 'Actual %', align: 'right', render: (p) => <ScoreValue value={p.avgScore} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (p) => (
                  <div className="flex items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() => {
                        const canon = normalizePerspective(p.name) ?? normalizePerspective(p.code);
                        if (canon) setSelectedTrendPerspective(canon);
                      }}
                      className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] hover:text-[#16a34a] cursor-pointer whitespace-nowrap"
                      title="Focus historical trend chart on this perspective"
                    >
                      <TrendingUp className="w-3 h-3" />
                      <span>Trend</span>
                    </button>
                    <RowActions
                      onEdit={() => openPerspModal('edit', p)}
                      onDelete={() =>
                        setConfirmDelete({
                          title: `Delete Perspective "${p.name}"`,
                          message: `Remove perspective ${p.code} (${p.weightPct}%) from the current BSC architecture?`,
                          onConfirm: () => {
                            setPerspectives((prev) => prev.filter((x) => x.id !== p.id));
                            setConfirmDelete(null);
                            notify(`Removed perspective "${p.name}".`);
                          },
                        })
                      }
                    />
                  </div>
                ),
              },
            ]}
          />
        </Panel>

        <div className="mt-4 space-y-4">
          <PerspectiveTrendRechart
            data={EXECUTIVE_DATASETS['cyc-2026:ALL'].perspectiveQuarterlyHistory}
            cycleCode="FY2025-26-BSC"
            selectedPerspective={selectedTrendPerspective}
            onSelectPerspective={setSelectedTrendPerspective}
          />
          <PerspectiveKpiTrendChart
            kpis={kpis}
            selectedPerspective={selectedTrendPerspective === 'ALL' ? 'FINANCIAL' : selectedTrendPerspective}
            onSelectPerspective={(p) => setSelectedTrendPerspective(p)}
          />
          <PerspectiveDrilldownPanel
            role={role}
            perspectives={perspectives}
            objectives={objectives}
            kpis={kpis}
            selectedPerspective={selectedTrendPerspective === 'ALL' ? 'FINANCIAL' : selectedTrendPerspective}
            onSelectPerspective={(p) => setSelectedTrendPerspective(p)}
            initialUnitName={initialUnitName}
            onBackToExecutive={onBackToExecutive}
          />
        </div>

        <ModalDialog
          open={!!perspModal}
          title={perspModal?.mode === 'edit' ? 'Edit BSC Perspective' : 'Add BSC Perspective'}
          onClose={() => setPerspModal(null)}
        >
          <form onSubmit={submitPerspForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Code" required>
                <input className={INPUT_CLS} value={perspForm.code} onChange={(e) => setPerspForm((f) => ({ ...f, code: e.target.value }))} required />
              </FormField>
              <FormField label="Perspective Name" required>
                <input className={INPUT_CLS} value={perspForm.name} onChange={(e) => setPerspForm((f) => ({ ...f, name: e.target.value }))} required />
              </FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Weight %">
                <input type="number" className={INPUT_CLS} value={perspForm.weightPct} onChange={(e) => setPerspForm((f) => ({ ...f, weightPct: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Target Score %">
                <input type="number" className={INPUT_CLS} value={perspForm.targetScore} onChange={(e) => setPerspForm((f) => ({ ...f, targetScore: Number(e.target.value) }))} />
              </FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setPerspModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Perspective</PrimaryButton>
            </div>
          </form>
        </ModalDialog>

        <ConfirmDialog
          open={!!confirmDelete}
          title={confirmDelete?.title ?? ''}
          message={confirmDelete?.message ?? ''}
          onCancel={() => setConfirmDelete(null)}
          onConfirm={() => confirmDelete?.onConfirm()}
        />
      </div>
    );
  }

  // STRATEGIC OBJECTIVES
  if (viewId === 'planning-objectives') {
    return (
      <div>
        <ModuleHeader
          title="Strategic Objectives Catalogue"
          subtitle="Create, edit, and govern strategic objectives across Balanced Scorecard perspectives and owner directorates."
          actions={<CrudToolbar createLabel="New Objective" onCreate={() => openObjModal('create')} />}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Enterprise Strategic Objectives">
          <DataTable
            rows={objectives}
            searchPlaceholder="Search objectives or owner unit…"
            exportFilename="Strategic_Objectives"
            columns={[
              { key: 'code', label: 'Code', width: '85px' },
              { key: 'title', label: 'Objective Title' },
              { key: 'perspective', label: 'Perspective' },
              { key: 'ownerUnit', label: 'Owner Directorate' },
              { key: 'weightPct', label: 'Weight %', align: 'right' },
              { key: 'scorePct', label: 'Score', align: 'right', render: (o) => <ScoreValue value={o.scorePct} /> },
              { key: 'status', label: 'Status', render: (o) => <StatusText status={o.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (o) => (
                  <RowActions
                    onEdit={() => openObjModal('edit', o)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Objective ${o.code}`,
                        message: `Delete strategic objective "${o.title}"?`,
                        onConfirm: () => {
                          setObjectives((prev) => prev.filter((x) => x.id !== o.id));
                          setConfirmDelete(null);
                          notify(`Deleted objective ${o.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>

        <ModalDialog
          open={!!objModal}
          title={objModal?.mode === 'edit' ? `Edit Objective ${objModal.item?.code}` : 'Create Strategic Objective'}
          subtitle="Mandatory Balanced Scorecard perspective assignment with live duplicate detection."
          maxWidth="max-w-xl"
          onClose={() => setObjModal(null)}
        >
          <form onSubmit={submitObjForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Objective Code" required>
                <input className={INPUT_CLS} value={objForm.code} onChange={(e) => setObjForm((f) => ({ ...f, code: e.target.value }))} required />
              </FormField>
              <FormField label="BSC Perspective" required>
                <select className={INPUT_CLS} required value={objForm.perspective} onChange={(e) => setObjForm((f) => ({ ...f, perspective: e.target.value }))}>
                  <option value="">Select perspective…</option>
                  {CANONICAL_PERSPECTIVES.map((p) => (
                    <option key={p.code} value={p.code}>{p.label}</option>
                  ))}
                </select>
              </FormField>
            </div>
            <DuplicateWarningBanner
              entityLabel="Objective"
              result={objDuplicateCheck}
              onReuse={handleReuseObjectiveMatch}
              reuseLabel="Reuse Existing"
            />
            <FormField label="Objective Title" required>
              <input className={INPUT_CLS} value={objForm.title} onChange={(e) => setObjForm((f) => ({ ...f, title: e.target.value }))} required />
            </FormField>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Owner Directorate">
                <input className={INPUT_CLS} value={objForm.ownerUnit} onChange={(e) => setObjForm((f) => ({ ...f, ownerUnit: e.target.value }))} />
              </FormField>
              <FormField label="Weight %">
                <input type="number" className={INPUT_CLS} value={objForm.weightPct} onChange={(e) => setObjForm((f) => ({ ...f, weightPct: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Status">
                <select className={INPUT_CLS} value={objForm.status} onChange={(e) => setObjForm((f) => ({ ...f, status: e.target.value as StrategicObjectiveRecord['status'] }))}>
                  <option value="ON_TRACK">ON_TRACK</option>
                  <option value="AT_RISK">AT_RISK</option>
                  <option value="ACTIVE">ACTIVE</option>
                </select>
              </FormField>
            </div>
            <div className="flex flex-wrap justify-between items-center gap-2 pt-2">
              <span className="text-[11px] text-slate-500 dark:text-slate-400">
                Drafts stay isolated from official scorecards until submitted.
              </span>
              <div className="flex items-center gap-2">
                <SecondaryButton onClick={() => setObjModal(null)}>Cancel</SecondaryButton>
                <SecondaryButton onClick={saveObjAsDraft}>
                  <FileEdit className="w-3.5 h-3.5" />
                  <span>Save as Draft</span>
                </SecondaryButton>
                <PrimaryButton type="submit" disabled={!objForm.perspective || objDuplicateCheck.hasExactDuplicate}>
                  Save &amp; Publish
                </PrimaryButton>
              </div>
            </div>
          </form>
        </ModalDialog>

        <ConfirmDialog
          open={!!confirmDelete}
          title={confirmDelete?.title ?? ''}
          message={confirmDelete?.message ?? ''}
          onCancel={() => setConfirmDelete(null)}
          onConfirm={() => confirmDelete?.onConfirm()}
        />
      </div>
    );
  }

  // KPI CATALOGUE
  if (viewId === 'planning-kpis') {
    return (
      <div>
        <ModuleHeader
          title="Enterprise KPI Catalogue"
          subtitle="Standardized indicator formulas, polarity directions, baseline-to-target contracts, and quarterly actuals."
          actions={<CrudToolbar createLabel="New KPI" onCreate={() => openKpiModal('create')} />}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Governed Balanced Scorecard KPIs" subtitle="Click any KPI row or Review button to inspect variance metrics and approval audit trail">
          <DataTable
            rows={kpis}
            searchPlaceholder="Search KPIs by code, name, or objective…"
            exportFilename="KPI_Catalogue"
            onRowClick={(k) => setReviewKpi(k)}
            columns={[
              { key: 'code', label: 'Code', width: '90px' },
              { key: 'name', label: 'KPI Name' },
              { key: 'objectiveCode', label: 'Obj' },
              { key: 'polarity', label: 'Polarity' },
              { key: 'baseline', label: 'Base', align: 'right' },
              { key: 'target', label: 'Target', align: 'right' },
              { key: 'actual', label: 'Actual', align: 'right' },
              { key: 'scorePct', label: 'Score', align: 'right', render: (k) => <ScoreValue value={k.scorePct} /> },
              { key: 'status', label: 'Status', render: (k) => <StatusText status={k.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (k) => (
                  <RowActions
                    extra={
                      <button
                        type="button"
                        onClick={() => setReviewKpi(k)}
                        className="px-2 py-1 text-[11px] font-semibold rounded border border-emerald-300 dark:border-emerald-700 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-50 dark:hover:bg-emerald-950/40 cursor-pointer whitespace-nowrap"
                      >
                        Review
                      </button>
                    }
                    onEdit={() => openKpiModal('edit', k)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete KPI ${k.code}`,
                        message: `Remove "${k.name}" from the enterprise KPI catalogue?`,
                        onConfirm: () => {
                          setKpis((prev) => prev.filter((x) => x.id !== k.id));
                          setConfirmDelete(null);
                          notify(`Deleted KPI ${k.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>

        <KpiApprovalDrawer
          open={!!reviewKpi}
          onClose={() => setReviewKpi(null)}
          item={
            reviewKpi
              ? ({
                  id: `kpi:${reviewKpi.id}`,
                  code: reviewKpi.code,
                  title: reviewKpi.name,
                  kicker: 'KPI Contract Variance & Audit Trail',
                  subtitle: `${reviewKpi.objectiveCode} · ${reviewKpi.frequency}`,
                  perspective: reviewKpi.perspective,
                  objectiveCode: reviewKpi.objectiveCode,
                  periodLabel: 'FY 2025/26',
                  status: reviewKpi.status,
                  baseline: reviewKpi.baseline,
                  target: reviewKpi.target,
                  actual: reviewKpi.actual,
                  scorePct: reviewKpi.scorePct,
                  weightPct: reviewKpi.weightPct,
                  unitMeasure: reviewKpi.unitMeasure,
                  direction: reviewKpi.polarity,
                } satisfies KpiApprovalItem)
              : null
          }
          onDecision={(decision, payload) => {
            if (!reviewKpi) return;
            if (decision === 'NOTE') {
              notify(`Saved variance note for ${reviewKpi.code}.`);
              return;
            }
            const nextStatus: KpiCatalogueRecord['status'] =
              decision === 'APPROVE' ? 'ON_TRACK' : 'AT_RISK';
            setKpis((prev) =>
              prev.map((x) => (x.id === reviewKpi.id ? { ...x, status: nextStatus } : x))
            );
            notify(
              `${decision === 'APPROVE' ? 'Approved' : decision === 'RETURN' ? 'Returned' : 'Rejected'} ${reviewKpi.code} — ${payload.comment}`,
              decision === 'APPROVE' ? 'success' : 'warning'
            );
          }}
        />

        <ModalDialog
          open={!!kpiModal}
          title={kpiModal?.mode === 'edit' ? `Edit KPI — ${kpiModal.item?.code}` : 'Create Balanced Scorecard KPI'}
          subtitle="Objective options are strictly filtered to the selected Balanced Scorecard perspective."
          maxWidth="max-w-xl"
          onClose={() => setKpiModal(null)}
        >
          <form onSubmit={submitKpiForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 p-3 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50/70 dark:bg-[#0e151e]">
              <FormField label="BSC Perspective" required>
                <select
                  className={INPUT_CLS}
                  required
                  value={kpiForm.perspective}
                  onChange={(e) => {
                    const nextPersp = e.target.value;
                    const matching = nextPersp ? filterByPerspective(objectives, nextPersp) : [];
                    setKpiForm((f) => ({
                      ...f,
                      perspective: nextPersp,
                      objectiveCode: matching[0]?.code ?? '',
                    }));
                  }}
                >
                  <option value="">Select perspective…</option>
                  {CANONICAL_PERSPECTIVES.map((p) => (
                    <option key={p.code} value={p.code}>{p.label}</option>
                  ))}
                </select>
              </FormField>
              <FormField label="Objective (filtered)" required>
                <select
                  className={INPUT_CLS}
                  required
                  value={kpiForm.objectiveCode}
                  onChange={(e) => setKpiForm((f) => ({ ...f, objectiveCode: e.target.value }))}
                >
                  <option value="">Select objective…</option>
                  {filteredObjectivesForKpi.map((o) => (
                    <option key={o.id} value={o.code}>{o.code} — {o.title.slice(0, 32)}</option>
                  ))}
                </select>
              </FormField>
            </div>
            <DuplicateWarningBanner
              entityLabel="KPI"
              result={kpiDuplicateCheck}
              onReuse={handleReuseKpiMatch}
              reuseLabel="Reuse Existing"
            />
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="KPI Code" required>
                <input className={INPUT_CLS} value={kpiForm.code} onChange={(e) => setKpiForm((f) => ({ ...f, code: e.target.value }))} required />
              </FormField>
              <FormField label="Polarity">
                <select className={INPUT_CLS} value={kpiForm.polarity} onChange={(e) => setKpiForm((f) => ({ ...f, polarity: e.target.value as KpiCatalogueRecord['polarity'] }))}>
                  <option value="HIGHER_BETTER">HIGHER_BETTER</option>
                  <option value="LOWER_BETTER">LOWER_BETTER</option>
                </select>
              </FormField>
            </div>
            <FormField label="KPI Name" required>
              <input className={INPUT_CLS} value={kpiForm.name} onChange={(e) => setKpiForm((f) => ({ ...f, name: e.target.value }))} required />
            </FormField>
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <FormField label="Weight %">
                <input type="number" className={INPUT_CLS} value={kpiForm.weightPct} onChange={(e) => setKpiForm((f) => ({ ...f, weightPct: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Baseline">
                <input type="number" step="0.1" className={INPUT_CLS} value={kpiForm.baseline} onChange={(e) => setKpiForm((f) => ({ ...f, baseline: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Target">
                <input type="number" step="0.1" className={INPUT_CLS} value={kpiForm.target} onChange={(e) => setKpiForm((f) => ({ ...f, target: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Current Actual">
                <input type="number" step="0.1" className={INPUT_CLS} value={kpiForm.actual} onChange={(e) => setKpiForm((f) => ({ ...f, actual: Number(e.target.value) }))} />
              </FormField>
            </div>
            <div className="flex flex-wrap justify-between items-center gap-2 pt-2">
              <span className="text-[11px] text-slate-500 dark:text-slate-400">
                Save incomplete KPIs as Draft before submitting.
              </span>
              <div className="flex items-center gap-2">
                <SecondaryButton onClick={() => setKpiModal(null)}>Cancel</SecondaryButton>
                <SecondaryButton onClick={saveKpiAsDraft}>
                  <FileEdit className="w-3.5 h-3.5" />
                  <span>Save as Draft</span>
                </SecondaryButton>
                <PrimaryButton type="submit" disabled={!kpiForm.perspective || !kpiForm.objectiveCode || kpiDuplicateCheck.hasExactDuplicate}>
                  Save &amp; Submit KPI
                </PrimaryButton>
              </div>
            </div>
          </form>
        </ModalDialog>

        <ConfirmDialog
          open={!!confirmDelete}
          title={confirmDelete?.title ?? ''}
          message={confirmDelete?.message ?? ''}
          onCancel={() => setConfirmDelete(null)}
          onConfirm={() => confirmDelete?.onConfirm()}
        />
      </div>
    );
  }

  // CASCADING WORKBENCH / COMPLETENESS / RECONCILIATION
  if (
    viewId === 'cascading-workbench' ||
    viewId === 'cascading-completeness' ||
    viewId === 'cascading-reconciliation'
  ) {
    const title =
      viewId === 'cascading-completeness'
        ? 'Plan Completeness Gate'
        : viewId === 'cascading-reconciliation'
        ? 'Cascade Weight Reconciliation'
        : 'Cascading & Cloning Workbench';

    return (
      <div>
        <ModuleHeader
          title={title}
          subtitle={
            viewId === 'cascading-completeness'
              ? 'Verify 100% baseline & quarterly target allocation before releasing subordinate plans.'
              : viewId === 'cascading-reconciliation'
              ? 'Audit parent-to-child shared weights to eliminate <100% or >100% reconciliation drift.'
              : 'Assign, edit, approve, or remove parent-to-subordinate strategic plan cascading allocations.'
          }
          actions={
            <CrudToolbar
              createLabel="New Cascade Link"
              onCreate={() => openCascadeModal('create')}
              extraActions={
                <div className="flex flex-wrap items-center gap-2">
                  {onNavigate && (
                    <SecondaryButton onClick={() => onNavigate('cascading-drafts')}>
                      <FileEdit className="w-3.5 h-3.5" />
                      <span>Open Saved Drafts</span>
                    </SecondaryButton>
                  )}
                  <SecondaryButton
                    onClick={() =>
                      notify(
                        `Validated ${committedCascadeLinks.length} committed cascading assignments (excluding drafts): total shared weight = ${cascadeWeightSum}% (Target 100%).`,
                        cascadeWeightSum === 100 ? 'success' : 'warning'
                      )
                    }
                  >
                    <CheckCircle2 className="w-3.5 h-3.5" />
                    <span>Run Reconciliation Audit</span>
                  </SecondaryButton>
                </div>
              }
            />
          }
        />

        <KpiMetricStrip
          items={[
            {
              label: 'Draft (Uncommitted)',
              value: cascadeLinks.filter((c) => c.approvalStatus === 'DRAFT').length,
              note: 'Excluded from roll-ups & notifications',
              tone: 'amber',
            },
            {
              label: 'Submitted / Review',
              value: cascadeLinks.filter(
                (c) =>
                  c.approvalStatus === 'SUBMITTED' ||
                  c.approvalStatus === 'UNDER_REVIEW' ||
                  c.approvalStatus === 'PENDING'
              ).length,
              note: 'Awaiting governance sign-off',
              tone: 'teal',
            },
            {
              label: 'Approved Commitments',
              value: cascadeLinks.filter((c) => c.approvalStatus === 'APPROVED').length,
              note: `Committed weight sum: ${cascadeWeightSum}%`,
              tone: 'emerald',
            },
            {
              label: 'Returned / Rejected',
              value: cascadeLinks.filter(
                (c) => c.approvalStatus === 'RETURNED' || c.approvalStatus === 'REJECTED'
              ).length,
              note: 'Needs revision & resubmission',
              tone: 'amber',
            },
          ]}
        />

        <div className="mb-4 rounded-lg border border-amber-200 dark:border-amber-900/60 bg-amber-50/70 dark:bg-amber-950/25 px-3.5 py-2.5 text-xs text-amber-900 dark:text-amber-200 flex flex-wrap items-center justify-between gap-2">
          <span>
            <strong>Draft Isolation Active:</strong> Saving a cascading allocation as <strong>Draft</strong> allows incomplete fields and does <strong>not</strong> affect official weight reconciliation, trigger notifications, or start approval workflows until formally submitted.
          </span>
          {onNavigate && (
            <button
              type="button"
              onClick={() => onNavigate('cascading-drafts')}
              className="font-semibold underline underline-offset-2 hover:text-amber-700 dark:hover:text-amber-100 cursor-pointer whitespace-nowrap"
            >
              Manage All Saved Drafts →
            </button>
          )}
        </div>

        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

        {viewId === 'cascading-workbench' && (
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="inline-flex items-center gap-1 p-1 rounded-lg bg-slate-100 dark:bg-slate-800 border border-slate-200 dark:border-slate-700">
              <button
                type="button"
                onClick={() => setCascadeTab('alignment')}
                className={`px-3 py-1.5 text-xs font-semibold rounded-md transition-colors cursor-pointer whitespace-nowrap ${
                  cascadeTab === 'alignment'
                    ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
                }`}
              >
                6-Tier Goal Alignment (Company → Individual)
              </button>
              <button
                type="button"
                onClick={() => setCascadeTab('links')}
                className={`px-3 py-1.5 text-xs font-semibold rounded-md transition-colors cursor-pointer whitespace-nowrap ${
                  cascadeTab === 'links'
                    ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
                }`}
              >
                Unit Cascade Links &amp; Approvals ({cascadeLinks.length})
              </button>
            </div>
          </div>
        )}

        {viewId === 'cascading-workbench' && cascadeTab === 'alignment' ? (
          <GoalAlignmentCascadeBoard onNotify={notify} />
        ) : (
        <Panel title="Parent-to-Subordinate Cascading Matrix">
          <DataTable
            rows={cascadeLinks}
            exportFilename="Cascading_Reconciliation"
            columns={[
              { key: 'parentPlan', label: 'Parent Plan' },
              { key: 'childUnit', label: 'Subordinate Unit' },
              { key: 'objectiveCode', label: 'Objective' },
              { key: 'cascadeMode', label: 'Mode' },
              { key: 'sharedWeightPct', label: 'Weight %', align: 'right' },
              { key: 'completenessPct', label: 'Completeness', align: 'right', render: (c) => <ScoreValue value={c.completenessPct} /> },
              { key: 'approvalStatus', label: 'Approval', render: (c) => <StatusText status={c.approvalStatus} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (c) => (
                  <RowActions
                    onEdit={() => openCascadeModal('edit', c)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Cascade Link`,
                        message: `Remove cascading allocation of ${c.objectiveCode} to ${c.childUnit}?`,
                        onConfirm: () => {
                          setCascadeLinks((prev) => prev.filter((x) => x.id !== c.id));
                          setConfirmDelete(null);
                          notify(`Deleted cascade link for ${c.childUnit}.`);
                        },
                      })
                    }
                    extra={
                      <div className="inline-flex items-center gap-1">
                        {(c.approvalStatus === 'DRAFT' || c.approvalStatus === 'RETURNED') && (
                          <button
                            type="button"
                            onClick={() => {
                              if (!c.objectiveCode || !c.childUnit || Number(c.sharedWeightPct) <= 0 || c.targetValue == null) {
                                openCascadeModal('edit', c);
                                notify(
                                  `Complete required fields (Objective, Weight %, Target Value) before submitting ${c.childUnit}.`,
                                  'warning'
                                );
                                return;
                              }
                              setCascadeLinks((prev) =>
                                prev.map((x) => (x.id === c.id ? { ...x, approvalStatus: 'SUBMITTED', completenessPct: 100 } : x))
                              );
                              notify(`Submitted cascade link for ${c.childUnit} for review and approval.`);
                            }}
                            className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer whitespace-nowrap"
                          >
                            <Send className="w-3 h-3" />
                            <span>Submit</span>
                          </button>
                        )}
                        {(c.approvalStatus === 'SUBMITTED' || c.approvalStatus === 'PENDING') && canApprove && (
                          <button
                            type="button"
                            onClick={() => {
                              setCascadeLinks((prev) =>
                                prev.map((x) => (x.id === c.id ? { ...x, approvalStatus: 'UNDER_REVIEW' } : x))
                              );
                              notify(`Started review for ${c.childUnit}.`);
                            }}
                            className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-sky-300 dark:border-sky-700 text-sky-700 dark:text-sky-300 cursor-pointer whitespace-nowrap"
                          >
                            <Eye className="w-3 h-3" />
                            <span>Start Review</span>
                          </button>
                        )}
                        {(c.approvalStatus === 'SUBMITTED' || c.approvalStatus === 'UNDER_REVIEW' || c.approvalStatus === 'PENDING') && canApprove && (
                          <>
                            <button
                              type="button"
                              onClick={() => {
                                setCascadeLinks((prev) =>
                                  prev.map((x) => (x.id === c.id ? { ...x, approvalStatus: 'APPROVED' } : x))
                                );
                                notify(`Approved cascade link for ${c.childUnit}.`);
                              }}
                              className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer whitespace-nowrap"
                            >
                              <Check className="w-3 h-3" />
                              <span>Approve</span>
                            </button>
                            <button
                              type="button"
                              onClick={() => {
                                setCascadeLinks((prev) =>
                                  prev.map((x) => (x.id === c.id ? { ...x, approvalStatus: 'REJECTED' } : x))
                                );
                                notify(`Rejected cascade link for ${c.childUnit}.`, 'warning');
                              }}
                              className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-rose-300 dark:border-rose-700 text-rose-700 dark:text-rose-300 cursor-pointer whitespace-nowrap"
                            >
                              <XCircle className="w-3 h-3" />
                              <span>Reject</span>
                            </button>
                          </>
                        )}
                        {(c.approvalStatus === 'APPROVED' || c.approvalStatus === 'SUBMITTED' || c.approvalStatus === 'UNDER_REVIEW') && canApprove && (
                          <button
                            type="button"
                            onClick={() => {
                              setCascadeLinks((prev) =>
                                prev.map((x) => (x.id === c.id ? { ...x, approvalStatus: 'RETURNED' } : x))
                              );
                              notify(`Returned cascade link for ${c.childUnit} for revision.`, 'warning');
                            }}
                            className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 cursor-pointer whitespace-nowrap"
                          >
                            <RotateCcw className="w-3 h-3" />
                            <span>Return</span>
                          </button>
                        )}
                      </div>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        )}

        <ModalDialog
          open={!!cascadeModal}
          title={cascadeModal?.mode === 'edit' ? 'Edit Cascade Assignment' : 'Create Subordinate Cascade Link'}
          onClose={() => setCascadeModal(null)}
        >
          <form onSubmit={submitCascadeForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Parent Plan" required>
                <input className={INPUT_CLS} value={cascadeForm.parentPlan} onChange={(e) => setCascadeForm((f) => ({ ...f, parentPlan: e.target.value }))} required />
              </FormField>
              <FormField label="Subordinate Unit" required>
                <input className={INPUT_CLS} value={cascadeForm.childUnit} onChange={(e) => setCascadeForm((f) => ({ ...f, childUnit: e.target.value }))} required />
              </FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="BSC Perspective" required>
                <select
                  className={INPUT_CLS}
                  value={cascadeForm.perspective}
                  onChange={(e) => {
                    const nextPersp = e.target.value as CanonicalPerspectiveCode;
                    const filtered = filterByPerspective(objectives, nextPersp);
                    setCascadeForm((f) => ({
                      ...f,
                      perspective: nextPersp,
                      objectiveCode: filtered.some((o) => o.code === f.objectiveCode)
                        ? f.objectiveCode
                        : filtered[0]?.code ?? '',
                    }));
                  }}
                >
                  {CANONICAL_PERSPECTIVES.map((p) => (
                    <option key={p.code} value={p.code}>{p.label}</option>
                  ))}
                </select>
              </FormField>
              <FormField label={`Objective (${PERSPECTIVE_LABEL_MAP[cascadeForm.perspective]})`} required>
                <select
                  className={INPUT_CLS}
                  value={cascadeForm.objectiveCode}
                  onChange={(e) => setCascadeForm((f) => ({ ...f, objectiveCode: e.target.value }))}
                  required
                >
                  {cascadePerspectiveObjectives.length === 0 ? (
                    <option value="">No objectives in this perspective</option>
                  ) : (
                    cascadePerspectiveObjectives.map((o) => (
                      <option key={o.id} value={o.code}>{o.code} — {o.title}</option>
                    ))
                  )}
                </select>
              </FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Cascade Mode">
                <select className={INPUT_CLS} value={cascadeForm.cascadeMode} onChange={(e) => setCascadeForm((f) => ({ ...f, cascadeMode: e.target.value as CascadeLinkRecord['cascadeMode'] }))}>
                  <option value="SHARED">SHARED</option>
                  <option value="DIRECT_SPLIT">DIRECT_SPLIT</option>
                  <option value="CONTRIBUTION">CONTRIBUTION</option>
                </select>
              </FormField>
              <FormField label="Shared Weight %">
                <input type="number" className={INPUT_CLS} value={cascadeForm.sharedWeightPct} onChange={(e) => setCascadeForm((f) => ({ ...f, sharedWeightPct: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Target Value (req. on Submit)">
                <input
                  type="number"
                  step="0.1"
                  placeholder="Optional for draft"
                  className={INPUT_CLS}
                  value={cascadeForm.targetValue}
                  onChange={(e) => setCascadeForm((f) => ({ ...f, targetValue: e.target.value }))}
                />
              </FormField>
            </div>
            <FormField label="Working Notes / Draft Remarks">
              <textarea
                rows={2}
                placeholder="Notes saved with draft (not broadcast until submitted)…"
                className={INPUT_CLS}
                value={cascadeForm.notes}
                onChange={(e) => setCascadeForm((f) => ({ ...f, notes: e.target.value }))}
              />
            </FormField>
            {duplicateCascadeLink && (
              <div className="rounded-lg border border-red-200 dark:border-red-900/70 bg-red-50/90 dark:bg-red-950/35 px-3 py-2 text-xs text-red-800 dark:text-red-200 flex items-center justify-between gap-2">
                <span>
                  Duplicate cascade link: <strong>{duplicateCascadeLink.childUnit}</strong> is already linked to{' '}
                  <strong>{duplicateCascadeLink.objectiveCode}</strong> under {duplicateCascadeLink.parentPlan}.
                </span>
                <button
                  type="button"
                  onClick={() => openCascadeModal('edit', duplicateCascadeLink)}
                  className="shrink-0 px-2 py-1 rounded border border-red-300 dark:border-red-800 bg-white dark:bg-[#151e29] text-[11px] font-semibold text-red-700 dark:text-red-300 cursor-pointer"
                >
                  Edit Existing
                </button>
              </div>
            )}
            <div className="flex flex-wrap items-center justify-between gap-2 pt-2">
              <span className="text-[11px] text-slate-500 dark:text-slate-400">
                Save incomplete allocations as Draft. Full validation runs on Submit.
              </span>
              <div className="flex items-center gap-2">
                <SecondaryButton onClick={() => setCascadeModal(null)}>Cancel</SecondaryButton>
                <SecondaryButton onClick={saveCascadeAsDraft}>
                  <FileEdit className="w-3.5 h-3.5" />
                  <span>Save as Draft</span>
                </SecondaryButton>
                <PrimaryButton
                  type="submit"
                  disabled={!!duplicateCascadeLink || cascadePerspectiveObjectives.length === 0 || !cascadeForm.objectiveCode}
                >
                  <Send className="w-3.5 h-3.5" />
                  <span>Validate &amp; Submit</span>
                </PrimaryButton>
              </div>
            </div>
          </form>
        </ModalDialog>

        <ConfirmDialog
          open={!!confirmDelete}
          title={confirmDelete?.title ?? ''}
          message={confirmDelete?.message ?? ''}
          onCancel={() => setConfirmDelete(null)}
          onConfirm={() => confirmDelete?.onConfirm()}
        />
      </div>
    );
  }

  // CYCLES & PLANS + PERFORMANCE CALENDAR
  return (
    <div>
      <ModuleHeader
        title={viewId === 'planning-schedule' ? 'Performance Governance Calendar' : 'Strategic Cycles, Plans & Periods'}
        subtitle="Manage enterprise strategic plans, lock/unlock fiscal measurement periods, and clone plan architectures into new cycles."
        actions={
          <CrudToolbar
            createLabel="New Planning Cycle"
            onCreate={() => openCycleModal('create')}
            extraActions={
              <SecondaryButton onClick={() => openCycleModal('clone', cycles[0])}>
                <CopyPlus className="w-3.5 h-3.5" />
                <span>Clone Active Plan</span>
              </SecondaryButton>
            }
          />
        }
      />

      <KpiMetricStrip
        items={[
          { label: 'Total Cycles', value: cycles.length, note: 'Enterprise & annual tiers', tone: 'teal' },
          { label: 'Active Cycles', value: cycles.filter((c) => c.status === 'ACTIVE').length, note: 'Open for period reporting', tone: 'emerald' },
          { label: 'Fiscal Periods', value: periods.length, note: 'Quarterly & annual cadence', tone: 'teal' },
          { label: 'Locked Periods', value: periods.filter((p) => p.isLocked).length, note: 'Sealed against edits', tone: 'amber' },
        ]}
      />

      <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

      <div className="space-y-4">
        <Panel title="Planning Cycles Register">
          <DataTable
            rows={cycles}
            exportFilename="Strategic_Cycles"
            columns={[
              { key: 'code', label: 'Plan Code' },
              { key: 'label', label: 'Cycle Label' },
              { key: 'type', label: 'Level' },
              { key: 'calendar', label: 'Calendar' },
              { key: 'objectivesCount', label: 'Obj', align: 'right' },
              { key: 'kpisCount', label: 'KPIs', align: 'right' },
              { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (c) => (
                  <RowActions
                    onEdit={() => openCycleModal('edit', c)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Cycle ${c.code}`,
                        message: `Delete planning cycle "${c.label}"?`,
                        onConfirm: () => {
                          setCycles((prev) => prev.filter((x) => x.id !== c.id));
                          setConfirmDelete(null);
                          notify(`Deleted cycle ${c.code}.`);
                        },
                      })
                    }
                    extra={
                      <button
                        type="button"
                        onClick={() => openCycleModal('clone', c)}
                        className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] cursor-pointer"
                      >
                        <CopyPlus className="w-3 h-3" />
                        <span>Clone</span>
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>

        <Panel title="Fiscal Measurement Schedule">
          <DataTable
            rows={periods}
            exportFilename="Fiscal_Periods"
            columns={[
              { key: 'seq', label: '#', align: 'right', width: '60px' },
              { key: 'code', label: 'Code' },
              { key: 'label', label: 'Period Label' },
              { key: 'startDate', label: 'Start Date' },
              { key: 'endDate', label: 'End Date' },
              {
                key: 'isLocked',
                label: 'Lock Status',
                render: (p) => <StatusText status={p.isLocked ? 'LOCKED' : 'OPEN'} />,
              },
              {
                key: 'id',
                label: 'Governance',
                render: (p) => (
                  <button
                    type="button"
                    onClick={() => {
                      setPeriods((prev) =>
                        prev.map((x) => (x.id === p.id ? { ...x, isLocked: !x.isLocked } : x))
                      );
                      notify(`${p.isLocked ? 'Unlocked' : 'Locked'} fiscal period ${p.code}.`);
                    }}
                    className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
                  >
                    {p.isLocked ? <Unlock className="w-3 h-3" /> : <Lock className="w-3 h-3" />}
                    <span>{p.isLocked ? 'Unlock Period' : 'Lock Period'}</span>
                  </button>
                ),
              },
            ]}
          />
        </Panel>
      </div>

      <ModalDialog
        open={!!cycleModal}
        title={
          cycleModal?.mode === 'edit'
            ? `Edit Cycle — ${cycleModal.item?.code}`
            : cycleModal?.mode === 'clone'
            ? 'Clone Strategic Plan Architecture'
            : 'Create Strategic Planning Cycle'
        }
        subtitle="Configure cycle dates, Ethiopian/Gregorian calendar mode, and hierarchy ownership."
        onClose={() => setCycleModal(null)}
      >
        <form onSubmit={submitCycleForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Cycle Code" required>
              <input className={INPUT_CLS} value={cycleForm.code} onChange={(e) => setCycleForm((f) => ({ ...f, code: e.target.value }))} required />
            </FormField>
            <FormField label="Plan Tier">
              <select className={INPUT_CLS} value={cycleForm.type} onChange={(e) => setCycleForm((f) => ({ ...f, type: e.target.value as PlanningCycle['type'] }))}>
                <option value="STRATEGIC_PLAN">STRATEGIC_PLAN</option>
                <option value="ANNUAL_PLAN">ANNUAL_PLAN</option>
                <option value="SUBORDINATE_PLAN">SUBORDINATE_PLAN</option>
              </select>
            </FormField>
          </div>
          <FormField label="Cycle Label" required>
            <input className={INPUT_CLS} value={cycleForm.label} onChange={(e) => setCycleForm((f) => ({ ...f, label: e.target.value }))} required />
          </FormField>
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <FormField label="Calendar">
              <select className={INPUT_CLS} value={cycleForm.calendar} onChange={(e) => setCycleForm((f) => ({ ...f, calendar: e.target.value as PlanningCycle['calendar'] }))}>
                <option value="ET">Ethiopian (EFY)</option>
                <option value="GC">Gregorian (GC)</option>
              </select>
            </FormField>
            <FormField label="Start Date">
              <input type="date" className={INPUT_CLS} value={cycleForm.startDate} onChange={(e) => setCycleForm((f) => ({ ...f, startDate: e.target.value }))} />
            </FormField>
            <FormField label="End Date">
              <input type="date" className={INPUT_CLS} value={cycleForm.endDate} onChange={(e) => setCycleForm((f) => ({ ...f, endDate: e.target.value }))} />
            </FormField>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setCycleModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">
              <Plus className="w-3.5 h-3.5" />
              <span>{cycleModal?.mode === 'edit' ? 'Save Cycle' : 'Create Cycle'}</span>
            </PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={!!confirmDelete}
        title={confirmDelete?.title ?? ''}
        message={confirmDelete?.message ?? ''}
        onCancel={() => setConfirmDelete(null)}
        onConfirm={() => confirmDelete?.onConfirm()}
      />
    </div>
  );
}
