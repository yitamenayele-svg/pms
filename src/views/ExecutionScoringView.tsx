import React, { useMemo, useState } from 'react';
import { Check, Lock, Plus, RotateCcw } from 'lucide-react';
import { EXECUTIVE_DATASETS, SCORECARD_SNAPSHOTS, USER_PROFILE } from '../data/epmsData';
import {
  EVIDENCE_QUEUE,
  INITIAL_RESTATEMENTS,
  KPI_CATALOGUE,
  OPERATIONAL_TASKS,
  type EvidenceItemRecord,
  type KpiCatalogueRecord,
  type OperationalTaskRecord,
  type RestatementRecord,
} from '../data/epmsViewsData';
import type { ScorecardSnapshot } from '../types/epms';
import {
  matchesBusinessUnit,
  matchesDateRange,
  resolveUnitRiskSeverity,
  unitMatchesGlobalRiskFilter,
  useGlobalFilters,
} from '../context/GlobalFilterContext';
import { RadialScoreGauge } from '../components/charts/PerformanceCharts';
import { KpiMetricStrip, ModuleHeader } from '../components/ui/ModuleWorkspace';
import { KpiApprovalDrawer, type KpiApprovalItem, type KpiDecisionPayload } from '../components/ui/KpiApprovalDrawer';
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

export function ExecutionScoringView({ viewId }: { viewId: string }) {
  const [kpis, setKpis] = useState<KpiCatalogueRecord[]>(KPI_CATALOGUE);
  const [selectedKpiId, setSelectedKpiId] = useState<string>(KPI_CATALOGUE[0].id);
  const [actualInput, setActualInput] = useState<string>(String(KPI_CATALOGUE[0].actual));
  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);
  const [reviewItem, setReviewItem] = useState<{
    item: KpiApprovalItem;
    kind: 'KPI' | 'EVIDENCE' | 'RESTATEMENT' | 'SNAPSHOT';
    sourceId: string;
  } | null>(null);

  const [tasks, setTasks] = useState<OperationalTaskRecord[]>(OPERATIONAL_TASKS);
  const [evidenceList, setEvidenceList] = useState<EvidenceItemRecord[]>(EVIDENCE_QUEUE);
  const [snapshots, setSnapshots] = useState<ScorecardSnapshot[]>(SCORECARD_SNAPSHOTS);
  const [restatements, setRestatements] = useState<RestatementRecord[]>(INITIAL_RESTATEMENTS);

  const [confirmDelete, setConfirmDelete] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);

  // Task CRUD Modal
  const [taskModal, setTaskModal] = useState<{ mode: 'create' | 'edit'; item?: OperationalTaskRecord } | null>(null);
  const [taskForm, setTaskForm] = useState({
    code: '',
    title: '',
    kpiCode: 'KPI-101',
    owner: 'Tigist Hailu',
    unit: 'Addis Ababa Central Hub',
    priority: 'HIGH' as OperationalTaskRecord['priority'],
    dueDate: '2026-01-15',
    progressPct: 50,
  });

  // Evidence Upload Modal
  const [evModalOpen, setEvModalOpen] = useState(false);
  const [evForm, setEvForm] = useState({
    kpiName: KPI_CATALOGUE[0].name,
    unit: 'Addis Ababa Central Hub',
    artifactName: 'Q2_Verified_Audit_Pack.pdf',
    reportedActual: '95.4%',
  });

  // Restatement Modal
  const [restateModalOpen, setRestateModalOpen] = useState(false);
  const [restateForm, setRestateForm] = useState({
    kpiCode: 'KPI-204',
    unit: 'Procurement & Tender',
    period: 'Q1-26',
    previousScore: 78.9,
    proposedScore: 84.5,
    reason: '',
  });

  // Scorecard Sandbox interactive parameters
  const [floorPct, setFloorPct] = useState(50);
  const [capPct, setCapPct] = useState(120);
  const [kpiWeightSplit, setKpiWeightSplit] = useState(70);
  const [rawKpiAchieved, setRawKpiAchieved] = useState(94);
  const [compScore, setCompScore] = useState(88);

  const simulatedKpiScore = useMemo(() => {
    if (rawKpiAchieved < floorPct) return 0;
    return Math.min(capPct, rawKpiAchieved);
  }, [rawKpiAchieved, floorPct, capPct]);

  const simulatedComposite = useMemo(() => {
    const compWeight = 100 - kpiWeightSplit;
    return (simulatedKpiScore * kpiWeightSplit + compScore * compWeight) / 100;
  }, [simulatedKpiScore, kpiWeightSplit, compScore]);

  const selectedKpi = kpis.find((k) => k.id === selectedKpiId) ?? kpis[0];

  function notify(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
  }

  function handleSaveActual(e: React.FormEvent) {
    e.preventDefault();
    const numericActual = Number(actualInput);
    if (Number.isNaN(numericActual)) return;
    setKpis((prev) =>
      prev.map((k) => {
        if (k.id !== selectedKpi.id) return k;
        const scorePct =
          k.polarity === 'HIGHER_BETTER'
            ? Math.min(120, (numericActual / Math.max(0.1, k.target)) * 100)
            : Math.min(120, (k.target / Math.max(0.1, numericActual)) * 100);
        return {
          ...k,
          actual: numericActual,
          scorePct,
          status: scorePct >= 85 ? 'ON_TRACK' : 'AT_RISK',
        };
      })
    );
    notify(`Saved actual ${numericActual} ${selectedKpi.unitMeasure} for ${selectedKpi.code}.`);
  }

  function openTaskModal(mode: 'create' | 'edit', item?: OperationalTaskRecord) {
    if (mode === 'edit' && item) {
      setTaskForm({
        code: item.code,
        title: item.title,
        kpiCode: item.kpiCode,
        owner: item.owner,
        unit: item.unit,
        priority: item.priority,
        dueDate: item.dueDate,
        progressPct: item.progressPct,
      });
    } else {
      setTaskForm({
        code: `TSK-${430 + tasks.length}`,
        title: '',
        kpiCode: kpis[0]?.code ?? 'KPI-101',
        owner: 'Tigist Hailu',
        unit: 'Addis Ababa Central Hub',
        priority: 'HIGH',
        dueDate: '2026-01-20',
        progressPct: 0,
      });
    }
    setTaskModal({ mode, item });
  }

  function submitTaskForm(e: React.FormEvent) {
    e.preventDefault();
    if (!taskForm.title.trim()) return;
    const progress = Number(taskForm.progressPct);
    const derivedStatus: OperationalTaskRecord['status'] =
      progress >= 100 ? 'COMPLETED' : progress > 0 ? 'IN_PROGRESS' : 'PENDING';
    if (taskModal?.mode === 'edit' && taskModal.item) {
      setTasks((prev) =>
        prev.map((t) =>
          t.id === taskModal.item!.id
            ? { ...t, ...taskForm, progressPct: progress, status: derivedStatus }
            : t
        )
      );
      notify(`Updated deliverable ${taskForm.code}.`);
    } else {
      const created: OperationalTaskRecord = {
        id: `tsk-${Date.now()}`,
        ...taskForm,
        progressPct: progress,
        status: derivedStatus,
      };
      setTasks((prev) => [created, ...prev]);
      notify(`Created deliverable ${created.code}.`);
    }
    setTaskModal(null);
  }

  function toggleTaskCompletion(taskId: string) {
    setTasks((prev) =>
      prev.map((t) =>
        t.id === taskId
          ? {
              ...t,
              status: t.status === 'COMPLETED' ? 'IN_PROGRESS' : 'COMPLETED',
              progressPct: t.status === 'COMPLETED' ? 75 : 100,
            }
          : t
      )
    );
  }

  function submitEvidence(e: React.FormEvent) {
    e.preventDefault();
    if (!evForm.artifactName.trim()) return;
    const created: EvidenceItemRecord = {
      id: `ev-${Date.now()}`,
      refCode: `EVD-${9030 + evidenceList.length}`,
      kpiName: evForm.kpiName,
      unit: evForm.unit,
      submittedBy: USER_PROFILE.fullName,
      submittedAt: new Date().toISOString().slice(0, 16).replace('T', ' '),
      artifactName: evForm.artifactName.trim(),
      reportedActual: evForm.reportedActual,
      status: 'PENDING',
    };
    setEvidenceList((prev) => [created, ...prev]);
    setEvModalOpen(false);
    notify(`Uploaded evidence ${created.refCode} to verification queue.`);
  }

  function submitRestatement(e: React.FormEvent) {
    e.preventDefault();
    if (!restateForm.reason.trim()) return;
    const created: RestatementRecord = {
      id: `rst-${Date.now()}`,
      code: `RST-2026-0${restatements.length + 1}`,
      kpiCode: restateForm.kpiCode,
      unit: restateForm.unit,
      period: restateForm.period,
      previousScore: Number(restateForm.previousScore),
      proposedScore: Number(restateForm.proposedScore),
      reason: restateForm.reason.trim(),
      status: 'PENDING',
    };
    setRestatements((prev) => [created, ...prev]);
    setRestateModalOpen(false);
    notify(`Submitted score restatement ${created.code} for Planning & Audit review.`);
  }

  function sealNewSnapshot() {
    const hash = Math.random().toString(16).slice(2, 18);
    const created: ScorecardSnapshot = {
      id: `snap-${Date.now()}`,
      subjectType: 'UNIT',
      subjectCode: 'HUB-BD',
      subjectName: 'Bahir Dar Regional Hub',
      cycleLabel: 'FY 2025/26 Annual Plan',
      periodLabel: 'Q2-26',
      version: 1,
      finalScore: 86.2,
      rating: 4.1,
      completenessPct: 100,
      finalizedAt: new Date().toISOString().slice(0, 16).replace('T', ' '),
      sha256Prefix: hash,
    };
    setSnapshots((prev) => [created, ...prev]);
    notify(`Sealed immutable SHA-256 snapshot (${hash}) for ${created.subjectName}.`);
  }

  function handleDrawerDecision(decision: KpiDecisionPayload['decision'], payload: KpiDecisionPayload) {
    if (!reviewItem) return;
    if (decision === 'NOTE') {
      notify(`Saved variance note for ${reviewItem.item.code}.`);
      return;
    }
    const { kind, sourceId } = reviewItem;
    if (kind === 'KPI') {
      const nextStatus: KpiCatalogueRecord['status'] =
        decision === 'APPROVE' ? 'ON_TRACK' : 'AT_RISK';
      setKpis((prev) => prev.map((k) => (k.id === sourceId ? { ...k, status: nextStatus } : k)));
    } else if (kind === 'EVIDENCE') {
      const nextStatus: EvidenceItemRecord['status'] =
        decision === 'APPROVE' ? 'VERIFIED' : 'RETURNED';
      setEvidenceList((prev) => prev.map((e) => (e.id === sourceId ? { ...e, status: nextStatus } : e)));
    } else if (kind === 'RESTATEMENT') {
      const nextStatus: RestatementRecord['status'] =
        decision === 'APPROVE' ? 'APPROVED' : decision === 'REJECT' ? 'REJECTED' : 'PENDING';
      setRestatements((prev) => prev.map((r) => (r.id === sourceId ? { ...r, status: nextStatus } : r)));
    }
    const tone = decision === 'APPROVE' ? 'success' : 'warning';
    notify(
      `${decision === 'APPROVE' ? 'Approved' : decision === 'RETURN' ? 'Returned' : 'Rejected'} ${reviewItem.item.code} — ${payload.comment}`,
      tone
    );
  }

  function openKpiDrawer(k: KpiCatalogueRecord) {
    setReviewItem({
      kind: 'KPI',
      sourceId: k.id,
      item: {
        id: `kpi:${k.id}`,
        code: k.code,
        title: k.name,
        kicker: 'KPI Actual Variance & Approval',
        subtitle: `${k.objectiveCode} · ${k.frequency}`,
        perspective: k.perspective,
        objectiveCode: k.objectiveCode,
        owner: USER_PROFILE.fullName,
        unit: USER_PROFILE.unit,
        periodLabel: 'FY 2025/26 Q2',
        status: k.status,
        baseline: k.baseline,
        target: k.target,
        actual: k.actual,
        scorePct: k.scorePct,
        weightPct: k.weightPct,
        unitMeasure: k.unitMeasure,
        direction: k.polarity,
      },
    });
  }

  const approvalDrawerNode = (
    <KpiApprovalDrawer
      open={!!reviewItem}
      item={reviewItem?.item ?? null}
      onClose={() => setReviewItem(null)}
      onDecision={handleDrawerDecision}
      reviewerName={USER_PROFILE.fullName}
      reviewerRole={USER_PROFILE.title}
    />
  );

  // Interactive Actuals Entry & Annual Plan
  if (viewId === 'execution-actuals' || viewId === 'execution-annual-plan') {
    return (
      <div>
        <ModuleHeader
          title={viewId === 'execution-actuals' ? 'KPI Actuals Entry & Variance' : 'Operational Annual Plan'}
          subtitle="Record periodic KPI actual achievements with automatic polarity normalization and variance diagnostics."
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

        <Panel
          title="Submit or Update Periodic KPI Actual"
          subtitle="Select an indicator below to recalculate normalized score immediately"
          className="mb-4"
        >
          <form onSubmit={handleSaveActual} className="grid grid-cols-1 md:grid-cols-4 gap-3 items-end text-xs">
            <div className="md:col-span-2">
              <label className="block font-semibold text-slate-700 dark:text-slate-200 mb-1">
                Balanced Scorecard KPI
              </label>
              <select
                value={selectedKpiId}
                onChange={(e) => {
                  const next = kpis.find((k) => k.id === e.target.value);
                  setSelectedKpiId(e.target.value);
                  if (next) setActualInput(String(next.actual));
                }}
                className={INPUT_CLS}
              >
                {kpis.map((k) => (
                  <option key={k.id} value={k.id}>
                    {k.code} — {k.name} (Target: {k.target} {k.unitMeasure})
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block font-semibold text-slate-700 dark:text-slate-200 mb-1">
                Actual Value ({selectedKpi.unitMeasure})
              </label>
              <input
                type="number"
                step="0.1"
                value={actualInput}
                onChange={(e) => setActualInput(e.target.value)}
                className={`${INPUT_CLS} font-mono`}
              />
            </div>
            <PrimaryButton type="submit" className="py-2 justify-center">
              Save &amp; Recalculate
            </PrimaryButton>
          </form>
        </Panel>

        <Panel title="FY 2025/26 Annual KPI Contract">
          <DataTable
            rows={kpis}
            exportFilename="Annual_Plan_Actuals"
            columns={[
              { key: 'code', label: 'Code', width: '90px' },
              { key: 'name', label: 'Indicator' },
              { key: 'weightPct', label: 'Weight %', align: 'right' },
              { key: 'target', label: 'Target', align: 'right' },
              { key: 'actual', label: 'Actual', align: 'right' },
              { key: 'scorePct', label: 'Score', align: 'right', render: (k) => <ScoreValue value={k.scorePct} /> },
              { key: 'status', label: 'Status', render: (k) => <StatusText status={k.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (k) => (
                  <RowActions
                    editLabel="Update Actual"
                    onEdit={() => {
                      setSelectedKpiId(k.id);
                      setActualInput(String(k.actual));
                    }}
                    extra={
                      <button
                        type="button"
                        onClick={() => openKpiDrawer(k)}
                        className="px-2 py-1 text-[11px] font-semibold rounded border border-emerald-300 dark:border-emerald-700 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-50 dark:hover:bg-emerald-950/40 cursor-pointer whitespace-nowrap"
                      >
                        Review / Audit
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        {approvalDrawerNode}
      </div>
    );
  }

  // Operational Tasks / Unplanned / Portfolio
  if (
    viewId === 'execution-tasks' ||
    viewId === 'execution-unplanned' ||
    viewId === 'growth-initiatives' ||
    viewId === 'growth-action-plans' ||
    viewId === 'growth-delivery'
  ) {
    const labelMap: Record<string, { title: string; sub: string; createBtn: string }> = {
      'execution-tasks': {
        title: 'Operational Deliverables & Tasks Board',
        sub: 'Create, edit, complete, or remove operational deliverables linked to Balanced Scorecard KPIs.',
        createBtn: 'New Deliverable',
      },
      'execution-unplanned': {
        title: 'Unplanned & Ad-Hoc Mandate Register',
        sub: 'Log and manage urgent ministerial and cold-chain surge tasks executed outside the annual baseline plan.',
        createBtn: 'Log Unplanned Work',
      },
      'growth-initiatives': {
        title: 'Strategic Themes & Capital Initiatives',
        sub: 'Portfolio oversight for cold-chain expansion, HCMIS modernization, and pooled procurement reform.',
        createBtn: 'New Initiative',
      },
      'growth-action-plans': {
        title: 'Corrective & Strategic Action Plans',
        sub: 'Targeted mitigation actions tied to lagging KPIs with milestone accountability.',
        createBtn: 'New Action Plan',
      },
      'growth-delivery': {
        title: 'Portfolio Delivery Timeline',
        sub: 'Milestone cadence, schedule progress %, and critical-path readiness across active initiatives.',
        createBtn: 'Add Milestone',
      },
    };
    const meta = labelMap[viewId] ?? labelMap['execution-tasks'];

    return (
      <div>
        <ModuleHeader
          title={meta.title}
          subtitle={meta.sub}
          actions={<CrudToolbar createLabel={meta.createBtn} onCreate={() => openTaskModal('create')} />}
        />
        <KpiMetricStrip
          items={[
            { label: 'Total Deliverables', value: tasks.length, note: 'Linked to active BSC KPIs', tone: 'teal' },
            { label: 'Completed', value: tasks.filter((t) => t.status === 'COMPLETED').length, note: 'Verified milestone closure', tone: 'emerald' },
            { label: 'In Progress', value: tasks.filter((t) => t.status === 'IN_PROGRESS').length, note: 'On track for Q2 window', tone: 'amber' },
            { label: 'Overdue', value: tasks.filter((t) => t.status === 'OVERDUE').length, note: 'Requires immediate intervention', tone: 'red' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

        <Panel title="Deliverables & Milestones Register">
          <DataTable
            rows={tasks}
            exportFilename="Operational_Tasks"
            columns={[
              { key: 'code', label: 'Code', width: '90px' },
              { key: 'title', label: 'Deliverable / Initiative' },
              { key: 'owner', label: 'Owner' },
              { key: 'kpiCode', label: 'KPI' },
              { key: 'dueDate', label: 'Due Date' },
              { key: 'progressPct', label: 'Progress', align: 'right', render: (t) => <ScoreValue value={t.progressPct} /> },
              { key: 'status', label: 'Status', render: (t) => <StatusText status={t.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (t) => (
                  <RowActions
                    onEdit={() => openTaskModal('edit', t)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete ${t.code}`,
                        message: `Remove "${t.title}" from the deliverables register?`,
                        onConfirm: () => {
                          setTasks((prev) => prev.filter((x) => x.id !== t.id));
                          setConfirmDelete(null);
                          notify(`Deleted deliverable ${t.code}.`);
                        },
                      })
                    }
                    extra={
                      <button
                        type="button"
                        onClick={() => toggleTaskCompletion(t.id)}
                        className="px-2 py-1 text-[11px] font-semibold rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
                      >
                        {t.status === 'COMPLETED' ? 'Reopen' : 'Done'}
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>

        <ModalDialog
          open={!!taskModal}
          title={taskModal?.mode === 'edit' ? `Edit Deliverable — ${taskModal.item?.code}` : meta.createBtn}
          onClose={() => setTaskModal(null)}
        >
          <form onSubmit={submitTaskForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Code" required>
                <input className={INPUT_CLS} value={taskForm.code} onChange={(e) => setTaskForm((f) => ({ ...f, code: e.target.value }))} required />
              </FormField>
              <FormField label="Aligned KPI">
                <select className={INPUT_CLS} value={taskForm.kpiCode} onChange={(e) => setTaskForm((f) => ({ ...f, kpiCode: e.target.value }))}>
                  {kpis.map((k) => (
                    <option key={k.id} value={k.code}>{k.code}</option>
                  ))}
                </select>
              </FormField>
              <FormField label="Priority">
                <select className={INPUT_CLS} value={taskForm.priority} onChange={(e) => setTaskForm((f) => ({ ...f, priority: e.target.value as OperationalTaskRecord['priority'] }))}>
                  <option value="CRITICAL">CRITICAL</option>
                  <option value="HIGH">HIGH</option>
                  <option value="MODERATE">MODERATE</option>
                </select>
              </FormField>
            </div>
            <FormField label="Deliverable / Initiative Title" required>
              <input className={INPUT_CLS} value={taskForm.title} onChange={(e) => setTaskForm((f) => ({ ...f, title: e.target.value }))} required />
            </FormField>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Owner">
                <input className={INPUT_CLS} value={taskForm.owner} onChange={(e) => setTaskForm((f) => ({ ...f, owner: e.target.value }))} />
              </FormField>
              <FormField label="Due Date">
                <input type="date" className={INPUT_CLS} value={taskForm.dueDate} onChange={(e) => setTaskForm((f) => ({ ...f, dueDate: e.target.value }))} />
              </FormField>
              <FormField label="Progress %">
                <input type="number" min={0} max={100} className={INPUT_CLS} value={taskForm.progressPct} onChange={(e) => setTaskForm((f) => ({ ...f, progressPct: Number(e.target.value) }))} />
              </FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setTaskModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Deliverable</PrimaryButton>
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

  // Evidence Queue
  if (viewId === 'execution-evidence') {
    return (
      <div>
        <ModuleHeader
          title="Documentary Evidence Verification Queue"
          subtitle="Upload, verify, return, or remove supporting evidence artifacts uploaded by regional hubs and directorates."
          actions={<CrudToolbar createLabel="Upload Evidence Pack" onCreate={() => setEvModalOpen(true)} />}
        />
        <KpiMetricStrip
          items={[
            { label: 'Pending Verification', value: evidenceList.filter((e) => e.status === 'PENDING').length, note: 'Awaiting reviewer sign-off', tone: 'amber' },
            { label: 'Verified Artifacts', value: evidenceList.filter((e) => e.status === 'VERIFIED').length, note: 'Sealed to KPI actuals', tone: 'emerald' },
            { label: 'Returned for Correction', value: evidenceList.filter((e) => e.status === 'RETURNED').length, note: 'Resubmission requested', tone: 'red' },
            { label: 'SLA Compliance', value: '94.2%', note: 'Reviewed within 48h window', tone: 'teal' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Evidence Submissions Queue">
          <DataTable
            rows={evidenceList}
            exportFilename="Evidence_Queue"
            columns={[
              { key: 'refCode', label: 'Ref' },
              { key: 'kpiName', label: 'KPI' },
              { key: 'unit', label: 'Submitting Unit' },
              { key: 'artifactName', label: 'Document Artifact' },
              { key: 'reportedActual', label: 'Actual', align: 'right' },
              { key: 'status', label: 'Status', render: (ev) => <StatusText status={ev.status} /> },
              {
                key: 'id',
                label: 'Review',
                render: (ev) => (
                  <RowActions
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Evidence ${ev.refCode}`,
                        message: `Remove evidence pack "${ev.artifactName}"?`,
                        onConfirm: () => {
                          setEvidenceList((prev) => prev.filter((x) => x.id !== ev.id));
                          setConfirmDelete(null);
                          notify(`Removed evidence ${ev.refCode}.`);
                        },
                      })
                    }
                    extra={
                      <>
                        <button
                          type="button"
                          onClick={() =>
                            setReviewItem({
                              kind: 'EVIDENCE',
                              sourceId: ev.id,
                              item: {
                                id: `ev:${ev.id}`,
                                code: ev.refCode,
                                title: ev.kpiName,
                                kicker: 'Evidence Pack Verification',
                                subtitle: ev.artifactName,
                                owner: ev.submittedBy,
                                unit: ev.unit,
                                periodLabel: ev.submittedAt,
                                status: ev.status,
                                varianceNote: `Reported actual: ${ev.reportedActual} · Artifact: ${ev.artifactName}`,
                              },
                            })
                          }
                          className="px-2 py-1 text-[11px] font-semibold rounded border border-emerald-300 dark:border-emerald-700 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-50 dark:hover:bg-emerald-950/40 cursor-pointer whitespace-nowrap"
                        >
                          Audit
                        </button>
                        <button
                          type="button"
                          onClick={() => {
                            setEvidenceList((prev) => prev.map((x) => (x.id === ev.id ? { ...x, status: 'VERIFIED' } : x)));
                            notify(`Verified evidence ${ev.refCode}.`);
                          }}
                          className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer"
                        >
                          <Check className="w-3 h-3" />
                          <span>Verify</span>
                        </button>
                        <button
                          type="button"
                          onClick={() => {
                            setEvidenceList((prev) => prev.map((x) => (x.id === ev.id ? { ...x, status: 'RETURNED' } : x)));
                            notify(`Returned evidence ${ev.refCode} for revision.`, 'warning');
                          }}
                          className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded border border-slate-200 dark:border-slate-700 hover:border-amber-500 text-amber-700 dark:text-amber-400 cursor-pointer"
                        >
                          <RotateCcw className="w-3 h-3" />
                          <span>Return</span>
                        </button>
                      </>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        {approvalDrawerNode}

        <ModalDialog open={evModalOpen} title="Submit Supporting Documentary Evidence" onClose={() => setEvModalOpen(false)}>
          <form onSubmit={submitEvidence} className="space-y-4">
            <FormField label="KPI Name" required>
              <select className={INPUT_CLS} value={evForm.kpiName} onChange={(e) => setEvForm((f) => ({ ...f, kpiName: e.target.value }))}>
                {kpis.map((k) => (
                  <option key={k.id} value={k.name}>{k.code} — {k.name}</option>
                ))}
              </select>
            </FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Submitting Unit">
                <input className={INPUT_CLS} value={evForm.unit} onChange={(e) => setEvForm((f) => ({ ...f, unit: e.target.value }))} />
              </FormField>
              <FormField label="Reported Actual">
                <input className={INPUT_CLS} value={evForm.reportedActual} onChange={(e) => setEvForm((f) => ({ ...f, reportedActual: e.target.value }))} />
              </FormField>
            </div>
            <FormField label="Artifact Filename / Reference" required>
              <input className={INPUT_CLS} value={evForm.artifactName} onChange={(e) => setEvForm((f) => ({ ...f, artifactName: e.target.value }))} required />
            </FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setEvModalOpen(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Submit Evidence</PrimaryButton>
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

  // Interactive Scorecard Sandbox Simulator
  if (viewId === 'scoring-preview') {
    return (
      <div>
        <ModuleHeader
          title="Scorecard Scoring Sandbox"
          subtitle="Interactive simulator to test floor cutoffs, stretch caps, and KPI vs Competency weighting formulas before period finalization."
        />
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <Panel title="Policy Parameter Controls" className="lg:col-span-6 space-y-4">
            <div className="space-y-1.5 text-xs">
              <div className="flex justify-between font-semibold">
                <span>Minimum Floor Threshold (Zero below)</span>
                <span className="font-mono">{floorPct}%</span>
              </div>
              <input type="range" min={30} max={70} value={floorPct} onChange={(e) => setFloorPct(Number(e.target.value))} className="w-full accent-[#16a34a]" />
            </div>
            <div className="space-y-1.5 text-xs">
              <div className="flex justify-between font-semibold">
                <span>Maximum Stretch Cap</span>
                <span className="font-mono">{capPct}%</span>
              </div>
              <input type="range" min={100} max={150} value={capPct} onChange={(e) => setCapPct(Number(e.target.value))} className="w-full accent-[#16a34a]" />
            </div>
            <div className="space-y-1.5 text-xs">
              <div className="flex justify-between font-semibold">
                <span>KPI vs Competency Weight Split</span>
                <span className="font-mono">{kpiWeightSplit}% / {100 - kpiWeightSplit}%</span>
              </div>
              <input type="range" min={50} max={90} value={kpiWeightSplit} onChange={(e) => setKpiWeightSplit(Number(e.target.value))} className="w-full accent-[#16a34a]" />
            </div>
            <div className="space-y-1.5 text-xs">
              <div className="flex justify-between font-semibold">
                <span>Simulated Raw KPI Achievement</span>
                <span className="font-mono">{rawKpiAchieved}%</span>
              </div>
              <input type="range" min={35} max={140} value={rawKpiAchieved} onChange={(e) => setRawKpiAchieved(Number(e.target.value))} className="w-full accent-[#16a34a]" />
            </div>
            <div className="space-y-1.5 text-xs">
              <div className="flex justify-between font-semibold">
                <span>Simulated 360° Competency Score</span>
                <span className="font-mono">{compScore}%</span>
              </div>
              <input type="range" min={50} max={100} value={compScore} onChange={(e) => setCompScore(Number(e.target.value))} className="w-full accent-[#16a34a]" />
            </div>
          </Panel>

          <Panel
            title="Simulated Dual-Track Output"
            subtitle={`Capped KPI Score: ${simulatedKpiScore.toFixed(1)}% · Composite Score: ${simulatedComposite.toFixed(1)}%`}
            className="lg:col-span-6 flex flex-col items-center justify-center"
          >
            <RadialScoreGauge value={simulatedComposite} title="Simulated Composite Score" max={capPct} />
          </Panel>
        </div>
      </div>
    );
  }

  // Governed Score Restatements
  if (viewId === 'scoring-restatements') {
    return (
      <div>
        <ModuleHeader
          title="Governed Score Restatements"
          subtitle="Request, approve, or reject post-finalization score restatements with mandatory audit justification."
          actions={<CrudToolbar createLabel="New Restatement Request" onCreate={() => setRestateModalOpen(true)} />}
        />
        <KpiMetricStrip
          items={[
            { label: 'Total Requests', value: restatements.length, note: 'FY 2025/26 cycle', tone: 'teal' },
            { label: 'Pending Audit', value: restatements.filter((r) => r.status === 'PENDING').length, note: 'Planning + Audit sign-off', tone: 'amber' },
            { label: 'Approved', value: restatements.filter((r) => r.status === 'APPROVED').length, note: 'Re-sealed into snapshot', tone: 'emerald' },
            { label: 'Rejected', value: restatements.filter((r) => r.status === 'REJECTED').length, note: 'Original score preserved', tone: 'red' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Restatement Governance Ledger">
          <DataTable
            rows={restatements}
            exportFilename="Score_Restatements"
            columns={[
              { key: 'code', label: 'Code', width: '115px' },
              { key: 'kpiCode', label: 'KPI' },
              { key: 'unit', label: 'Unit' },
              { key: 'period', label: 'Period' },
              { key: 'previousScore', label: 'Prior %', align: 'right', render: (r) => <ScoreValue value={r.previousScore} /> },
              { key: 'proposedScore', label: 'Proposed %', align: 'right', render: (r) => <ScoreValue value={r.proposedScore} /> },
              { key: 'reason', label: 'Justification' },
              { key: 'status', label: 'Status', render: (r) => <StatusText status={r.status} /> },
              {
                key: 'id',
                label: 'Decision',
                render: (r) => (
                  <RowActions
                    extra={
                      <>
                        <button
                          type="button"
                          onClick={() =>
                            setReviewItem({
                              kind: 'RESTATEMENT',
                              sourceId: r.id,
                              item: {
                                id: `rst:${r.id}`,
                                code: r.code,
                                title: `Restatement for ${r.kpiCode}`,
                                kicker: 'Governed Score Restatement Review',
                                subtitle: `${r.unit} · ${r.period}`,
                                unit: r.unit,
                                periodLabel: r.period,
                                status: r.status,
                                baseline: r.previousScore,
                                target: r.previousScore,
                                actual: r.proposedScore,
                                scorePct: r.proposedScore,
                                unitMeasure: '%',
                                direction: 'HIGHER_BETTER',
                                varianceNote: r.reason,
                              },
                            })
                          }
                          className="px-2 py-1 text-[11px] font-semibold rounded border border-emerald-300 dark:border-emerald-700 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-50 dark:hover:bg-emerald-950/40 cursor-pointer whitespace-nowrap"
                        >
                          Review
                        </button>
                        {r.status === 'PENDING' && (
                          <>
                            <button
                              type="button"
                              onClick={() => {
                                setRestatements((prev) => prev.map((x) => (x.id === r.id ? { ...x, status: 'APPROVED' } : x)));
                                notify(`Approved restatement ${r.code}.`);
                              }}
                              className="px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white cursor-pointer"
                            >
                              Approve
                            </button>
                            <button
                              type="button"
                              onClick={() => {
                                setRestatements((prev) => prev.map((x) => (x.id === r.id ? { ...x, status: 'REJECTED' } : x)));
                                notify(`Rejected restatement ${r.code}.`, 'warning');
                              }}
                              className="px-2 py-1 text-[11px] font-semibold rounded border border-slate-200 dark:border-slate-700 text-red-700 dark:text-red-400 cursor-pointer"
                            >
                              Reject
                            </button>
                          </>
                        )}
                      </>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        {approvalDrawerNode}

        <ModalDialog open={restateModalOpen} title="Submit Post-Finalization Restatement" onClose={() => setRestateModalOpen(false)}>
          <form onSubmit={submitRestatement} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="KPI Code">
                <select className={INPUT_CLS} value={restateForm.kpiCode} onChange={(e) => setRestateForm((f) => ({ ...f, kpiCode: e.target.value }))}>
                  {kpis.map((k) => (
                    <option key={k.id} value={k.code}>{k.code}</option>
                  ))}
                </select>
              </FormField>
              <FormField label="Prior Score %">
                <input type="number" step="0.1" className={INPUT_CLS} value={restateForm.previousScore} onChange={(e) => setRestateForm((f) => ({ ...f, previousScore: Number(e.target.value) }))} />
              </FormField>
              <FormField label="Proposed Score %">
                <input type="number" step="0.1" className={INPUT_CLS} value={restateForm.proposedScore} onChange={(e) => setRestateForm((f) => ({ ...f, proposedScore: Number(e.target.value) }))} />
              </FormField>
            </div>
            <FormField label="Unit">
              <input className={INPUT_CLS} value={restateForm.unit} onChange={(e) => setRestateForm((f) => ({ ...f, unit: e.target.value }))} />
            </FormField>
            <FormField label="Audit Justification" required>
              <textarea rows={3} className={INPUT_CLS} value={restateForm.reason} onChange={(e) => setRestateForm((f) => ({ ...f, reason: e.target.value }))} required />
            </FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setRestateModalOpen(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">
                <Plus className="w-3.5 h-3.5" />
                <span>Submit Request</span>
              </PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  // Unit Scorecard, Employee Scorecard, Evaluations, Snapshots
  const { filters: globalFilters } = useGlobalFilters();
  const unitRows = EXECUTIVE_DATASETS['cyc-2026:ALL'].departments.filter(
    (u) =>
      matchesBusinessUnit(globalFilters, u.department, u.unitCode) &&
      unitMatchesGlobalRiskFilter(globalFilters, u.department, u.avgScore)
  );
  const filteredSnapshots = snapshots.filter(
    (s) =>
      matchesBusinessUnit(globalFilters, s.subjectName, s.subjectCode) &&
      matchesDateRange(globalFilters, s.finalizedAt) &&
      unitMatchesGlobalRiskFilter(globalFilters, s.subjectName, s.finalScore)
  );
  const filteredMeanScore = unitRows.length
    ? unitRows.reduce((acc, r) => acc + r.avgScore, 0) / unitRows.length
    : 0;
  const heading =
    viewId === 'scoring-unit'
      ? 'Organizational Unit Scorecards'
      : viewId === 'scoring-employee'
      ? `Employee Dual-Track Scorecard — ${USER_PROFILE.fullName}`
      : 'Scorecard Snapshots & Period Evaluation';

  return (
    <div>
      <ModuleHeader
        title={heading}
        subtitle="Audit finalized unit and individual scorecard snapshots, completeness checks, and SHA-256 verification seals."
        actions={
          <PrimaryButton onClick={sealNewSnapshot}>
            <Lock className="w-3.5 h-3.5" />
            <span>Finalize &amp; Seal Q2 Snapshot</span>
          </PrimaryButton>
        }
      />
      <KpiMetricStrip
        items={[
          { label: 'Filtered Mean Score', value: unitRows.length ? `${filteredMeanScore.toFixed(1)}%` : '—', note: 'FY 2025/26 matching scope', tone: 'emerald' },
          { label: 'Unit Scorecards Scored', value: unitRows.length, note: 'HQ Directorates & Hubs', tone: 'teal' },
          { label: 'Sealed Snapshots', value: filteredSnapshots.length, note: '100% SHA-256 verifiable', tone: 'teal' },
          { label: 'Pending Restatements', value: restatements.filter((r) => r.status === 'PENDING').length, note: 'Requires Planning + Audit approval', tone: 'amber' },
        ]}
      />
      <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
      <div className="space-y-4">
        <Panel title="Unit Scorecard Standings">
          <DataTable
            rows={unitRows.map((u) => ({
              ...u,
              id: u.unitId,
              riskSeverity: resolveUnitRiskSeverity(u.department, u.avgScore),
            }))}
            exportFilename="Unit_Scorecards"
            columns={[
              { key: 'unitCode', label: 'Code', width: '95px' },
              { key: 'department', label: 'Unit Name' },
              { key: 'kpisAchieved', label: 'KPIs Hit', align: 'right', render: (u) => `${u.kpisAchieved} / ${u.kpisTotal}` },
              { key: 'completenessPct', label: 'Completeness', align: 'right', render: (u) => <ScoreValue value={u.completenessPct} /> },
              { key: 'avgScore', label: 'Final Score', align: 'right', render: (u) => <ScoreValue value={u.avgScore} /> },
              { key: 'riskSeverity', label: 'Risk', render: (u) => <StatusText status={u.riskSeverity} /> },
              { key: 'rating', label: 'Rating', align: 'right', render: (u) => `${u.rating.toFixed(1)} / 5` },
            ]}
          />
        </Panel>
        <Panel title="Immutable Snapshots Register" subtitle="Click any snapshot row to inspect audit trail and variance summary">
          <DataTable
            rows={filteredSnapshots}
            exportFilename="Scorecard_Snapshots"
            onRowClick={(s) =>
              setReviewItem({
                kind: 'SNAPSHOT',
                sourceId: s.id,
                item: {
                  id: `snap:${s.id}`,
                  code: s.subjectCode,
                  title: `${s.subjectName} — v${s.version}`,
                  kicker: 'Sealed Scorecard Snapshot Audit',
                  subtitle: `${s.cycleLabel} · ${s.periodLabel}`,
                  unit: s.subjectName,
                  periodLabel: s.periodLabel,
                  status: 'FINALIZED',
                  target: 85,
                  actual: s.finalScore,
                  scorePct: s.finalScore,
                  unitMeasure: '%',
                  direction: 'HIGHER_BETTER',
                  varianceNote: `Completeness ${s.completenessPct}% · Rating ${s.rating.toFixed(1)}/5 · SHA-256 prefix ${s.sha256Prefix}.`,
                },
              })
            }
            columns={[
              { key: 'subjectCode', label: 'Code' },
              { key: 'subjectName', label: 'Subject' },
              { key: 'periodLabel', label: 'Period' },
              { key: 'version', label: 'Ver', align: 'right' },
              { key: 'finalScore', label: 'Final Score', align: 'right', render: (s) => <ScoreValue value={s.finalScore} /> },
              { key: 'sha256Prefix', label: 'SHA-256 Prefix' },
              { key: 'finalizedAt', label: 'Finalized At' },
            ]}
          />
        </Panel>
      </div>
      {approvalDrawerNode}
    </div>
  );
}
