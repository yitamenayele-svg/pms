import React, { useMemo, useState } from 'react';
import {
  Check,
  CheckCircle2,
  Download,
  Lock,
  Play,
  RefreshCw,
  RotateCcw,
  ShieldCheck,
} from 'lucide-react';
import {
  FISCAL_PERIODS,
  INITIAL_NOTIFICATIONS,
  STRATEGIC_RISKS,
  USER_PROFILE,
} from '../data/epmsData';
import {
  APPROVAL_INBOX,
  AUDIT_TRAIL_ENTRIES,
  INITIAL_ASSIGNMENTS,
  INITIAL_CALIBRATION_BANDS,
  INITIAL_COMPETENCIES,
  INITIAL_COMP_BANDS,
  INITIAL_COMPLIANCE_ITEMS,
  INITIAL_DELEGATIONS,
  INITIAL_EMPLOYEES,
  INITIAL_ENGAGEMENT_EVENTS,
  INITIAL_GROWTH_PROGRAMS,
  INITIAL_INTEGRATIONS,
  INITIAL_JOB_POSITIONS,
  INITIAL_JOBS,
  INITIAL_METRIC_DICTIONARY,
  INITIAL_OKRS,
  INITIAL_PIPS,
  INITIAL_REPORT_DEFS,
  INITIAL_SYSTEM_POLICIES,
  INITIAL_WORKFLOW_DEFS,
  KPI_CATALOGUE,
  NINE_BOX_TALENT,
  ORG_UNITS,
  type ApprovalInboxRecord,
  type AssignmentRecord,
  type BackgroundJobRecord,
  type CalibrationPoolRecord,
  type CompBandRecord,
  type CompetencyReviewRecord,
  type ComplianceHoldRecord,
  type DelegationRecord,
  type EmployeeRecord,
  type EngagementEventRecord,
  type GrowthProgramRecord,
  type IntegrationConnectorRecord,
  type JobPositionRecord,
  type MetricDictionaryRecord,
  type OkrRecord,
  type OrgUnitRecord,
  type PipRecord,
  type ReportDefRecord,
  type SystemPolicyRecord,
  type TalentNineBoxRecord,
  type WorkflowDefRecord,
} from '../data/epmsViewsData';
import type { EpmsNotification, FiscalPeriod, StrategicRisk } from '../types/epms';
import { RiskMatrixGrid } from '../components/charts/PerformanceCharts';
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
  exportRowsToCsv,
} from '../components/ui/WorkspacePrimitives';

export function TalentGovernanceAdminView({ viewId }: { viewId: string }) {
  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);

  // Domain states with CRUD
  const [talentRows, setTalentRows] = useState<TalentNineBoxRecord[]>(NINE_BOX_TALENT);
  const [selectedBox, setSelectedBox] = useState<string | null>(null);
  const [talentModal, setTalentModal] = useState<{ mode: 'create' | 'edit'; item?: TalentNineBoxRecord } | null>(null);
  const [talentForm, setTalentForm] = useState({
    employeeCode: '',
    name: '',
    roleTitle: '',
    unit: 'Addis Ababa Central Hub',
    performanceScore: 4.2,
    potentialScore: 4.0,
    boxLabel: 'High Performer',
    readiness: 'READY_NOW' as TalentNineBoxRecord['readiness'],
  });

  const [pips, setPips] = useState<PipRecord[]>(INITIAL_PIPS);
  const [pipModal, setPipModal] = useState<{ mode: 'create' | 'edit'; item?: PipRecord } | null>(null);
  const [pipForm, setPipForm] = useState({
    code: '',
    employeeName: '',
    unit: 'Mekelle Regional Hub',
    triggerScore: 58,
    mentor: 'Tigist Hailu',
    targetEndDate: '2026-03-01',
    milestonesCompleted: '0 / 4',
    status: 'IN_PROGRESS' as PipRecord['status'],
  });

  const [okrs, setOkrs] = useState<OkrRecord[]>(INITIAL_OKRS);
  const [okrModal, setOkrModal] = useState<{ mode: 'create' | 'edit'; item?: OkrRecord } | null>(null);
  const [okrForm, setOkrForm] = useState({
    code: '',
    objective: '',
    keyResult: '',
    alignedKpi: 'KPI-101',
    owner: 'Tigist Hailu',
    progressPct: 60,
    status: 'ON_TRACK' as OkrRecord['status'],
  });

  // Risks CRUD
  const [risks, setRisks] = useState<StrategicRisk[]>(STRATEGIC_RISKS);
  const [riskModal, setRiskModal] = useState<{ likelihood: number; impact: number; risks: StrategicRisk[] } | null>(null);
  const [riskCrudModal, setRiskCrudModal] = useState<{ mode: 'create' | 'edit'; item?: StrategicRisk } | null>(null);
  const [riskForm, setRiskForm] = useState({
    code: '',
    title: '',
    perspective: 'Internal Supply Process',
    ownerUnit: 'Fleet & Cold-Chain Dist.',
    likelihood: 3 as StrategicRisk['likelihood'],
    impact: 4 as StrategicRisk['impact'],
    status: 'MITIGATING' as StrategicRisk['status'],
    mitigationPlan: '',
  });

  // Org CRUD
  const [orgUnits, setOrgUnits] = useState<OrgUnitRecord[]>(ORG_UNITS);
  const [unitModal, setUnitModal] = useState<{ mode: 'create' | 'edit'; item?: OrgUnitRecord } | null>(null);
  const [unitForm, setUnitForm] = useState({
    code: '',
    name: '',
    parentUnit: 'EPSS HQ',
    unitType: 'REGIONAL_HUB' as OrgUnitRecord['unitType'],
    headName: '',
    headcount: 85,
  });

  const [employees, setEmployees] = useState<EmployeeRecord[]>(INITIAL_EMPLOYEES);
  const [empModal, setEmpModal] = useState<{ mode: 'create' | 'edit'; item?: EmployeeRecord } | null>(null);
  const [empForm, setEmpForm] = useState({
    employeeCode: '',
    fullName: '',
    email: '',
    unitName: 'Addis Ababa Central Hub',
    positionTitle: '',
    grade: 'P-07',
    supervisorName: 'Tigist Hailu',
  });

  const [assignments, setAssignments] = useState<AssignmentRecord[]>(INITIAL_ASSIGNMENTS);
  const [asgModal, setAsgModal] = useState<{ mode: 'create' | 'edit'; item?: AssignmentRecord } | null>(null);
  const [asgForm, setAsgForm] = useState({
    employeeName: '',
    unitName: 'Addis Ababa Central Hub',
    roleType: 'PRIMARY' as AssignmentRecord['roleType'],
    supervisorName: 'Yitamen Ayele',
    effectiveFrom: '2025-12-15',
    allocationPct: 100,
  });

  const [positions, setPositions] = useState<JobPositionRecord[]>(INITIAL_JOB_POSITIONS);
  const [posModal, setPosModal] = useState<{ mode: 'create' | 'edit'; item?: JobPositionRecord } | null>(null);
  const [posForm, setPosForm] = useState({
    code: '',
    title: '',
    jobFamily: 'Supply Hub Operations',
    gradeBand: 'P-07',
    kpiWeightPct: 70,
    compWeightPct: 30,
    incumbents: 5,
  });

  // Workflow & Reports CRUD
  const [approvals, setApprovals] = useState<ApprovalInboxRecord[]>(APPROVAL_INBOX);
  const [delegations, setDelegations] = useState<DelegationRecord[]>(INITIAL_DELEGATIONS);
  const [delModal, setDelModal] = useState<{ mode: 'create' | 'edit'; item?: DelegationRecord } | null>(null);
  const [delForm, setDelForm] = useState({
    delegator: USER_PROFILE.fullName,
    delegatee: 'Meron Tsegaye',
    scope: 'Q2 Unit Actuals Approval',
    startDate: '2025-12-15',
    endDate: '2025-12-28',
  });
  const [notifs, setNotifs] = useState<EpmsNotification[]>(INITIAL_NOTIFICATIONS);
  const [reports, setReports] = useState<ReportDefRecord[]>(INITIAL_REPORT_DEFS);
  const [repModal, setRepModal] = useState<{ mode: 'create' | 'edit'; item?: ReportDefRecord } | null>(null);
  const [repForm, setRepForm] = useState({
    code: '',
    name: '',
    dataset: 'ScorecardSnapshots',
    format: 'PDF' as ReportDefRecord['format'],
    schedule: 'Quarterly',
  });

  // Admin CRUD states
  const [policies, setPolicies] = useState<SystemPolicyRecord[]>(INITIAL_SYSTEM_POLICIES);
  const [polModal, setPolModal] = useState<{ mode: 'create' | 'edit'; item?: SystemPolicyRecord } | null>(null);
  const [polForm, setPolForm] = useState({ key: '', category: 'Scoring Engine', value: '', description: '' });

  const [connectors, setConnectors] = useState<IntegrationConnectorRecord[]>(INITIAL_INTEGRATIONS);
  const [conModal, setConModal] = useState<{ mode: 'create' | 'edit'; item?: IntegrationConnectorRecord } | null>(null);
  const [conForm, setConForm] = useState({
    code: '',
    name: '',
    protocol: 'REST_OAUTH2' as IntegrationConnectorRecord['protocol'],
    cadence: 'Every 15 mins',
  });

  const [jobs, setJobs] = useState<BackgroundJobRecord[]>(INITIAL_JOBS);
  const [wfDefs, setWfDefs] = useState<WorkflowDefRecord[]>(INITIAL_WORKFLOW_DEFS);
  const [wfModal, setWfModal] = useState<{ mode: 'create' | 'edit'; item?: WorkflowDefRecord } | null>(null);
  const [wfForm, setWfForm] = useState({ code: '', name: '', entityType: 'KpiActual', stages: '', slaHours: 48 });

  const [compBands, setCompBands] = useState<CompBandRecord[]>(INITIAL_COMP_BANDS);
  const [compModal, setCompModal] = useState<{ mode: 'create' | 'edit'; item?: CompBandRecord } | null>(null);
  const [compForm, setCompForm] = useState({ grade: '', title: '', minEtb: 20000, midEtb: 25000, maxEtb: 31000, meritMultiplier: 1.1 });

  const [complianceHolds, setComplianceHolds] = useState<ComplianceHoldRecord[]>(INITIAL_COMPLIANCE_ITEMS);
  const [cmpModal, setCmpModal] = useState<{ mode: 'create' | 'edit'; item?: ComplianceHoldRecord } | null>(null);
  const [cmpForm, setCmpForm] = useState({
    code: '',
    requestType: 'LEGAL_HOLD' as ComplianceHoldRecord['requestType'],
    subjectRef: '',
    custodian: 'Girma Tesema',
    expiresAt: '2026-12-31',
  });

  const [closePeriods, setClosePeriods] = useState<FiscalPeriod[]>(FISCAL_PERIODS);

  // Differentiated module states
  const [competencies, setCompetencies] = useState<CompetencyReviewRecord[]>(INITIAL_COMPETENCIES);
  const [compRevModal, setCompRevModal] = useState(false);
  const [compRevForm, setCompRevForm] = useState({
    employeeName: '',
    unit: 'Addis Ababa Central Hub',
    competency: 'Cold-Chain Supply Leadership',
    selfRating: 4.2,
    managerRating: 4.3,
    peerRating: 4.1,
  });

  const [calibrationBands, setCalibrationBands] = useState<CalibrationPoolRecord[]>(INITIAL_CALIBRATION_BANDS);
  const [engagements, setEngagements] = useState<EngagementEventRecord[]>(INITIAL_ENGAGEMENT_EVENTS);
  const [engModal, setEngModal] = useState(false);
  const [engForm, setEngForm] = useState({ subject: '', participant: '', author: USER_PROFILE.fullName, tag: 'Monthly 1:1' });

  const [growthPrograms, setGrowthPrograms] = useState<GrowthProgramRecord[]>(INITIAL_GROWTH_PROGRAMS);
  const [gpModal, setGpModal] = useState(false);
  const [gpForm, setGpForm] = useState({ title: '', ownerOrUnit: '', metricLabel: '0 / 3 milestones', targetDate: '2026-03-30' });

  const [metricDict, setMetricDict] = useState<MetricDictionaryRecord[]>(INITIAL_METRIC_DICTIONARY);
  const [mdModal, setMdModal] = useState(false);
  const [mdForm, setMdForm] = useState({ code: '', metricName: '', formula: '', dataSource: 'CON-HCMIS', baselineVal: 80, forecastVal: 92, confidencePct: 88 });

  const [explorerSource, setExplorerSource] = useState<'KPI_CATALOGUE' | 'ORG_UNITS'>('KPI_CATALOGUE');
  const [settingsSection, setSettingsSection] = useState<string>('Scoring Engine');

  const filteredNineBox = useMemo(
    () => (selectedBox ? talentRows.filter((t) => t.boxLabel === selectedBox) : talentRows),
    [selectedBox, talentRows]
  );

  function notify(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
  }

  // ==================== 1. PIPs ====================
  if (viewId === 'people-pips') {
    return (
      <div>
        <ModuleHeader
          title="Performance Improvement Plans (PIP)"
          subtitle="Manage structured 60/90-day coaching milestones triggered automatically below the 60% scoring threshold."
          actions={
            <CrudToolbar
              createLabel="New PIP"
              onCreate={() => {
                setPipForm({
                  code: `PIP-2026-0${pips.length + 1}`,
                  employeeName: '',
                  unit: 'Mekelle Regional Hub',
                  triggerScore: 56,
                  mentor: 'Tigist Hailu',
                  targetEndDate: '2026-03-15',
                  milestonesCompleted: '0 / 4',
                  status: 'IN_PROGRESS',
                });
                setPipModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Active Coaching & Improvement Plans">
          <DataTable
            rows={pips}
            exportFilename="EPMS_PIPs"
            columns={[
              { key: 'code', label: 'Code', width: '115px' },
              { key: 'employeeName', label: 'Employee' },
              { key: 'unit', label: 'Unit' },
              { key: 'triggerScore', label: 'Score', align: 'right', render: (p) => <ScoreValue value={p.triggerScore} /> },
              { key: 'mentor', label: 'Assigned Mentor' },
              { key: 'milestonesCompleted', label: 'Milestones' },
              { key: 'status', label: 'Status', render: (p) => <StatusText status={p.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (p) => (
                  <RowActions
                    onEdit={() => {
                      setPipForm({ ...p });
                      setPipModal({ mode: 'edit', item: p });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete PIP ${p.code}`,
                        message: `Remove improvement plan for ${p.employeeName}?`,
                        onConfirm: () => {
                          setPips((prev) => prev.filter((x) => x.id !== p.id));
                          setConfirmDelete(null);
                          notify(`Deleted ${p.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!pipModal} title={pipModal?.mode === 'edit' ? `Edit ${pipModal.item?.code}` : 'Create Improvement Plan'} onClose={() => setPipModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!pipForm.employeeName.trim()) return;
              if (pipModal?.mode === 'edit' && pipModal.item) {
                setPips((prev) => prev.map((x) => (x.id === pipModal.item!.id ? { ...x, ...pipForm } : x)));
                notify(`Updated PIP ${pipForm.code}.`);
              } else {
                setPips((prev) => [{ id: `pip-${Date.now()}`, ...pipForm }, ...prev]);
                notify(`Created PIP ${pipForm.code}.`);
              }
              setPipModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="PIP Code" required><input className={INPUT_CLS} value={pipForm.code} onChange={(e) => setPipForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Employee Name" required><input className={INPUT_CLS} value={pipForm.employeeName} onChange={(e) => setPipForm((f) => ({ ...f, employeeName: e.target.value }))} required /></FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Mentor"><input className={INPUT_CLS} value={pipForm.mentor} onChange={(e) => setPipForm((f) => ({ ...f, mentor: e.target.value }))} /></FormField>
              <FormField label="Trigger Score %"><input type="number" step="0.1" className={INPUT_CLS} value={pipForm.triggerScore} onChange={(e) => setPipForm((f) => ({ ...f, triggerScore: Number(e.target.value) }))} /></FormField>
              <FormField label="Status">
                <select className={INPUT_CLS} value={pipForm.status} onChange={(e) => setPipForm((f) => ({ ...f, status: e.target.value as PipRecord['status'] }))}>
                  <option value="IN_PROGRESS">IN_PROGRESS</option>
                  <option value="AT_RISK">AT_RISK</option>
                  <option value="COMPLETED">COMPLETED</option>
                </select>
              </FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setPipModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save PIP</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  // ==================== 2. OKRs ====================
  if (viewId === 'growth-okrs') {
    return (
      <div>
        <ModuleHeader
          title="Agile Objectives & Key Results (OKRs)"
          subtitle="Quarterly team OKRs aligned upward to enterprise Balanced Scorecard indicators."
          actions={
            <CrudToolbar
              createLabel="New OKR"
              onCreate={() => {
                setOkrForm({
                  code: `OKR-Q2-0${okrs.length + 1}`,
                  objective: '',
                  keyResult: '',
                  alignedKpi: 'KPI-101',
                  owner: 'Tigist Hailu',
                  progressPct: 40,
                  status: 'ON_TRACK',
                });
                setOkrModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Aligned OKR Register">
          <DataTable
            rows={okrs}
            exportFilename="EPMS_OKRs"
            columns={[
              { key: 'code', label: 'Code', width: '105px' },
              { key: 'objective', label: 'Objective' },
              { key: 'keyResult', label: 'Key Result' },
              { key: 'alignedKpi', label: 'Aligned KPI' },
              { key: 'owner', label: 'Owner' },
              { key: 'progressPct', label: 'Progress', align: 'right', render: (o) => <ScoreValue value={o.progressPct} /> },
              { key: 'status', label: 'Status', render: (o) => <StatusText status={o.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (o) => (
                  <RowActions
                    onEdit={() => {
                      setOkrForm({ ...o });
                      setOkrModal({ mode: 'edit', item: o });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete ${o.code}`,
                        message: `Remove OKR "${o.objective}"?`,
                        onConfirm: () => {
                          setOkrs((prev) => prev.filter((x) => x.id !== o.id));
                          setConfirmDelete(null);
                          notify(`Deleted ${o.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!okrModal} title={okrModal?.mode === 'edit' ? `Edit ${okrModal.item?.code}` : 'Create Team OKR'} onClose={() => setOkrModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!okrForm.objective.trim()) return;
              if (okrModal?.mode === 'edit' && okrModal.item) {
                setOkrs((prev) => prev.map((x) => (x.id === okrModal.item!.id ? { ...x, ...okrForm } : x)));
                notify(`Updated OKR ${okrForm.code}.`);
              } else {
                setOkrs((prev) => [{ id: `okr-${Date.now()}`, ...okrForm }, ...prev]);
                notify(`Created OKR ${okrForm.code}.`);
              }
              setOkrModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="OKR Code" required><input className={INPUT_CLS} value={okrForm.code} onChange={(e) => setOkrForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Aligned BSC KPI"><input className={INPUT_CLS} value={okrForm.alignedKpi} onChange={(e) => setOkrForm((f) => ({ ...f, alignedKpi: e.target.value }))} /></FormField>
            </div>
            <FormField label="Objective" required><input className={INPUT_CLS} value={okrForm.objective} onChange={(e) => setOkrForm((f) => ({ ...f, objective: e.target.value }))} required /></FormField>
            <FormField label="Measurable Key Result" required><input className={INPUT_CLS} value={okrForm.keyResult} onChange={(e) => setOkrForm((f) => ({ ...f, keyResult: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Owner"><input className={INPUT_CLS} value={okrForm.owner} onChange={(e) => setOkrForm((f) => ({ ...f, owner: e.target.value }))} /></FormField>
              <FormField label="Progress %"><input type="number" min={0} max={100} className={INPUT_CLS} value={okrForm.progressPct} onChange={(e) => setOkrForm((f) => ({ ...f, progressPct: Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setOkrModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save OKR</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  // ==================== 3. DIFFERENTIATED PEOPLE & GROWTH WORKSPACES ====================
  if (viewId === 'people-competency') {
    return (
      <div>
        <ModuleHeader
          title="360° Competency Reviews"
          subtitle="Multi-rater behavioral competency assessments weighted into the dual-track appraisal formula (70% KPI + 30% Competency)."
          actions={<CrudToolbar createLabel="New 360° Review" onCreate={() => setCompRevModal(true)} />}
        />
        <KpiMetricStrip
          items={[
            { label: 'Active 360° Reviews', value: competencies.length, note: 'Self + Manager + Peer ratings', tone: 'teal' },
            { label: 'Completed Cycles', value: competencies.filter((c) => c.status === 'COMPLETED').length, note: 'Ready for composite rollup', tone: 'emerald' },
            { label: 'Mean Composite', value: `${(competencies.reduce((s, c) => s + c.compositeScore, 0) / Math.max(1, competencies.length)).toFixed(1)}%`, note: 'Normalized behavioral score', tone: 'emerald' },
            { label: 'Pending Sign-offs', value: competencies.filter((c) => c.status !== 'COMPLETED').length, note: 'Manager moderation queue', tone: 'amber' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Multi-Rater Competency Ledger">
          <DataTable
            rows={competencies}
            exportFilename="EPMS_360_Competency_Reviews"
            columns={[
              { key: 'employeeName', label: 'Employee' },
              { key: 'unit', label: 'Unit' },
              { key: 'competency', label: 'Competency Domain' },
              { key: 'selfRating', label: 'Self', align: 'right' },
              { key: 'managerRating', label: 'Manager', align: 'right' },
              { key: 'peerRating', label: 'Peer 360', align: 'right' },
              { key: 'compositeScore', label: 'Composite', align: 'right', render: (c) => <ScoreValue value={c.compositeScore} /> },
              { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
            ]}
          />
        </Panel>
        <ModalDialog open={compRevModal} title="Record 360° Competency Evaluation" onClose={() => setCompRevModal(false)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!compRevForm.employeeName.trim()) return;
              const avg = (compRevForm.selfRating * 0.2 + compRevForm.managerRating * 0.5 + compRevForm.peerRating * 0.3) * 20;
              setCompetencies((prev) => [
                {
                  id: `cmp-${Date.now()}`,
                  ...compRevForm,
                  compositeScore: Number(avg.toFixed(1)),
                  status: 'COMPLETED',
                },
                ...prev,
              ]);
              setCompRevModal(false);
              notify(`Saved 360° competency score for ${compRevForm.employeeName}.`);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Employee Name" required><input className={INPUT_CLS} value={compRevForm.employeeName} onChange={(e) => setCompRevForm((f) => ({ ...f, employeeName: e.target.value }))} required /></FormField>
              <FormField label="Competency Domain"><input className={INPUT_CLS} value={compRevForm.competency} onChange={(e) => setCompRevForm((f) => ({ ...f, competency: e.target.value }))} /></FormField>
            </div>
            <div className="grid grid-cols-3 gap-3">
              <FormField label="Self (1-5)"><input type="number" step="0.1" min={1} max={5} className={INPUT_CLS} value={compRevForm.selfRating} onChange={(e) => setCompRevForm((f) => ({ ...f, selfRating: Number(e.target.value) }))} /></FormField>
              <FormField label="Manager (1-5)"><input type="number" step="0.1" min={1} max={5} className={INPUT_CLS} value={compRevForm.managerRating} onChange={(e) => setCompRevForm((f) => ({ ...f, managerRating: Number(e.target.value) }))} /></FormField>
              <FormField label="Peer (1-5)"><input type="number" step="0.1" min={1} max={5} className={INPUT_CLS} value={compRevForm.peerRating} onChange={(e) => setCompRevForm((f) => ({ ...f, peerRating: Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setCompRevModal(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Submit 360° Score</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId === 'people-calibration') {
    return (
      <div>
        <ModuleHeader
          title="Executive Calibration Board"
          subtitle="Moderate enterprise rating distributions against forced-curve policy quotas prior to final compensation mapping."
          actions={
            <PrimaryButton
              onClick={() => {
                setCalibrationBands((prev) => prev.map((b) => ({ ...b, status: 'APPROVED' })));
                notify('Locked and approved calibrated distribution pools across all bands.');
              }}
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>Approve Calibration Curve</span>
            </PrimaryButton>
          }
        />
        <KpiMetricStrip
          items={[
            { label: 'Calibrated Headcount', value: calibrationBands.reduce((s, b) => s + b.headcount, 0).toLocaleString(), note: 'Eligible staff in pool', tone: 'teal' },
            { label: 'Exceeds Quota Alignment', value: '16% vs 15%', note: 'Within +/- 2% tolerance', tone: 'emerald' },
            { label: 'Strong + Meets Pool', value: '75%', note: 'Core enterprise backbone', tone: 'emerald' },
            { label: 'Pending Band Approvals', value: calibrationBands.filter((b) => b.status === 'PENDING').length, note: 'Awaiting regional sign-off', tone: 'amber' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Rating Distribution Curve Moderation">
          <DataTable
            rows={calibrationBands}
            exportFilename="Calibration_Curve_Distribution"
            columns={[
              { key: 'band', label: 'Rating Band' },
              { key: 'targetQuotaPct', label: 'Target %', align: 'right', render: (b) => `${b.targetQuotaPct}%` },
              { key: 'preCalibrationPct', label: 'Pre-Cal %', align: 'right', render: (b) => `${b.preCalibrationPct}%` },
              { key: 'calibratedPct', label: 'Calibrated %', align: 'right', render: (b) => <ScoreValue value={b.calibratedPct} /> },
              { key: 'headcount', label: 'Staff', align: 'right' },
              { key: 'varianceNote', label: 'Moderation Rationale' },
              { key: 'status', label: 'Status', render: (b) => <StatusText status={b.status} /> },
            ]}
          />
        </Panel>
      </div>
    );
  }

  if (viewId === 'growth-checkins' || viewId === 'growth-feedback' || viewId === 'growth-recognition') {
    const kindMap: Record<string, EngagementEventRecord['kind']> = {
      'growth-checkins': 'CHECK_IN',
      'growth-feedback': 'FEEDBACK',
      'growth-recognition': 'RECOGNITION',
    };
    const activeKind = kindMap[viewId];
    const filteredEvents = engagements.filter((ev) => ev.kind === activeKind);
    const labelMap: Record<string, { title: string; sub: string; btn: string }> = {
      'growth-checkins': { title: 'Continuous 1:1 Check-ins', sub: 'Structured coaching cadences, blocker resolution notes, and monthly supervisor check-ins.', btn: 'Log Check-in' },
      'growth-feedback': { title: 'Continuous Feedback Stream', sub: 'Real-time upward, peer-to-peer, and cross-directorate performance observations.', btn: 'Share Feedback' },
      'growth-recognition': { title: 'Peer & Leadership Recognition', sub: 'Merit spotlights, cold-chain excellence citations, and DG recognition awards.', btn: 'Send Recognition' },
    };
    const meta = labelMap[viewId];
    return (
      <div>
        <ModuleHeader
          title={meta.title}
          subtitle={meta.sub}
          actions={<CrudToolbar createLabel={meta.btn} onCreate={() => setEngModal(true)} />}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title={meta.title}>
          <DataTable
            rows={filteredEvents}
            exportFilename={`EPMS_${activeKind}`}
            columns={[
              { key: 'tag', label: 'Category' },
              { key: 'subject', label: 'Topic / Citation' },
              { key: 'participant', label: 'Recipient' },
              { key: 'author', label: 'Recorded By' },
              { key: 'date', label: 'Date' },
              { key: 'status', label: 'Status', render: (e) => <StatusText status={e.status} /> },
            ]}
          />
        </Panel>
        <ModalDialog open={engModal} title={meta.btn} onClose={() => setEngModal(false)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!engForm.subject.trim() || !engForm.participant.trim()) return;
              setEngagements((prev) => [
                {
                  id: `eng-${Date.now()}`,
                  kind: activeKind,
                  ...engForm,
                  date: '2025-12-16',
                  status: 'ACTIVE',
                },
                ...prev,
              ]);
              setEngModal(false);
              notify(`Added ${meta.btn.toLowerCase()} record for ${engForm.participant}.`);
            }}
            className="space-y-4"
          >
            <FormField label="Recipient Employee" required><input className={INPUT_CLS} value={engForm.participant} onChange={(e) => setEngForm((f) => ({ ...f, participant: e.target.value }))} required /></FormField>
            <FormField label="Summary / Notes" required><textarea rows={2} className={INPUT_CLS} value={engForm.subject} onChange={(e) => setEngForm((f) => ({ ...f, subject: e.target.value }))} required /></FormField>
            <FormField label="Tag"><input className={INPUT_CLS} value={engForm.tag} onChange={(e) => setEngForm((f) => ({ ...f, tag: e.target.value }))} /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setEngModal(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Entry</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId === 'growth-development' || viewId === 'growth-surveys' || viewId === 'growth-probation') {
    const catMap: Record<string, GrowthProgramRecord['category']> = {
      'growth-development': 'IDP',
      'growth-surveys': 'SURVEY',
      'growth-probation': 'PROBATION',
    };
    const activeCat = catMap[viewId];
    const items = growthPrograms.filter((g) => g.category === activeCat);
    const metaMap: Record<string, { title: string; sub: string; btn: string }> = {
      'growth-development': { title: 'Development & Learning Plans (IDP)', sub: 'Track WHO GDP certifications, technical training pathways, and skill gap closure.', btn: 'New IDP Track' },
      'growth-surveys': { title: 'Workforce Engagement Surveys', sub: 'Anonymous pulse waves, HCMIS field usability scores, and organizational climate eNPS.', btn: 'Launch Survey' },
      'growth-probation': { title: 'Probation Milestone Reviews', sub: 'Structured 30/60/90-day onboarding gate confirmations for newly appointed staff.', btn: 'New Probation Gate' },
    };
    const meta = metaMap[viewId];
    return (
      <div>
        <ModuleHeader
          title={meta.title}
          subtitle={meta.sub}
          actions={<CrudToolbar createLabel={meta.btn} onCreate={() => setGpModal(true)} />}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title={meta.title}>
          <DataTable
            rows={items}
            exportFilename={`EPMS_${activeCat}`}
            columns={[
              { key: 'title', label: 'Program / Milestone' },
              { key: 'ownerOrUnit', label: 'Participant / Cohort' },
              { key: 'metricLabel', label: 'Progress / Score' },
              { key: 'progressPct', label: 'Completion', align: 'right', render: (g) => <ScoreValue value={g.progressPct} /> },
              { key: 'targetDate', label: 'Target Date' },
              { key: 'status', label: 'Status', render: (g) => <StatusText status={g.status} /> },
            ]}
          />
        </Panel>
        <ModalDialog open={gpModal} title={meta.btn} onClose={() => setGpModal(false)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!gpForm.title.trim()) return;
              setGrowthPrograms((prev) => [
                {
                  id: `gp-${Date.now()}`,
                  category: activeCat,
                  ...gpForm,
                  progressPct: 25,
                  status: 'ON_TRACK',
                },
                ...prev,
              ]);
              setGpModal(false);
              notify(`Added ${gpForm.title}.`);
            }}
            className="space-y-4"
          >
            <FormField label="Title" required><input className={INPUT_CLS} value={gpForm.title} onChange={(e) => setGpForm((f) => ({ ...f, title: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Participant / Unit" required><input className={INPUT_CLS} value={gpForm.ownerOrUnit} onChange={(e) => setGpForm((f) => ({ ...f, ownerOrUnit: e.target.value }))} required /></FormField>
              <FormField label="Target Date"><input type="date" className={INPUT_CLS} value={gpForm.targetDate} onChange={(e) => setGpForm((f) => ({ ...f, targetDate: e.target.value }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setGpModal(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId.startsWith('people-') || viewId.startsWith('growth-')) {
    const nineBoxCells = [
      { label: 'High Potential Leader', tone: 'bg-teal-50 dark:bg-teal-950/35 border-teal-200 dark:border-teal-800' },
      { label: 'Emerging Potential', tone: 'bg-emerald-50 dark:bg-emerald-950/35 border-emerald-200 dark:border-emerald-800' },
      { label: 'Top Talent / Star', tone: 'bg-emerald-100 dark:bg-emerald-900/45 border-emerald-300 dark:border-emerald-700' },
      { label: 'Targeted Coaching', tone: 'bg-amber-50 dark:bg-amber-950/35 border-amber-200 dark:border-amber-800' },
      { label: 'Core Backbone', tone: 'bg-slate-50 dark:bg-slate-800/50 border-slate-200 dark:border-slate-700' },
      { label: 'High Performer', tone: 'bg-teal-50 dark:bg-teal-950/35 border-teal-200 dark:border-teal-800' },
    ];

    const titleMap: Record<string, string> = {
      'growth-ninebox': '9-Box Performance × Potential Matrix',
      'growth-succession': 'Leadership Succession Bench',
      'growth-analytics': 'People & Fairness Analytics',
    };

    return (
      <div>
        <ModuleHeader
          title={titleMap[viewId] ?? 'Talent & Succession Matrix'}
          subtitle="Assess performance × potential placement, manage critical-role succession readiness, and audit leadership bench coverage."
          actions={
            <CrudToolbar
              createLabel="Add Talent Review"
              onCreate={() => {
                setTalentForm({
                  employeeCode: `EPSS-0${2200 + talentRows.length}`,
                  name: '',
                  roleTitle: 'Regional Logistics Lead',
                  unit: 'Addis Ababa Central Hub',
                  performanceScore: 4.2,
                  potentialScore: 4.1,
                  boxLabel: 'High Performer',
                  readiness: 'READY_NOW',
                });
                setTalentModal({ mode: 'create' });
              }}
              extraActions={
                selectedBox && (
                  <SecondaryButton onClick={() => setSelectedBox(null)}>
                    Clear Filter ({selectedBox})
                  </SecondaryButton>
                )
              }
            />
          }
        />

        <KpiMetricStrip
          items={[
            { label: 'Assessed Leaders', value: talentRows.length, note: 'Calibrated for FY 2025/26', tone: 'teal' },
            { label: 'Ready Now Successors', value: talentRows.filter((t) => t.readiness === 'READY_NOW').length, note: 'Directorate succession coverage', tone: 'emerald' },
            { label: 'Mean Competency Rating', value: `${(talentRows.reduce((s, t) => s + t.performanceScore, 0) / Math.max(1, talentRows.length)).toFixed(1)} / 5`, note: '360° multi-rater average', tone: 'emerald' },
            { label: 'Emerging / Coaching', value: talentRows.filter((t) => t.readiness === 'EMERGING').length, note: '60-day check-in cadence', tone: 'amber' },
          ]}
        />

        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <Panel
            title="9-Box Talent Placement Grid"
            subtitle="Click any talent tier to filter calibrated personnel"
            className="lg:col-span-5"
          >
            <div className="grid grid-cols-2 sm:grid-cols-3 gap-2.5">
              {nineBoxCells.map((cell) => {
                const count = talentRows.filter((t) => t.boxLabel === cell.label).length;
                const active = selectedBox === cell.label;
                return (
                  <button
                    key={cell.label}
                    type="button"
                    onClick={() => setSelectedBox(active ? null : cell.label)}
                    className={`p-3 rounded-lg border text-left transition-all cursor-pointer ${cell.tone} ${
                      active ? 'ring-2 ring-[#16a34a] dark:ring-emerald-400' : ''
                    }`}
                  >
                    <div className="text-[11px] font-semibold text-slate-800 dark:text-slate-100 leading-snug">
                      {cell.label}
                    </div>
                    <div className="text-lg font-bold font-mono text-slate-900 dark:text-slate-100 mt-1 tabular-nums">
                      {count}
                    </div>
                  </button>
                );
              })}
            </div>
          </Panel>

          <Panel title="Calibrated Talent Roster" className="lg:col-span-7">
            <DataTable
              rows={filteredNineBox}
              exportFilename="Talent_NineBox_Roster"
              columns={[
                { key: 'employeeCode', label: 'Code' },
                { key: 'name', label: 'Employee' },
                { key: 'unit', label: 'Unit' },
                { key: 'performanceScore', label: 'Perf', align: 'right' },
                { key: 'potentialScore', label: 'Potential', align: 'right' },
                { key: 'boxLabel', label: 'Placement' },
                { key: 'readiness', label: 'Readiness', render: (t) => <StatusText status={t.readiness} /> },
                {
                  key: 'id',
                  label: 'Actions',
                  render: (t) => (
                    <RowActions
                      onEdit={() => {
                        setTalentForm({ ...t });
                        setTalentModal({ mode: 'edit', item: t });
                      }}
                      onDelete={() =>
                        setConfirmDelete({
                          title: `Remove Talent Assessment`,
                          message: `Delete assessment record for ${t.name}?`,
                          onConfirm: () => {
                            setTalentRows((prev) => prev.filter((x) => x.id !== t.id));
                            setConfirmDelete(null);
                            notify(`Removed talent record for ${t.name}.`);
                          },
                        })
                      }
                    />
                  ),
                },
              ]}
            />
          </Panel>
        </div>

        <ModalDialog open={!!talentModal} title={talentModal?.mode === 'edit' ? 'Edit Calibration Rating' : 'Add Talent Calibration'} onClose={() => setTalentModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!talentForm.name.trim()) return;
              if (talentModal?.mode === 'edit' && talentModal.item) {
                setTalentRows((prev) => prev.map((x) => (x.id === talentModal.item!.id ? { ...x, ...talentForm } : x)));
                notify(`Updated calibration rating for ${talentForm.name}.`);
              } else {
                setTalentRows((prev) => [{ id: `nb-${Date.now()}`, ...talentForm }, ...prev]);
                notify(`Added talent review for ${talentForm.name}.`);
              }
              setTalentModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Employee Name" required><input className={INPUT_CLS} value={talentForm.name} onChange={(e) => setTalentForm((f) => ({ ...f, name: e.target.value }))} required /></FormField>
              <FormField label="Unit"><input className={INPUT_CLS} value={talentForm.unit} onChange={(e) => setTalentForm((f) => ({ ...f, unit: e.target.value }))} /></FormField>
            </div>
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <FormField label="Perf (1-5)"><input type="number" step="0.1" min={1} max={5} className={INPUT_CLS} value={talentForm.performanceScore} onChange={(e) => setTalentForm((f) => ({ ...f, performanceScore: Number(e.target.value) }))} /></FormField>
              <FormField label="Potential (1-5)"><input type="number" step="0.1" min={1} max={5} className={INPUT_CLS} value={talentForm.potentialScore} onChange={(e) => setTalentForm((f) => ({ ...f, potentialScore: Number(e.target.value) }))} /></FormField>
              <FormField label="9-Box Tier">
                <select className={INPUT_CLS} value={talentForm.boxLabel} onChange={(e) => setTalentForm((f) => ({ ...f, boxLabel: e.target.value }))}>
                  {nineBoxCells.map((c) => <option key={c.label} value={c.label}>{c.label}</option>)}
                </select>
              </FormField>
              <FormField label="Readiness">
                <select className={INPUT_CLS} value={talentForm.readiness} onChange={(e) => setTalentForm((f) => ({ ...f, readiness: e.target.value as TalentNineBoxRecord['readiness'] }))}>
                  <option value="READY_NOW">READY_NOW</option>
                  <option value="ONE_TO_TWO_YRS">ONE_TO_TWO_YRS</option>
                  <option value="EMERGING">EMERGING</option>
                </select>
              </FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setTalentModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Assessment</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  // ==================== 4. METRIC DICTIONARY & RISK GOVERNANCE ====================
  if (viewId === 'governance-metrics') {
    return (
      <div>
        <ModuleHeader
          title="Metric Data Dictionary & Forecast Scenarios"
          subtitle="Govern authoritative KPI calculation formulas, ERP source bindings, and baseline vs. scenario forecasts."
          actions={<CrudToolbar createLabel="Register Metric Definition" onCreate={() => setMdModal(true)} />}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Certified Metric Formulas & Scenario Forecasts">
          <DataTable
            rows={metricDict}
            exportFilename="EPMS_Metric_Dictionary"
            columns={[
              { key: 'code', label: 'KPI Code', width: '100px' },
              { key: 'metricName', label: 'Metric Definition' },
              { key: 'formula', label: 'Formula Expression', render: (m) => <span className="font-mono text-[11px]">{m.formula}</span> },
              { key: 'dataSource', label: 'Authoritative Source' },
              { key: 'baselineVal', label: 'Baseline', align: 'right' },
              { key: 'forecastVal', label: 'Forecast', align: 'right', render: (m) => <ScoreValue value={m.forecastVal} /> },
              { key: 'confidencePct', label: 'Confidence', align: 'right', render: (m) => `${m.confidencePct}%` },
              { key: 'status', label: 'State', render: (m) => <StatusText status={m.status} /> },
            ]}
          />
        </Panel>
        <ModalDialog open={mdModal} title="Add Certified Metric Definition" onClose={() => setMdModal(false)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!mdForm.code.trim() || !mdForm.metricName.trim()) return;
              setMetricDict((prev) => [{ id: `md-${Date.now()}`, ...mdForm, status: 'VERIFIED' }, ...prev]);
              setMdModal(false);
              notify(`Added metric formula ${mdForm.code}.`);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="KPI Code" required><input className={INPUT_CLS} value={mdForm.code} onChange={(e) => setMdForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Data Source"><input className={INPUT_CLS} value={mdForm.dataSource} onChange={(e) => setMdForm((f) => ({ ...f, dataSource: e.target.value }))} /></FormField>
            </div>
            <FormField label="Metric Name" required><input className={INPUT_CLS} value={mdForm.metricName} onChange={(e) => setMdForm((f) => ({ ...f, metricName: e.target.value }))} required /></FormField>
            <FormField label="Calculation Formula" required><input className={INPUT_CLS} value={mdForm.formula} onChange={(e) => setMdForm((f) => ({ ...f, formula: e.target.value }))} required /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setMdModal(false)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Definition</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId.startsWith('governance-')) {
    return (
      <div>
        <ModuleHeader
          title="Enterprise Risk Register & 5×5 Matrix"
          subtitle="Monitor strategic likelihood × impact exposure scores, mitigation plans, and forecasting assumptions."
          actions={
            <CrudToolbar
              createLabel="Register Strategic Risk"
              onCreate={() => {
                setRiskForm({
                  code: `RSK-0${risks.length + 1}`,
                  title: '',
                  perspective: 'Internal Supply Process',
                  ownerUnit: 'Procurement & Tender',
                  likelihood: 3,
                  impact: 4,
                  status: 'MITIGATING',
                  mitigationPlan: '',
                });
                setRiskCrudModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <Panel title="Interactive 5 × 5 Exposure Matrix" subtitle="Click any matrix coordinate to inspect risks" className="lg:col-span-5">
            <RiskMatrixGrid risks={risks} onSelectCell={(likelihood, impact, matched) => setRiskModal({ likelihood, impact, risks: matched })} />
          </Panel>

          <Panel title="Enterprise Strategic Risks" className="lg:col-span-7">
            <DataTable
              rows={risks}
              exportFilename="Enterprise_Risk_Register"
              columns={[
                { key: 'code', label: 'Code', width: '85px' },
                { key: 'title', label: 'Risk Description' },
                { key: 'ownerUnit', label: 'Owner Unit' },
                { key: 'exposureScore', label: 'Score', align: 'right' },
                { key: 'severity', label: 'Severity', render: (r) => <StatusText status={r.severity} /> },
                { key: 'status', label: 'State', render: (r) => <StatusText status={r.status} /> },
                {
                  key: 'id',
                  label: 'Actions',
                  render: (r) => (
                    <RowActions
                      onEdit={() => {
                        setRiskForm({
                          code: r.code,
                          title: r.title,
                          perspective: r.perspective,
                          ownerUnit: r.ownerUnit,
                          likelihood: r.likelihood,
                          impact: r.impact,
                          status: r.status,
                          mitigationPlan: r.mitigationPlan,
                        });
                        setRiskCrudModal({ mode: 'edit', item: r });
                      }}
                      onDelete={() =>
                        setConfirmDelete({
                          title: `Delete Risk ${r.code}`,
                          message: `Remove risk "${r.title}" from register?`,
                          onConfirm: () => {
                            setRisks((prev) => prev.filter((x) => x.id !== r.id));
                            setConfirmDelete(null);
                            notify(`Deleted risk ${r.code}.`);
                          },
                        })
                      }
                    />
                  ),
                },
              ]}
            />
          </Panel>
        </div>

        <ModalDialog open={!!riskModal} title={riskModal ? `Risk Matrix L${riskModal.likelihood} × I${riskModal.impact}` : ''} onClose={() => setRiskModal(null)}>
          {riskModal &&
            (riskModal.risks.length === 0 ? (
              <p className="text-xs text-slate-500">No risks registered in this cell.</p>
            ) : (
              <div className="space-y-3">
                {riskModal.risks.map((r) => (
                  <div key={r.id} className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 text-xs">
                    <div className="font-bold text-[#16a34a] dark:text-emerald-400">
                      {r.code} · {r.ownerUnit}
                    </div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100 mt-1">{r.title}</div>
                    <div className="text-slate-600 dark:text-slate-300 mt-1">{r.mitigationPlan}</div>
                  </div>
                ))}
              </div>
            ))}
        </ModalDialog>

        <ModalDialog open={!!riskCrudModal} title={riskCrudModal?.mode === 'edit' ? `Edit Risk ${riskCrudModal.item?.code}` : 'Register Strategic Risk'} onClose={() => setRiskCrudModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!riskForm.title.trim()) return;
              const exposure = riskForm.likelihood * riskForm.impact;
              const severity: StrategicRisk['severity'] =
                exposure >= 16 ? 'CRITICAL' : exposure >= 10 ? 'HIGH' : exposure >= 5 ? 'MODERATE' : 'LOW';
              if (riskCrudModal?.mode === 'edit' && riskCrudModal.item) {
                setRisks((prev) => prev.map((x) => (x.id === riskCrudModal.item!.id ? { ...x, ...riskForm, exposureScore: exposure, severity } : x)));
                notify(`Updated risk ${riskForm.code}.`);
              } else {
                setRisks((prev) => [{ id: `rsk-${Date.now()}`, ...riskForm, exposureScore: exposure, severity }, ...prev]);
                notify(`Registered risk ${riskForm.code}.`);
              }
              setRiskCrudModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Risk Code" required><input className={INPUT_CLS} value={riskForm.code} onChange={(e) => setRiskForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Owner Unit"><input className={INPUT_CLS} value={riskForm.ownerUnit} onChange={(e) => setRiskForm((f) => ({ ...f, ownerUnit: e.target.value }))} /></FormField>
            </div>
            <FormField label="Risk Title" required><input className={INPUT_CLS} value={riskForm.title} onChange={(e) => setRiskForm((f) => ({ ...f, title: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Likelihood (1-5)"><input type="number" min={1} max={5} className={INPUT_CLS} value={riskForm.likelihood} onChange={(e) => setRiskForm((f) => ({ ...f, likelihood: Number(e.target.value) as StrategicRisk['likelihood'] }))} /></FormField>
              <FormField label="Impact (1-5)"><input type="number" min={1} max={5} className={INPUT_CLS} value={riskForm.impact} onChange={(e) => setRiskForm((f) => ({ ...f, impact: Number(e.target.value) as StrategicRisk['impact'] }))} /></FormField>
              <FormField label="State">
                <select className={INPUT_CLS} value={riskForm.status} onChange={(e) => setRiskForm((f) => ({ ...f, status: e.target.value as StrategicRisk['status'] }))}>
                  <option value="OPEN">OPEN</option>
                  <option value="MITIGATING">MITIGATING</option>
                  <option value="MONITORED">MONITORED</option>
                  <option value="CLOSED">CLOSED</option>
                </select>
              </FormField>
            </div>
            <FormField label="Mitigation Plan"><textarea rows={2} className={INPUT_CLS} value={riskForm.mitigationPlan} onChange={(e) => setRiskForm((f) => ({ ...f, mitigationPlan: e.target.value }))} /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setRiskCrudModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Risk</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  // ==================== 5. ORGANISATION: EMPLOYEES / ASSIGNMENTS / POSITIONS / UNITS ====================
  if (viewId === 'org-employees') {
    return (
      <div>
        <ModuleHeader
          title="Enterprise Employee Directory"
          subtitle="Manage active personnel records, directorate placements, job grades, and scorecard reporting lines."
          actions={
            <CrudToolbar
              createLabel="New Employee"
              onCreate={() => {
                setEmpForm({
                  employeeCode: `EPSS-0${2250 + employees.length}`,
                  fullName: '',
                  email: '',
                  unitName: 'Addis Ababa Central Hub',
                  positionTitle: 'Supply Operations Analyst',
                  grade: 'P-07',
                  supervisorName: 'Tigist Hailu',
                });
                setEmpModal({ mode: 'create' });
              }}
            />
          }
        />
        <KpiMetricStrip
          items={[
            { label: 'Directory Records', value: employees.length, note: 'Synchronized with HRIS', tone: 'teal' },
            { label: 'Active Staff', value: employees.filter((e) => e.status === 'ACTIVE').length, note: 'Eligible for FY 2025/26 evaluation', tone: 'emerald' },
            { label: 'Deactivated', value: employees.filter((e) => e.status === 'INACTIVE').length, note: 'Soft-deactivated records', tone: 'amber' },
            { label: 'Mean Score', value: '86.4%', note: 'Dual-track employee mean', tone: 'emerald' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Personnel Master Register">
          <DataTable
            rows={employees}
            exportFilename="EPSS_Employees"
            columns={[
              { key: 'employeeCode', label: 'Code', width: '105px' },
              {
                key: 'fullName',
                label: 'Employee',
                render: (e) => (
                  <div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100">{e.fullName}</div>
                    <div className="text-[11px] text-slate-500">{e.email}</div>
                  </div>
                ),
              },
              { key: 'unitName', label: 'Org Unit' },
              { key: 'positionTitle', label: 'Position' },
              { key: 'grade', label: 'Grade' },
              { key: 'scorePct', label: 'Score', align: 'right', render: (e) => <ScoreValue value={e.scorePct} /> },
              { key: 'status', label: 'Status', render: (e) => <StatusText status={e.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (emp) => (
                  <RowActions
                    onEdit={() => {
                      setEmpForm({ ...emp });
                      setEmpModal({ mode: 'edit', item: emp });
                    }}
                    extra={
                      <button
                        type="button"
                        onClick={() => {
                          const next = emp.status === 'ACTIVE' ? 'INACTIVE' : 'ACTIVE';
                          setEmployees((prev) => prev.map((x) => (x.id === emp.id ? { ...x, status: next } : x)));
                          notify(`${next === 'ACTIVE' ? 'Restored' : 'Deactivated'} employee ${emp.fullName}.`);
                        }}
                        className="px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-amber-500 cursor-pointer whitespace-nowrap"
                      >
                        {emp.status === 'ACTIVE' ? 'Deactivate' : 'Restore'}
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!empModal} title={empModal?.mode === 'edit' ? `Edit Employee — ${empModal.item?.employeeCode}` : 'Onboard Employee'} onClose={() => setEmpModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!empForm.fullName.trim()) return;
              if (empModal?.mode === 'edit' && empModal.item) {
                setEmployees((prev) => prev.map((x) => (x.id === empModal.item!.id ? { ...x, ...empForm } : x)));
                notify(`Updated employee ${empForm.fullName}.`);
              } else {
                setEmployees((prev) => [{ id: `emp-${Date.now()}`, ...empForm, scorePct: 85, status: 'ACTIVE' }, ...prev]);
                notify(`Created employee ${empForm.fullName}.`);
              }
              setEmpModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Employee Code" required><input className={INPUT_CLS} value={empForm.employeeCode} onChange={(e) => setEmpForm((f) => ({ ...f, employeeCode: e.target.value }))} required /></FormField>
              <FormField label="Full Name" required><input className={INPUT_CLS} value={empForm.fullName} onChange={(e) => setEmpForm((f) => ({ ...f, fullName: e.target.value }))} required /></FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Corporate Email" required><input type="email" className={INPUT_CLS} value={empForm.email} onChange={(e) => setEmpForm((f) => ({ ...f, email: e.target.value }))} required /></FormField>
              <FormField label="Organizational Unit"><input className={INPUT_CLS} value={empForm.unitName} onChange={(e) => setEmpForm((f) => ({ ...f, unitName: e.target.value }))} /></FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Position Title"><input className={INPUT_CLS} value={empForm.positionTitle} onChange={(e) => setEmpForm((f) => ({ ...f, positionTitle: e.target.value }))} /></FormField>
              <FormField label="Grade"><input className={INPUT_CLS} value={empForm.grade} onChange={(e) => setEmpForm((f) => ({ ...f, grade: e.target.value }))} /></FormField>
              <FormField label="Supervisor"><input className={INPUT_CLS} value={empForm.supervisorName} onChange={(e) => setEmpForm((f) => ({ ...f, supervisorName: e.target.value }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setEmpModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Employee</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId === 'org-assignments') {
    return (
      <div>
        <ModuleHeader
          title="Supervisor & Scorecard Assignments"
          subtitle="Govern primary, acting, and scorecard-owner reporting lines with effective date allocations."
          actions={
            <CrudToolbar
              createLabel="New Assignment"
              onCreate={() => {
                setAsgForm({ employeeName: '', unitName: 'Addis Ababa Central Hub', roleType: 'PRIMARY', supervisorName: 'Yitamen Ayele', effectiveFrom: '2025-12-15', allocationPct: 100 });
                setAsgModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Active Reporting Lines">
          <DataTable
            rows={assignments}
            exportFilename="EPSS_Assignments"
            columns={[
              { key: 'employeeName', label: 'Employee' },
              { key: 'unitName', label: 'Assigned Unit' },
              { key: 'roleType', label: 'Assignment Type' },
              { key: 'supervisorName', label: 'Supervisor' },
              { key: 'allocationPct', label: 'Allocation %', align: 'right' },
              { key: 'effectiveFrom', label: 'Effective Date' },
              { key: 'status', label: 'Status', render: (a) => <StatusText status={a.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (a) => (
                  <RowActions
                    onEdit={() => {
                      setAsgForm({ ...a });
                      setAsgModal({ mode: 'edit', item: a });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Remove Assignment`,
                        message: `End ${a.roleType} assignment for ${a.employeeName} in ${a.unitName}?`,
                        onConfirm: () => {
                          setAssignments((prev) => prev.filter((x) => x.id !== a.id));
                          setConfirmDelete(null);
                          notify(`Removed assignment for ${a.employeeName}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!asgModal} title={asgModal?.mode === 'edit' ? 'Edit Reporting Assignment' : 'Create Reporting Assignment'} onClose={() => setAsgModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!asgForm.employeeName.trim()) return;
              if (asgModal?.mode === 'edit' && asgModal.item) {
                setAssignments((prev) => prev.map((x) => (x.id === asgModal.item!.id ? { ...x, ...asgForm } : x)));
                notify(`Updated assignment for ${asgForm.employeeName}.`);
              } else {
                setAssignments((prev) => [{ id: `asg-${Date.now()}`, ...asgForm, status: 'ACTIVE' }, ...prev]);
                notify(`Created assignment for ${asgForm.employeeName}.`);
              }
              setAsgModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Employee Name" required><input className={INPUT_CLS} value={asgForm.employeeName} onChange={(e) => setAsgForm((f) => ({ ...f, employeeName: e.target.value }))} required /></FormField>
              <FormField label="Unit Name"><input className={INPUT_CLS} value={asgForm.unitName} onChange={(e) => setAsgForm((f) => ({ ...f, unitName: e.target.value }))} /></FormField>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Role Type">
                <select className={INPUT_CLS} value={asgForm.roleType} onChange={(e) => setAsgForm((f) => ({ ...f, roleType: e.target.value as AssignmentRecord['roleType'] }))}>
                  <option value="PRIMARY">PRIMARY</option>
                  <option value="ACTING">ACTING</option>
                  <option value="SCORECARD_OWNER">SCORECARD_OWNER</option>
                </select>
              </FormField>
              <FormField label="Supervisor"><input className={INPUT_CLS} value={asgForm.supervisorName} onChange={(e) => setAsgForm((f) => ({ ...f, supervisorName: e.target.value }))} /></FormField>
              <FormField label="Allocation %"><input type="number" min={1} max={100} className={INPUT_CLS} value={asgForm.allocationPct} onChange={(e) => setAsgForm((f) => ({ ...f, allocationPct: Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setAsgModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Assignment</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'org-positions') {
    return (
      <div>
        <ModuleHeader
          title="Job Positions & Competency Families"
          subtitle="Standardize role classifications, grade bands, and dual-track KPI vs Competency weight splits (must sum to 100%)."
          actions={
            <CrudToolbar
              createLabel="New Job Position"
              onCreate={() => {
                setPosForm({ code: `POS-0${positions.length + 5}`, title: '', jobFamily: 'Supply Hub Operations', gradeBand: 'P-07', kpiWeightPct: 70, compWeightPct: 30, incumbents: 1 });
                setPosModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Positions & Dual-Track Weight Matrix">
          <DataTable
            rows={positions}
            exportFilename="EPSS_Job_Positions"
            columns={[
              { key: 'code', label: 'Code' },
              { key: 'title', label: 'Position Title' },
              { key: 'jobFamily', label: 'Job Family' },
              { key: 'gradeBand', label: 'Grade' },
              { key: 'kpiWeightPct', label: 'KPI %', align: 'right' },
              { key: 'compWeightPct', label: 'Comp %', align: 'right' },
              { key: 'incumbents', label: 'Staff', align: 'right' },
              { key: 'status', label: 'Status', render: (p) => <StatusText status={p.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (p) => (
                  <RowActions
                    onEdit={() => {
                      setPosForm({ ...p });
                      setPosModal({ mode: 'edit', item: p });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Position ${p.code}`,
                        message: `Delete job position "${p.title}"?`,
                        onConfirm: () => {
                          setPositions((prev) => prev.filter((x) => x.id !== p.id));
                          setConfirmDelete(null);
                          notify(`Deleted position ${p.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!posModal} title={posModal?.mode === 'edit' ? `Edit Position ${posModal.item?.code}` : 'Create Job Position'} onClose={() => setPosModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (Number(posForm.kpiWeightPct) + Number(posForm.compWeightPct) !== 100) {
                notify('KPI Weight % + Competency Weight % must equal exactly 100%.', 'error');
                return;
              }
              if (posModal?.mode === 'edit' && posModal.item) {
                setPositions((prev) => prev.map((x) => (x.id === posModal.item!.id ? { ...x, ...posForm } : x)));
                notify(`Updated position ${posForm.code}.`);
              } else {
                setPositions((prev) => [{ id: `pos-${Date.now()}`, ...posForm, status: 'ACTIVE' }, ...prev]);
                notify(`Created position ${posForm.code}.`);
              }
              setPosModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Code" required><input className={INPUT_CLS} value={posForm.code} onChange={(e) => setPosForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Position Title" required><input className={INPUT_CLS} value={posForm.title} onChange={(e) => setPosForm((f) => ({ ...f, title: e.target.value }))} required /></FormField>
            </div>
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <FormField label="Job Family"><input className={INPUT_CLS} value={posForm.jobFamily} onChange={(e) => setPosForm((f) => ({ ...f, jobFamily: e.target.value }))} /></FormField>
              <FormField label="Grade"><input className={INPUT_CLS} value={posForm.gradeBand} onChange={(e) => setPosForm((f) => ({ ...f, gradeBand: e.target.value }))} /></FormField>
              <FormField label="KPI Weight %"><input type="number" className={INPUT_CLS} value={posForm.kpiWeightPct} onChange={(e) => setPosForm((f) => ({ ...f, kpiWeightPct: Number(e.target.value), compWeightPct: 100 - Number(e.target.value) }))} /></FormField>
              <FormField label="Comp Weight %"><input type="number" className={INPUT_CLS} value={posForm.compWeightPct} onChange={(e) => setPosForm((f) => ({ ...f, compWeightPct: Number(e.target.value), kpiWeightPct: 100 - Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setPosModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Position</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId.startsWith('org-')) {
    return (
      <div>
        <ModuleHeader
          title="Enterprise Organizational Units"
          subtitle="Headquarters directorates and 19 regional pharmaceutical supply hubs with parent roll-up alignment."
          actions={
            <CrudToolbar
              createLabel="New Org Unit"
              onCreate={() => {
                setUnitForm({ code: '', name: '', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: '', headcount: 90 });
                setUnitModal({ mode: 'create' });
              }}
            />
          }
        />
        <KpiMetricStrip
          items={[
            { label: 'Total Units in View', value: orgUnits.length, note: 'HQ Directorates & Regional Hubs', tone: 'teal' },
            { label: 'Total Headcount', value: orgUnits.reduce((s, u) => s + u.headcount, 0).toLocaleString(), note: 'Active assigned personnel', tone: 'teal' },
            { label: 'Top Performing Unit', value: '93.4%', note: 'Addis Ababa Central Hub', tone: 'emerald' },
            { label: 'Active Governance Lines', value: '100%', note: 'Manager assignment coverage', tone: 'emerald' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Organizational Units & Scorecard Standings">
          <DataTable
            rows={orgUnits}
            exportFilename="EPSS_Org_Units"
            columns={[
              { key: 'code', label: 'Code' },
              { key: 'name', label: 'Organizational Unit' },
              { key: 'unitType', label: 'Tier' },
              { key: 'headName', label: 'Unit Head' },
              { key: 'headcount', label: 'Staff', align: 'right' },
              { key: 'scorePct', label: 'Score %', align: 'right', render: (u) => <ScoreValue value={u.scorePct} /> },
              { key: 'status', label: 'Status', render: (u) => <StatusText status={u.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (u) => (
                  <RowActions
                    onEdit={() => {
                      setUnitForm({ ...u });
                      setUnitModal({ mode: 'edit', item: u });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Unit ${u.code}`,
                        message: `Remove "${u.name}" from the active organizational tree?`,
                        onConfirm: () => {
                          setOrgUnits((prev) => prev.filter((x) => x.id !== u.id));
                          setConfirmDelete(null);
                          notify(`Deleted organizational unit ${u.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!unitModal} title={unitModal?.mode === 'edit' ? `Edit Unit ${unitModal.item?.code}` : 'Create Organizational Unit'} onClose={() => setUnitModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!unitForm.code.trim() || !unitForm.name.trim()) return;
              if (unitModal?.mode === 'edit' && unitModal.item) {
                setOrgUnits((prev) => prev.map((x) => (x.id === unitModal.item!.id ? { ...x, ...unitForm } : x)));
                notify(`Updated org unit ${unitForm.code}.`);
              } else {
                setOrgUnits((prev) => [{ id: `ou-${Date.now()}`, ...unitForm, scorePct: 85.0, status: 'ACTIVE' }, ...prev]);
                notify(`Created org unit ${unitForm.code}.`);
              }
              setUnitModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Unit Code" required><input className={INPUT_CLS} value={unitForm.code} onChange={(e) => setUnitForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Unit Tier">
                <select className={INPUT_CLS} value={unitForm.unitType} onChange={(e) => setUnitForm((f) => ({ ...f, unitType: e.target.value as OrgUnitRecord['unitType'] }))}>
                  <option value="HEADQUARTERS">HEADQUARTERS</option>
                  <option value="DIRECTORATE">DIRECTORATE</option>
                  <option value="REGIONAL_HUB">REGIONAL_HUB</option>
                </select>
              </FormField>
            </div>
            <FormField label="Unit Name" required><input className={INPUT_CLS} value={unitForm.name} onChange={(e) => setUnitForm((f) => ({ ...f, name: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Unit Head"><input className={INPUT_CLS} value={unitForm.headName} onChange={(e) => setUnitForm((f) => ({ ...f, headName: e.target.value }))} /></FormField>
              <FormField label="Headcount"><input type="number" className={INPUT_CLS} value={unitForm.headcount} onChange={(e) => setUnitForm((f) => ({ ...f, headcount: Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setUnitModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Unit</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  // ==================== 6. WORKFLOW, NOTIFICATIONS, REPORTS, AUDIT ====================
  if (viewId === 'workflow-notifications') {
    return (
      <div>
        <ModuleHeader
          title="Notifications Centre"
          subtitle="SLA deadline alerts, approval requests, risk escalations, and evidence verification notices."
          actions={
            <PrimaryButton
              onClick={() => {
                setNotifs((prev) => prev.map((n) => ({ ...n, unread: false })));
                notify('Marked all notifications as read.');
              }}
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>Mark All Read</span>
            </PrimaryButton>
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Notification Stream">
          <DataTable
            rows={notifs}
            columns={[
              { key: 'category', label: 'Category' },
              { key: 'title', label: 'Subject' },
              { key: 'body', label: 'Details' },
              { key: 'timestamp', label: 'Received' },
              { key: 'unread', label: 'State', render: (n) => <StatusText status={n.unread ? 'PENDING' : 'CLOSED'} /> },
            ]}
          />
        </Panel>
      </div>
    );
  }

  if (viewId === 'workflow-delegations') {
    return (
      <div>
        <ModuleHeader
          title="Executive Approval Delegations"
          subtitle="Configure time-bounded acting approval authority during official leave or regional field missions."
          actions={
            <CrudToolbar
              createLabel="New Delegation"
              onCreate={() => {
                setDelForm({ delegator: USER_PROFILE.fullName, delegatee: 'Meron Tsegaye', scope: 'Q2 Unit Actuals Approval', startDate: '2025-12-15', endDate: '2025-12-28' });
                setDelModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Delegated Authority Register">
          <DataTable
            rows={delegations}
            exportFilename="Approval_Delegations"
            columns={[
              { key: 'delegator', label: 'Delegator' },
              { key: 'delegatee', label: 'Acting Delegatee' },
              { key: 'scope', label: 'Approval Scope' },
              { key: 'startDate', label: 'Start Date' },
              { key: 'endDate', label: 'End Date' },
              { key: 'status', label: 'Status', render: (d) => <StatusText status={d.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (d) => (
                  <RowActions
                    onEdit={() => {
                      setDelForm({ ...d });
                      setDelModal({ mode: 'edit', item: d });
                    }}
                    extra={
                      d.status === 'ACTIVE' && (
                        <button
                          type="button"
                          onClick={() => {
                            setDelegations((prev) => prev.map((x) => (x.id === d.id ? { ...x, status: 'REVOKED' } : x)));
                            notify(`Revoked delegation to ${d.delegatee}.`, 'warning');
                          }}
                          className="px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 text-red-700 dark:text-red-400 cursor-pointer"
                        >
                          Revoke
                        </button>
                      )
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!delModal} title={delModal?.mode === 'edit' ? 'Edit Delegation' : 'Create Approval Delegation'} onClose={() => setDelModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!delForm.delegatee.trim()) return;
              if (delModal?.mode === 'edit' && delModal.item) {
                setDelegations((prev) => prev.map((x) => (x.id === delModal.item!.id ? { ...x, ...delForm } : x)));
                notify(`Updated delegation to ${delForm.delegatee}.`);
              } else {
                setDelegations((prev) => [{ id: `del-${Date.now()}`, ...delForm, status: 'ACTIVE' }, ...prev]);
                notify(`Granted delegation to ${delForm.delegatee}.`);
              }
              setDelModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Delegator"><input className={INPUT_CLS} value={delForm.delegator} onChange={(e) => setDelForm((f) => ({ ...f, delegator: e.target.value }))} /></FormField>
              <FormField label="Delegatee" required><input className={INPUT_CLS} value={delForm.delegatee} onChange={(e) => setDelForm((f) => ({ ...f, delegatee: e.target.value }))} required /></FormField>
            </div>
            <FormField label="Approval Scope" required><input className={INPUT_CLS} value={delForm.scope} onChange={(e) => setDelForm((f) => ({ ...f, scope: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Start Date"><input type="date" className={INPUT_CLS} value={delForm.startDate} onChange={(e) => setDelForm((f) => ({ ...f, startDate: e.target.value }))} /></FormField>
              <FormField label="End Date"><input type="date" className={INPUT_CLS} value={delForm.endDate} onChange={(e) => setDelForm((f) => ({ ...f, endDate: e.target.value }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setDelModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Delegation</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  if (viewId === 'reports-explorer') {
    return (
      <div>
        <ModuleHeader
          title="Analytics & Pivot Query Explorer"
          subtitle="Slice live EPMS KPI datasets and organizational scorecards with instant CSV extraction."
          actions={
            <div className="flex items-center gap-2">
              <select
                value={explorerSource}
                onChange={(e) => setExplorerSource(e.target.value as 'KPI_CATALOGUE' | 'ORG_UNITS')}
                className="px-2.5 py-1.5 text-xs bg-white dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
              >
                <option value="KPI_CATALOGUE">Dataset: Strategic KPI Catalogue</option>
                <option value="ORG_UNITS">Dataset: Regional Hubs &amp; Directorates</option>
              </select>
              <PrimaryButton
                onClick={() => {
                  const rows = explorerSource === 'KPI_CATALOGUE' ? KPI_CATALOGUE : ORG_UNITS;
                  exportRowsToCsv(rows as unknown as Record<string, unknown>[], `EPMS_Query_${explorerSource}`);
                  notify(`Exported ${rows.length} rows from ${explorerSource}.`);
                }}
              >
                <Download className="w-3.5 h-3.5" />
                <span>Export Query CSV</span>
              </PrimaryButton>
            </div>
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title={explorerSource === 'KPI_CATALOGUE' ? 'Multidimensional KPI Scorecard Slice' : 'Organizational Unit Performance Matrix'}>
          {explorerSource === 'KPI_CATALOGUE' ? (
            <DataTable
              rows={KPI_CATALOGUE}
              exportFilename="Analytics_Explorer_KPIs"
              columns={[
                { key: 'code', label: 'Code', width: '95px' },
                { key: 'perspective', label: 'Perspective' },
                { key: 'name', label: 'KPI Indicator' },
                { key: 'weightPct', label: 'Weight %', align: 'right' },
                { key: 'target', label: 'Target', align: 'right' },
                { key: 'actual', label: 'Actual', align: 'right' },
                { key: 'scorePct', label: 'Score %', align: 'right', render: (k) => <ScoreValue value={k.scorePct} /> },
                { key: 'status', label: 'Status', render: (k) => <StatusText status={k.status} /> },
              ]}
            />
          ) : (
            <DataTable
              rows={ORG_UNITS}
              exportFilename="Analytics_Explorer_Units"
              columns={[
                { key: 'code', label: 'Code', width: '100px' },
                { key: 'name', label: 'Organizational Unit' },
                { key: 'unitType', label: 'Tier' },
                { key: 'headName', label: 'Head' },
                { key: 'headcount', label: 'Staff', align: 'right' },
                { key: 'scorePct', label: 'Score %', align: 'right', render: (u) => <ScoreValue value={u.scorePct} /> },
                { key: 'status', label: 'State', render: (u) => <StatusText status={u.status} /> },
              ]}
            />
          )}
        </Panel>
      </div>
    );
  }

  if (viewId === 'reports-centre') {
    return (
      <div>
        <ModuleHeader
          title="Enterprise Reports Centre"
          subtitle="Manage governed report definitions, run parameterized scorecard packs, and export CSV/Excel datasets."
          actions={
            <CrudToolbar
              createLabel="New Report Definition"
              onCreate={() => {
                setRepForm({ code: `RPT-0${reports.length + 10}`, name: '', dataset: 'ScorecardSnapshots', format: 'XLSX', schedule: 'Monthly' });
                setRepModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Saved Report Definitions & Scheduled Packs">
          <DataTable
            rows={reports}
            exportFilename="Report_Definitions"
            columns={[
              { key: 'code', label: 'Code', width: '95px' },
              { key: 'name', label: 'Report Name' },
              { key: 'dataset', label: 'Dataset' },
              { key: 'format', label: 'Format' },
              { key: 'schedule', label: 'Cadence' },
              { key: 'lastGenerated', label: 'Last Run' },
              { key: 'status', label: 'Status', render: (r) => <StatusText status={r.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (r) => (
                  <RowActions
                    onEdit={() => {
                      setRepForm({ ...r });
                      setRepModal({ mode: 'edit', item: r });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Report ${r.code}`,
                        message: `Remove report definition "${r.name}"?`,
                        onConfirm: () => {
                          setReports((prev) => prev.filter((x) => x.id !== r.id));
                          setConfirmDelete(null);
                          notify(`Deleted report ${r.code}.`);
                        },
                      })
                    }
                    extra={
                      <button
                        type="button"
                        onClick={() => {
                          exportRowsToCsv(ORG_UNITS as unknown as Record<string, unknown>[], r.code);
                          notify(`Generated & downloaded ${r.code} (${r.format}).`);
                        }}
                        className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white cursor-pointer"
                      >
                        <Download className="w-3 h-3" />
                        <span>Run</span>
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!repModal} title={repModal?.mode === 'edit' ? `Edit ${repModal.item?.code}` : 'Create Report Definition'} onClose={() => setRepModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!repForm.name.trim()) return;
              if (repModal?.mode === 'edit' && repModal.item) {
                setReports((prev) => prev.map((x) => (x.id === repModal.item!.id ? { ...x, ...repForm } : x)));
                notify(`Updated report ${repForm.code}.`);
              } else {
                setReports((prev) => [{ id: `rpt-${Date.now()}`, ...repForm, lastGenerated: 'Just now', status: 'ACTIVE' }, ...prev]);
                notify(`Saved report ${repForm.code}.`);
              }
              setRepModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Report Code" required><input className={INPUT_CLS} value={repForm.code} onChange={(e) => setRepForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Output Format">
                <select className={INPUT_CLS} value={repForm.format} onChange={(e) => setRepForm((f) => ({ ...f, format: e.target.value as ReportDefRecord['format'] }))}>
                  <option value="PDF">PDF</option>
                  <option value="XLSX">XLSX</option>
                  <option value="CSV">CSV</option>
                </select>
              </FormField>
            </div>
            <FormField label="Report Title" required><input className={INPUT_CLS} value={repForm.name} onChange={(e) => setRepForm((f) => ({ ...f, name: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Target Dataset"><input className={INPUT_CLS} value={repForm.dataset} onChange={(e) => setRepForm((f) => ({ ...f, dataset: e.target.value }))} /></FormField>
              <FormField label="Schedule"><input className={INPUT_CLS} value={repForm.schedule} onChange={(e) => setRepForm((f) => ({ ...f, schedule: e.target.value }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setRepModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Report</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'audit-trail') {
    return (
      <div>
        <ModuleHeader
          title="Cryptographic Score Audit Trail"
          subtitle="Tamper-evident SHA-256 ledger tracking every score computation, period freeze, and restatement."
          actions={
            <PrimaryButton onClick={() => notify('Verified 1,482 SHA-256 ledger hashes with zero tamper variance.')}>
              <ShieldCheck className="w-3.5 h-3.5" />
              <span>Verify Ledger Integrity</span>
            </PrimaryButton>
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Score Ledger">
          <DataTable
            rows={AUDIT_TRAIL_ENTRIES}
            exportFilename="EPMS_Score_Audit_Trail"
            columns={[
              { key: 'seq', label: 'Seq #', align: 'right' },
              { key: 'entityType', label: 'Entity' },
              { key: 'entityRef', label: 'Reference' },
              { key: 'eventType', label: 'Event', render: (a) => <StatusText status={a.eventType} /> },
              { key: 'scoreDelta', label: 'Delta', align: 'right' },
              { key: 'actor', label: 'Actor' },
              { key: 'sha256', label: 'SHA-256' },
            ]}
          />
        </Panel>
      </div>
    );
  }

  if (viewId === 'workflow-inbox') {
    return (
      <div>
        <ModuleHeader
          title="Workflow Approvals Inbox"
          subtitle="Review, approve, or return pending unit scorecards, cascading weights, and score restatements."
        />
        <KpiMetricStrip
          items={[
            { label: 'Pending Decisions', value: approvals.filter((a) => a.status === 'PENDING').length, note: 'Requiring executive sign-off', tone: 'amber' },
            { label: 'Approved This Cycle', value: approvals.filter((a) => a.status === 'APPROVED').length, note: 'Advanced to snapshot seal', tone: 'emerald' },
            { label: 'Returned Items', value: approvals.filter((a) => a.status === 'RETURNED').length, note: 'Sent back to submitter', tone: 'red' },
            { label: 'Active Approver', value: USER_PROFILE.initials, note: USER_PROFILE.email, tone: 'teal' },
          ]}
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Workflow Action Queue">
          <DataTable
            rows={approvals}
            exportFilename="Workflow_Approvals_Inbox"
            columns={[
              { key: 'requestCode', label: 'Ref' },
              { key: 'entityType', label: 'Type' },
              { key: 'subject', label: 'Request Summary' },
              { key: 'requester', label: 'Requester' },
              { key: 'slaHoursLeft', label: 'SLA Left', align: 'right', render: (a) => `${a.slaHoursLeft}h` },
              { key: 'status', label: 'Status', render: (a) => <StatusText status={a.status} /> },
              {
                key: 'id',
                label: 'Decision',
                render: (a) => (
                  <div className="flex items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() => {
                        setApprovals((prev) => prev.map((x) => (x.id === a.id ? { ...x, status: 'APPROVED' } : x)));
                        notify(`Approved workflow item ${a.requestCode}.`);
                      }}
                      className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer"
                    >
                      <Check className="w-3 h-3" />
                      <span>Approve</span>
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        setApprovals((prev) => prev.map((x) => (x.id === a.id ? { ...x, status: 'RETURNED' } : x)));
                        notify(`Returned workflow item ${a.requestCode}.`, 'warning');
                      }}
                      className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded border border-slate-200 dark:border-slate-700 text-red-700 dark:text-red-400 hover:border-red-600 cursor-pointer"
                    >
                      <RotateCcw className="w-3 h-3" />
                      <span>Return</span>
                    </button>
                  </div>
                ),
              },
            ]}
          />
        </Panel>
      </div>
    );
  }

  // ==================== 7. ADMINISTRATION MODULES ====================
  if (viewId === 'admin-integrations') {
    return (
      <div>
        <ModuleHeader
          title="Enterprise Integrations & IFMIS Connectors"
          subtitle="Manage OIDC, HCMIS ERP telemetry, cold-chain IoT gateways, and IFMIS payroll sync connectors."
          actions={
            <CrudToolbar
              createLabel="New Connector"
              onCreate={() => {
                setConForm({ code: `CON-${connectors.length + 10}`, name: '', protocol: 'REST_OAUTH2', cadence: 'Every 30 mins' });
                setConModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Registered System Connectors">
          <DataTable
            rows={connectors}
            exportFilename="System_Connectors"
            columns={[
              { key: 'code', label: 'Code' },
              { key: 'name', label: 'Connector' },
              { key: 'protocol', label: 'Protocol' },
              { key: 'cadence', label: 'Cadence' },
              { key: 'lastSync', label: 'Last Sync' },
              { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (c) => (
                  <RowActions
                    onEdit={() => {
                      setConForm({ ...c });
                      setConModal({ mode: 'edit', item: c });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Connector ${c.code}`,
                        message: `Disconnect "${c.name}"?`,
                        onConfirm: () => {
                          setConnectors((prev) => prev.filter((x) => x.id !== c.id));
                          setConfirmDelete(null);
                          notify(`Deleted connector ${c.code}.`);
                        },
                      })
                    }
                    extra={
                      <button
                        type="button"
                        onClick={() => {
                          setConnectors((prev) =>
                            prev.map((x) => (x.id === c.id ? { ...x, lastSync: 'Just now', status: 'HEALTHY' } : x))
                          );
                          notify(`Triggered sync for ${c.code} — Healthy.`);
                        }}
                        className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] cursor-pointer"
                      >
                        <RefreshCw className="w-3 h-3" />
                        <span>Sync</span>
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!conModal} title={conModal?.mode === 'edit' ? `Edit ${conModal.item?.code}` : 'Register Integration Connector'} onClose={() => setConModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!conForm.name.trim()) return;
              if (conModal?.mode === 'edit' && conModal.item) {
                setConnectors((prev) => prev.map((x) => (x.id === conModal.item!.id ? { ...x, ...conForm } : x)));
                notify(`Updated connector ${conForm.code}.`);
              } else {
                setConnectors((prev) => [{ id: `int-${Date.now()}`, ...conForm, lastSync: 'Pending', status: 'ACTIVE' }, ...prev]);
                notify(`Registered connector ${conForm.code}.`);
              }
              setConModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Connector Code" required><input className={INPUT_CLS} value={conForm.code} onChange={(e) => setConForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Protocol">
                <select className={INPUT_CLS} value={conForm.protocol} onChange={(e) => setConForm((f) => ({ ...f, protocol: e.target.value as IntegrationConnectorRecord['protocol'] }))}>
                  <option value="REST_OAUTH2">REST_OAUTH2</option>
                  <option value="SFTP_CSV">SFTP_CSV</option>
                  <option value="OIDC_SCIM">OIDC_SCIM</option>
                </select>
              </FormField>
            </div>
            <FormField label="Connector Name" required><input className={INPUT_CLS} value={conForm.name} onChange={(e) => setConForm((f) => ({ ...f, name: e.target.value }))} required /></FormField>
            <FormField label="Sync Cadence"><input className={INPUT_CLS} value={conForm.cadence} onChange={(e) => setConForm((f) => ({ ...f, cadence: e.target.value }))} /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setConModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Connector</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'admin-jobs') {
    return (
      <div>
        <ModuleHeader
          title="Background Workers & Scheduled Jobs"
          subtitle="Monitor Quartz aggregation schedules, trigger manual runs, and inspect job execution latency."
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Quartz Worker Queue">
          <DataTable
            rows={jobs}
            exportFilename="Background_Jobs"
            columns={[
              { key: 'code', label: 'Job Code' },
              { key: 'name', label: 'Worker Name' },
              { key: 'cron', label: 'CRON' },
              { key: 'lastRun', label: 'Last Run' },
              { key: 'durationSec', label: 'Duration (s)', align: 'right' },
              { key: 'status', label: 'Status', render: (j) => <StatusText status={j.status} /> },
              {
                key: 'id',
                label: 'Trigger',
                render: (j) => (
                  <button
                    type="button"
                    onClick={() => {
                      setJobs((prev) => prev.map((x) => (x.id === j.id ? { ...x, lastRun: 'Just now', status: 'SUCCEEDED' } : x)));
                      notify(`Executed background job ${j.code} successfully.`);
                    }}
                    className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white cursor-pointer"
                  >
                    <Play className="w-3 h-3" />
                    <span>Run Now</span>
                  </button>
                ),
              },
            ]}
          />
        </Panel>
      </div>
    );
  }

  if (viewId === 'admin-workflows') {
    return (
      <div>
        <ModuleHeader
          title="Workflow Routing Definitions"
          subtitle="Configure multi-stage approval chains and SLA escalation deadlines across EPMS entities."
          actions={
            <CrudToolbar
              createLabel="New Workflow"
              onCreate={() => {
                setWfForm({ code: `WFD-${wfDefs.length + 10}`, name: '', entityType: 'KpiActual', stages: 'Submitter → Manager → Director', slaHours: 36 });
                setWfModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Configured Approval Pipelines">
          <DataTable
            rows={wfDefs}
            exportFilename="Workflow_Definitions"
            columns={[
              { key: 'code', label: 'Code' },
              { key: 'name', label: 'Workflow Name' },
              { key: 'entityType', label: 'Entity' },
              { key: 'stages', label: 'Approval Stages' },
              { key: 'slaHours', label: 'SLA (h)', align: 'right' },
              { key: 'status', label: 'Status', render: (w) => <StatusText status={w.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (w) => (
                  <RowActions
                    onEdit={() => {
                      setWfForm({ ...w });
                      setWfModal({ mode: 'edit', item: w });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Workflow ${w.code}`,
                        message: `Deactivate and remove workflow "${w.name}"?`,
                        onConfirm: () => {
                          setWfDefs((prev) => prev.filter((x) => x.id !== w.id));
                          setConfirmDelete(null);
                          notify(`Deleted workflow ${w.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!wfModal} title={wfModal?.mode === 'edit' ? `Edit ${wfModal.item?.code}` : 'Create Workflow Definition'} onClose={() => setWfModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!wfForm.name.trim()) return;
              if (wfModal?.mode === 'edit' && wfModal.item) {
                setWfDefs((prev) => prev.map((x) => (x.id === wfModal.item!.id ? { ...x, ...wfForm } : x)));
                notify(`Updated workflow ${wfForm.code}.`);
              } else {
                setWfDefs((prev) => [{ id: `wf-${Date.now()}`, ...wfForm, status: 'ACTIVE' }, ...prev]);
                notify(`Created workflow ${wfForm.code}.`);
              }
              setWfModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <FormField label="Code" required><input className={INPUT_CLS} value={wfForm.code} onChange={(e) => setWfForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Entity Type"><input className={INPUT_CLS} value={wfForm.entityType} onChange={(e) => setWfForm((f) => ({ ...f, entityType: e.target.value }))} /></FormField>
              <FormField label="SLA Hours"><input type="number" className={INPUT_CLS} value={wfForm.slaHours} onChange={(e) => setWfForm((f) => ({ ...f, slaHours: Number(e.target.value) }))} /></FormField>
            </div>
            <FormField label="Workflow Name" required><input className={INPUT_CLS} value={wfForm.name} onChange={(e) => setWfForm((f) => ({ ...f, name: e.target.value }))} required /></FormField>
            <FormField label="Stages Pipeline"><input className={INPUT_CLS} value={wfForm.stages} onChange={(e) => setWfForm((f) => ({ ...f, stages: e.target.value }))} /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setWfModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Workflow</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'admin-compensation') {
    return (
      <div>
        <ModuleHeader
          title="Compensation Salary Bands & Merit Matrix"
          subtitle="Govern grade salary brackets (ETB) and performance-linked merit multipliers for IFMIS payroll integration."
          actions={
            <CrudToolbar
              createLabel="New Salary Band"
              onCreate={() => {
                setCompForm({ grade: 'P-06', title: 'Junior Logistics Officer', minEtb: 14000, midEtb: 17500, maxEtb: 21000, meritMultiplier: 1.05 });
                setCompModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Compensation Grade Matrix">
          <DataTable
            rows={compBands}
            exportFilename="Compensation_Bands"
            columns={[
              { key: 'grade', label: 'Grade' },
              { key: 'title', label: 'Band Title' },
              { key: 'minEtb', label: 'Min (ETB)', align: 'right', render: (c) => c.minEtb.toLocaleString() },
              { key: 'midEtb', label: 'Mid (ETB)', align: 'right', render: (c) => c.midEtb.toLocaleString() },
              { key: 'maxEtb', label: 'Max (ETB)', align: 'right', render: (c) => c.maxEtb.toLocaleString() },
              { key: 'meritMultiplier', label: 'Merit ×', align: 'right' },
              { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (c) => (
                  <RowActions
                    onEdit={() => {
                      setCompForm({ ...c });
                      setCompModal({ mode: 'edit', item: c });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Delete Band ${c.grade}`,
                        message: `Remove salary band "${c.title}" (${c.grade})?`,
                        onConfirm: () => {
                          setCompBands((prev) => prev.filter((x) => x.id !== c.id));
                          setConfirmDelete(null);
                          notify(`Deleted compensation band ${c.grade}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!compModal} title={compModal?.mode === 'edit' ? `Edit Band ${compModal.item?.grade}` : 'Create Salary Band'} onClose={() => setCompModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!compForm.grade.trim()) return;
              if (compModal?.mode === 'edit' && compModal.item) {
                setCompBands((prev) => prev.map((x) => (x.id === compModal.item!.id ? { ...x, ...compForm } : x)));
                notify(`Updated salary band ${compForm.grade}.`);
              } else {
                setCompBands((prev) => [{ id: `cb-${Date.now()}`, ...compForm, status: 'ACTIVE' }, ...prev]);
                notify(`Added salary band ${compForm.grade}.`);
              }
              setCompModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Grade Code" required><input className={INPUT_CLS} value={compForm.grade} onChange={(e) => setCompForm((f) => ({ ...f, grade: e.target.value }))} required /></FormField>
              <FormField label="Band Title" required><input className={INPUT_CLS} value={compForm.title} onChange={(e) => setCompForm((f) => ({ ...f, title: e.target.value }))} required /></FormField>
            </div>
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
              <FormField label="Min ETB"><input type="number" className={INPUT_CLS} value={compForm.minEtb} onChange={(e) => setCompForm((f) => ({ ...f, minEtb: Number(e.target.value) }))} /></FormField>
              <FormField label="Mid ETB"><input type="number" className={INPUT_CLS} value={compForm.midEtb} onChange={(e) => setCompForm((f) => ({ ...f, midEtb: Number(e.target.value) }))} /></FormField>
              <FormField label="Max ETB"><input type="number" className={INPUT_CLS} value={compForm.maxEtb} onChange={(e) => setCompForm((f) => ({ ...f, maxEtb: Number(e.target.value) }))} /></FormField>
              <FormField label="Merit Multiplier"><input type="number" step="0.01" className={INPUT_CLS} value={compForm.meritMultiplier} onChange={(e) => setCompForm((f) => ({ ...f, meritMultiplier: Number(e.target.value) }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setCompModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Band</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'admin-period-close') {
    return (
      <div>
        <ModuleHeader
          title="Period Close Checklist & Cutoff Enforcement"
          subtitle="Verify 100% completeness, freeze active reporting periods, and seal final scorecard snapshots."
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Fiscal Period Close Readiness">
          <DataTable
            rows={closePeriods}
            exportFilename="Period_Close_Status"
            columns={[
              { key: 'code', label: 'Period Code' },
              { key: 'label', label: 'Fiscal Window' },
              { key: 'startDate', label: 'Start' },
              { key: 'endDate', label: 'End' },
              { key: 'isLocked', label: 'Close State', render: (p) => <StatusText status={p.isLocked ? 'LOCKED' : 'OPEN'} /> },
              {
                key: 'id',
                label: 'Close Action',
                render: (p) => (
                  <button
                    type="button"
                    onClick={() => {
                      setClosePeriods((prev) => prev.map((x) => (x.id === p.id ? { ...x, isLocked: !x.isLocked } : x)));
                      notify(`${p.isLocked ? 'Reopened' : 'Closed & locked'} fiscal period ${p.code}.`);
                    }}
                    className="inline-flex items-center gap-1 px-2.5 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white cursor-pointer"
                  >
                    <Lock className="w-3 h-3" />
                    <span>{p.isLocked ? 'Reopen Period' : 'Execute Close'}</span>
                  </button>
                ),
              },
            ]}
          />
        </Panel>
      </div>
    );
  }

  if (viewId === 'admin-compliance') {
    return (
      <div>
        <ModuleHeader
          title="Compliance, Legal Holds & DSAR Governance"
          subtitle="Manage evidentiary legal holds, data subject access exports, and immutable retention policies."
          actions={
            <CrudToolbar
              createLabel="New Hold / DSAR"
              onCreate={() => {
                setCmpForm({ code: `LH-2026-0${complianceHolds.length + 1}`, requestType: 'LEGAL_HOLD', subjectRef: '', custodian: 'Girma Tesema', expiresAt: '2026-12-31' });
                setCmpModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <Panel title="Active Legal Holds & Data Governance Requests">
          <DataTable
            rows={complianceHolds}
            exportFilename="Compliance_Holds"
            columns={[
              { key: 'code', label: 'Ref Code' },
              { key: 'requestType', label: 'Request Type' },
              { key: 'subjectRef', label: 'Scope / Subject' },
              { key: 'custodian', label: 'Custodian' },
              { key: 'expiresAt', label: 'Expires On' },
              { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (c) => (
                  <RowActions
                    onEdit={() => {
                      setCmpForm({ ...c });
                      setCmpModal({ mode: 'edit', item: c });
                    }}
                    onDelete={() =>
                      setConfirmDelete({
                        title: `Release ${c.code}`,
                        message: `Close and remove governance hold "${c.subjectRef}"?`,
                        onConfirm: () => {
                          setComplianceHolds((prev) => prev.filter((x) => x.id !== c.id));
                          setConfirmDelete(null);
                          notify(`Removed hold ${c.code}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
        <ModalDialog open={!!cmpModal} title={cmpModal?.mode === 'edit' ? `Edit ${cmpModal.item?.code}` : 'Create Legal Hold / DSAR'} onClose={() => setCmpModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!cmpForm.subjectRef.trim()) return;
              if (cmpModal?.mode === 'edit' && cmpModal.item) {
                setComplianceHolds((prev) => prev.map((x) => (x.id === cmpModal.item!.id ? { ...x, ...cmpForm } : x)));
                notify(`Updated compliance item ${cmpForm.code}.`);
              } else {
                setComplianceHolds((prev) => [{ id: `cmp-${Date.now()}`, ...cmpForm, status: 'ACTIVE' }, ...prev]);
                notify(`Created compliance hold ${cmpForm.code}.`);
              }
              setCmpModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Reference Code" required><input className={INPUT_CLS} value={cmpForm.code} onChange={(e) => setCmpForm((f) => ({ ...f, code: e.target.value }))} required /></FormField>
              <FormField label="Type">
                <select className={INPUT_CLS} value={cmpForm.requestType} onChange={(e) => setCmpForm((f) => ({ ...f, requestType: e.target.value as ComplianceHoldRecord['requestType'] }))}>
                  <option value="LEGAL_HOLD">LEGAL_HOLD</option>
                  <option value="DSAR_EXPORT">DSAR_EXPORT</option>
                  <option value="RETENTION_LOCK">RETENTION_LOCK</option>
                </select>
              </FormField>
            </div>
            <FormField label="Subject / Evidentiary Scope" required><input className={INPUT_CLS} value={cmpForm.subjectRef} onChange={(e) => setCmpForm((f) => ({ ...f, subjectRef: e.target.value }))} required /></FormField>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Custodian"><input className={INPUT_CLS} value={cmpForm.custodian} onChange={(e) => setCmpForm((f) => ({ ...f, custodian: e.target.value }))} /></FormField>
              <FormField label="Expires At"><input type="date" className={INPUT_CLS} value={cmpForm.expiresAt} onChange={(e) => setCmpForm((f) => ({ ...f, expiresAt: e.target.value }))} /></FormField>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setCmpModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Hold</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
        <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
      </div>
    );
  }

  if (viewId === 'help-docs') {
    return (
      <div>
        <ModuleHeader
          title="Help, Methodology & Operator Runbooks"
          subtitle="EPMS Balanced Scorecard scoring formulas, Ethiopian/Gregorian fiscal calendar rules, and keyboard shortcuts."
        />
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <Panel title="Balanced Scorecard Scoring Formulas">
            <ul className="space-y-2.5 text-xs text-slate-600 dark:text-slate-300 leading-relaxed">
              <li><strong className="text-slate-900 dark:text-slate-100">Higher-Is-Better:</strong> Score = min(Cap, Actual / Target × 100), floored to 0% below Floor cutoff.</li>
              <li><strong className="text-slate-900 dark:text-slate-100">Lower-Is-Better:</strong> Score = min(Cap, Target / max(Actual, ε) × 100).</li>
              <li><strong className="text-slate-900 dark:text-slate-100">Dual-Track Composite:</strong> Default 70% weighted KPI attainment + 30% calibrated 360° behavioral competency.</li>
            </ul>
          </Panel>
          <Panel title="Keyboard Shortcuts & Navigation">
            <ul className="space-y-2.5 text-xs text-slate-600 dark:text-slate-300">
              <li><span className="font-mono font-semibold text-[#16a34a]">Ctrl / Cmd + K</span> — Global Search across views, risks, and snapshots</li>
              <li><span className="font-mono font-semibold text-[#16a34a]">Esc</span> — Close active modal dialog or dropdown</li>
              <li><span className="font-mono font-semibold text-[#16a34a]">Export CSV</span> — Available on every DataTable across all modules</li>
            </ul>
          </Panel>
        </div>
      </div>
    );
  }

  if (viewId === 'admin-settings') {
    const categories = Array.from(new Set(policies.map((p) => p.category)));
    const visibleSettings = policies.filter((p) => p.category === settingsSection);
    return (
      <div>
        <ModuleHeader
          title="General System Settings & Configuration Center"
          subtitle="Precedence cascade: User > Period > Plan > Organization > Global > Catalog Default."
          actions={
            <CrudToolbar
              createLabel="New Setting Key"
              onCreate={() => {
                setPolForm({ key: '', category: settingsSection, value: '', description: '' });
                setPolModal({ mode: 'create' });
              }}
            />
          }
        />
        <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <Panel title="Configuration Sections" className="lg:col-span-4">
            <div className="space-y-1.5">
              {categories.map((cat) => (
                <button
                  key={cat}
                  type="button"
                  onClick={() => setSettingsSection(cat)}
                  className={`w-full flex items-center justify-between px-3 py-2 rounded-lg text-xs font-semibold cursor-pointer border ${
                    settingsSection === cat
                      ? 'border-[#16a34a] bg-emerald-50/70 dark:bg-emerald-950/30 text-emerald-800 dark:text-emerald-300'
                      : 'border-slate-200 dark:border-slate-800 text-slate-700 dark:text-slate-300'
                  }`}
                >
                  <span>{cat}</span>
                  <span className="font-mono text-[11px] tabular-nums">{policies.filter((p) => p.category === cat).length}</span>
                </button>
              ))}
            </div>
          </Panel>
          <Panel title={`${settingsSection} Parameters`} className="lg:col-span-8">
            <DataTable
              rows={visibleSettings}
              exportFilename={`EPMS_Settings_${settingsSection}`}
              columns={[
                { key: 'key', label: 'Key', render: (p) => <span className="font-mono text-xs font-semibold">{p.key}</span> },
                { key: 'value', label: 'Effective Value', render: (p) => <span className="font-mono font-bold text-[#16a34a] dark:text-emerald-400">{p.value}</span> },
                { key: 'description', label: 'Description' },
                { key: 'status', label: 'State', render: (p) => <StatusText status={p.status} /> },
                {
                  key: 'id',
                  label: 'Actions',
                  render: (p) => (
                    <RowActions
                      onEdit={() => {
                        setPolForm({ ...p });
                        setPolModal({ mode: 'edit', item: p });
                      }}
                    />
                  ),
                },
              ]}
            />
          </Panel>
        </div>
        <ModalDialog open={!!polModal} title={polModal?.mode === 'edit' ? `Edit Setting — ${polModal.item?.key}` : 'Add Setting Parameter'} onClose={() => setPolModal(null)}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!polForm.key.trim() || !polForm.value.trim()) return;
              if (polModal?.mode === 'edit' && polModal.item) {
                setPolicies((prev) => prev.map((x) => (x.id === polModal.item!.id ? { ...x, ...polForm } : x)));
                notify(`Updated setting ${polForm.key}.`);
              } else {
                setPolicies((prev) => [{ id: `pol-${Date.now()}`, ...polForm, status: 'ENABLED' }, ...prev]);
                notify(`Added setting ${polForm.key}.`);
              }
              setPolModal(null);
            }}
            className="space-y-4"
          >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <FormField label="Setting Key" required><input className={INPUT_CLS} value={polForm.key} disabled={polModal?.mode === 'edit'} onChange={(e) => setPolForm((f) => ({ ...f, key: e.target.value }))} required /></FormField>
              <FormField label="Section"><input className={INPUT_CLS} value={polForm.category} onChange={(e) => setPolForm((f) => ({ ...f, category: e.target.value }))} /></FormField>
            </div>
            <FormField label="Value" required><input className={INPUT_CLS} value={polForm.value} onChange={(e) => setPolForm((f) => ({ ...f, value: e.target.value }))} required /></FormField>
            <FormField label="Description"><textarea rows={2} className={INPUT_CLS} value={polForm.description} onChange={(e) => setPolForm((f) => ({ ...f, description: e.target.value }))} /></FormField>
            <div className="flex justify-end gap-2 pt-2">
              <SecondaryButton onClick={() => setPolModal(null)}>Cancel</SecondaryButton>
              <PrimaryButton type="submit">Save Setting</PrimaryButton>
            </div>
          </form>
        </ModalDialog>
      </div>
    );
  }

  // Default: admin-policies (Full System Policies CRUD)
  return (
    <div>
      <ModuleHeader
        title="Scoring & Governance Policies"
        subtitle="Manage enterprise scoring caps, floor thresholds, auto-PIP triggers, and cascading validation policies."
        actions={
          <CrudToolbar
            createLabel="New Policy Key"
            onCreate={() => {
              setPolForm({ key: '', category: 'Scoring Engine', value: '', description: '' });
              setPolModal({ mode: 'create' });
            }}
          />
        }
      />
      <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />
      <Panel title="Active System & Scoring Policies">
        <DataTable
          rows={policies}
          exportFilename="System_Policies"
          columns={[
            {
              key: 'key',
              label: 'Policy Key',
              render: (p) => <span className="font-mono text-xs font-semibold">{p.key}</span>,
            },
            { key: 'category', label: 'Category' },
            {
              key: 'value',
              label: 'Configured Value',
              render: (p) => <span className="font-mono font-bold text-[#16a34a] dark:text-emerald-400">{p.value}</span>,
            },
            { key: 'description', label: 'Description' },
            { key: 'status', label: 'Status', render: (p) => <StatusText status={p.status} /> },
            {
              key: 'id',
              label: 'Actions',
              render: (p) => (
                <RowActions
                  onEdit={() => {
                    setPolForm({ ...p });
                    setPolModal({ mode: 'edit', item: p });
                  }}
                  onDelete={() =>
                    setConfirmDelete({
                      title: `Delete Policy ${p.key}`,
                      message: `Remove policy key "${p.key}"?`,
                      onConfirm: () => {
                        setPolicies((prev) => prev.filter((x) => x.id !== p.id));
                        setConfirmDelete(null);
                        notify(`Deleted policy ${p.key}.`);
                      },
                    })
                  }
                />
              ),
            },
          ]}
        />
      </Panel>
      <ModalDialog open={!!polModal} title={polModal?.mode === 'edit' ? `Edit Policy — ${polModal.item?.key}` : 'Add System Policy'} onClose={() => setPolModal(null)}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!polForm.key.trim() || !polForm.value.trim()) return;
            if (polModal?.mode === 'edit' && polModal.item) {
              setPolicies((prev) => prev.map((x) => (x.id === polModal.item!.id ? { ...x, ...polForm } : x)));
              notify(`Updated policy ${polForm.key}.`);
            } else {
              setPolicies((prev) => [{ id: `pol-${Date.now()}`, ...polForm, status: 'ENABLED' }, ...prev]);
              notify(`Added policy ${polForm.key}.`);
            }
            setPolModal(null);
          }}
          className="space-y-4"
        >
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Policy Key" required><input className={INPUT_CLS} value={polForm.key} disabled={polModal?.mode === 'edit'} onChange={(e) => setPolForm((f) => ({ ...f, key: e.target.value }))} required /></FormField>
            <FormField label="Category"><input className={INPUT_CLS} value={polForm.category} onChange={(e) => setPolForm((f) => ({ ...f, category: e.target.value }))} /></FormField>
          </div>
          <FormField label="Value" required><input className={INPUT_CLS} value={polForm.value} onChange={(e) => setPolForm((f) => ({ ...f, value: e.target.value }))} required /></FormField>
          <FormField label="Description"><textarea rows={2} className={INPUT_CLS} value={polForm.description} onChange={(e) => setPolForm((f) => ({ ...f, description: e.target.value }))} /></FormField>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setPolModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">Save Policy</PrimaryButton>
          </div>
        </form>
      </ModalDialog>
      <ConfirmDialog open={!!confirmDelete} title={confirmDelete?.title ?? ''} message={confirmDelete?.message ?? ''} onCancel={() => setConfirmDelete(null)} onConfirm={() => confirmDelete?.onConfirm()} />
    </div>
  );
}
