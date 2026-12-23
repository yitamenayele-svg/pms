import React, { useMemo, useState } from 'react';
import {
  AlertTriangle,
  Check,
  Edit3,
  FileText,
  RotateCcw,
  Save,
  Send,
  ShieldCheck,
  XCircle,
} from 'lucide-react';
import type { EpmsNotification, UserRole } from '../types/epms';
import { USER_PROFILE } from '../data/epmsData';
import {
  canUserApproveDraft,
  canUserEditDraft,
  canUserViewDraft,
  deleteDraftById,
  getDraftMissingFields,
  loadDrafts,
  upsertDraft,
  validateDraftForSubmission,
  type CascadeDraftRecord,
  type DraftEntityKind,
  type DraftLifecycleStatus,
} from '../utils/draftStore';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  type CanonicalPerspectiveCode,
} from '../utils/perspectiveValidation';
import { KpiMetricStrip, ModuleHeader } from '../components/ui/ModuleWorkspace';
import { KpiApprovalDrawer } from '../components/ui/KpiApprovalDrawer';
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
  SecondaryButton,
  StatusText,
  ToastBanner,
} from '../components/ui/WorkspacePrimitives';

const KIND_LABELS: Record<DraftEntityKind, string> = {
  CASCADE_LINK: 'Cascade Link',
  OBJECTIVE: 'Objective',
  KPI: 'KPI Assignment',
  GOAL_NODE: 'Aligned Goal',
};

const EMPTY_FORM = {
  id: '',
  code: '',
  title: '',
  kind: 'CASCADE_LINK' as DraftEntityKind,
  perspective: '' as CanonicalPerspectiveCode | '',
  parentPlan: 'FY2025-26-BSC',
  objectiveCode: '',
  childUnit: '',
  ownerUnit: USER_PROFILE.unit,
  cascadeMode: 'DIRECT_SPLIT' as 'SHARED' | 'DIRECT_SPLIT' | 'CONTRIBUTION',
  weightPct: '' as string,
  targetValue: '' as string,
  targetLabel: '',
  unitMeasure: '%',
  notes: '',
};

export function SavedDraftsView({
  role = 'DirectorGeneral',
  onPushNotifications,
}: {
  role?: UserRole;
  onPushNotifications?: (items: EpmsNotification[]) => void;
}) {
  const [drafts, setDrafts] = useState<CascadeDraftRecord[]>(() => loadDrafts());
  const [statusFilter, setStatusFilter] = useState<'ALL' | DraftLifecycleStatus>('ALL');
  const [kindFilter, setKindFilter] = useState<'ALL' | DraftEntityKind>('ALL');
  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingRecord, setEditingRecord] = useState<CascadeDraftRecord | null>(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [formErrors, setFormErrors] = useState<string[]>([]);
  const [deleteTarget, setDeleteTarget] = useState<CascadeDraftRecord | null>(null);
  const [reviewDraft, setReviewDraft] = useState<CascadeDraftRecord | null>(null);

  const visibleDrafts = useMemo(() => {
    return drafts.filter((d) => {
      if (!canUserViewDraft(d, role, USER_PROFILE.fullName, USER_PROFILE.unit)) return false;
      if (statusFilter !== 'ALL' && d.status !== statusFilter) return false;
      if (kindFilter !== 'ALL' && d.kind !== kindFilter) return false;
      return true;
    });
  }, [drafts, role, statusFilter, kindFilter]);

  const roleScopedAll = useMemo(
    () => drafts.filter((d) => canUserViewDraft(d, role, USER_PROFILE.fullName, USER_PROFILE.unit)),
    [drafts, role]
  );

  const draftCount = roleScopedAll.filter((d) => d.status === 'DRAFT').length;
  const returnedCount = roleScopedAll.filter((d) => d.status === 'RETURNED' || d.status === 'REJECTED').length;
  const submittedCount = roleScopedAll.filter((d) => d.status === 'SUBMITTED' || d.status === 'UNDER_REVIEW').length;
  const readyCount = roleScopedAll.filter(
    (d) => (d.status === 'DRAFT' || d.status === 'RETURNED') && getDraftMissingFields(d).length === 0
  ).length;

  function notify(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
  }

  function openNewDraft() {
    setEditingRecord(null);
    setForm({
      ...EMPTY_FORM,
      id: `drf-${Date.now()}`,
      code: `DRF-${Math.floor(100 + Math.random() * 900)}`,
      ownerUnit: USER_PROFILE.unit,
    });
    setFormErrors([]);
    setModalOpen(true);
  }

  function openEditDraft(record: CascadeDraftRecord) {
    if (!canUserEditDraft(record, role, USER_PROFILE.fullName)) {
      notify('Only drafts or returned items within your role scope can be edited.', 'warning');
      return;
    }
    setEditingRecord(record);
    setForm({
      id: record.id,
      code: record.code,
      title: record.title,
      kind: record.kind,
      perspective: record.perspective,
      parentPlan: record.parentPlan || 'FY2025-26-BSC',
      objectiveCode: record.objectiveCode,
      childUnit: record.childUnit,
      ownerUnit: record.ownerUnit,
      cascadeMode: record.cascadeMode || 'DIRECT_SPLIT',
      weightPct: record.weightPct != null ? String(record.weightPct) : '',
      targetValue: record.targetValue != null ? String(record.targetValue) : '',
      targetLabel: record.targetLabel || '',
      unitMeasure: record.unitMeasure || '%',
      notes: record.notes || '',
    });
    setFormErrors([]);
    setModalOpen(true);
  }

  function buildRecordFromForm(status: DraftLifecycleStatus): CascadeDraftRecord {
    const now = new Date().toISOString();
    return {
      id: editingRecord?.id || form.id || `drf-${Date.now()}`,
      code: form.code.trim() || `DRF-${Date.now().toString().slice(-4)}`,
      title: form.title.trim(),
      kind: form.kind,
      status,
      perspective: form.perspective,
      parentPlan: form.parentPlan.trim(),
      objectiveCode: form.objectiveCode.trim().toUpperCase(),
      childUnit: form.childUnit.trim(),
      ownerUnit: form.ownerUnit.trim() || USER_PROFILE.unit,
      createdBy: editingRecord?.createdBy || USER_PROFILE.fullName,
      createdByRole: editingRecord?.createdByRole || role,
      cascadeMode: form.cascadeMode,
      weightPct: form.weightPct.trim() === '' ? null : Number(form.weightPct),
      targetValue: form.targetValue.trim() === '' ? null : Number(form.targetValue),
      targetLabel: form.targetLabel.trim() || undefined,
      unitMeasure: form.unitMeasure.trim() || undefined,
      notes: form.notes.trim() || undefined,
      createdAt: editingRecord?.createdAt || now,
      updatedAt: now,
      submittedAt: status === 'SUBMITTED' ? now : editingRecord?.submittedAt,
      reviewComment: editingRecord?.reviewComment,
      reviewedBy: editingRecord?.reviewedBy,
      sourceRefId: editingRecord?.sourceRefId,
    };
  }

  function handleSaveAsDraft() {
    const rec = buildRecordFromForm('DRAFT');
    const updated = upsertDraft(rec);
    setDrafts(updated);
    setModalOpen(false);
    setFormErrors([]);
    const missing = getDraftMissingFields(rec);
    notify(
      missing.length > 0
        ? `Saved "${rec.code}" as Draft (${missing.length} field(s) still needed before submission). No notifications or cascading triggers were fired.`
        : `Saved "${rec.code}" as Draft. Ready to submit when you are.`,
      'success'
    );
  }

  function handleSubmitFromModal() {
    const candidate = buildRecordFromForm('SUBMITTED');
    const check = validateDraftForSubmission(candidate);
    if (!check.valid) {
      setFormErrors(check.errors);
      notify(`Cannot submit yet: complete ${check.errors.join(', ')}. Saved state unchanged.`, 'error');
      return;
    }
    const updated = upsertDraft(candidate);
    setDrafts(updated);
    setModalOpen(false);
    setFormErrors([]);
    onPushNotifications?.([
      {
        id: `ntf-drf-${Date.now()}`,
        title: `Draft Submitted for Review: ${candidate.code}`,
        body: `${candidate.title} (${KIND_LABELS[candidate.kind]}) was formally submitted by ${USER_PROFILE.fullName}.`,
        category: 'APPROVAL',
        timestamp: 'Just now',
        targetViewId: 'workflow-inbox',
        unread: true,
      },
    ]);
    notify(`Submitted "${candidate.code}" for formal review and approval.`);
  }

  function handleSubmitRow(record: CascadeDraftRecord) {
    const check = validateDraftForSubmission(record);
    if (!check.valid) {
      notify(
        `Cannot submit "${record.code}" — missing or invalid: ${check.errors.join(', ')}. Click Edit to complete it.`,
        'error'
      );
      return;
    }
    const updatedRecord: CascadeDraftRecord = {
      ...record,
      status: 'SUBMITTED',
      submittedAt: new Date().toISOString(),
    };
    setDrafts(upsertDraft(updatedRecord));
    onPushNotifications?.([
      {
        id: `ntf-sub-${Date.now()}`,
        title: `Plan Item Submitted: ${record.code}`,
        body: `${record.title} moved from ${record.status} to SUBMITTED for review.`,
        category: 'APPROVAL',
        timestamp: 'Just now',
        targetViewId: 'workflow-inbox',
        unread: true,
      },
    ]);
    notify(`Submitted "${record.code}" for review.`);
  }

  function handleStatusTransition(
    record: CascadeDraftRecord,
    nextStatus: DraftLifecycleStatus,
    comment?: string
  ) {
    const updatedRecord: CascadeDraftRecord = {
      ...record,
      status: nextStatus,
      reviewedBy: USER_PROFILE.fullName,
      reviewComment: comment || record.reviewComment,
    };
    setDrafts(upsertDraft(updatedRecord));
    notify(
      `Updated "${record.code}" to ${nextStatus.replaceAll('_', ' ')}.`,
      nextStatus === 'APPROVED' ? 'success' : 'warning'
    );
  }

  const canApprove = canUserApproveDraft(role);

  return (
    <div>
      <ModuleHeader
        title="Saved Drafts & Unsubmitted Plans"
        subtitle="Save partially completed cascading targets, objectives, and KPI assignments as drafts, continue editing later, and submit only when fully validated."
        actions={
          <CrudToolbar
            createLabel="New Draft"
            onCreate={openNewDraft}
          />
        }
      />

      <div className="mb-4 px-4 py-3 rounded-xl border border-amber-200 dark:border-amber-800/70 bg-amber-50/70 dark:bg-amber-950/25 flex items-start gap-2.5 text-xs text-amber-900 dark:text-amber-200">
        <ShieldCheck className="w-4 h-4 shrink-0 mt-0.5 text-amber-700 dark:text-amber-400" />
        <div>
          <span className="font-semibold">Draft Isolation Active:</span> Items in{' '}
          <span className="font-mono font-semibold">DRAFT</span> or{' '}
          <span className="font-mono font-semibold">RETURNED</span> status are strictly unsubmitted.
          They do not affect official performance commitments, trigger cascading allocations, send
          approval notifications, or roll up into executive scorecards until formally submitted and approved.
        </div>
      </div>

      <KpiMetricStrip
        items={[
          { label: 'Active Drafts', value: draftCount, note: 'Editable, not yet submitted', tone: 'amber' },
          { label: 'Returned / Rejected', value: returnedCount, note: 'Reopen to revise & resubmit', tone: 'red' },
          { label: 'Submitted / In Review', value: submittedCount, note: 'Awaiting governance sign-off', tone: 'teal' },
          { label: 'Ready to Submit', value: readyCount, note: 'All mandatory fields complete', tone: 'emerald' },
        ]}
      />

      <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

      <Panel
        title="Drafts Workspace"
        subtitle={`Scoped to role: ${role} · Showing ${visibleDrafts.length} of ${roleScopedAll.length} record(s)`}
        action={
          <div className="flex flex-wrap items-center gap-2">
            <select
              value={kindFilter}
              onChange={(e) => setKindFilter(e.target.value as 'ALL' | DraftEntityKind)}
              className="px-2.5 py-1.5 text-xs rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
              aria-label="Filter by draft type"
            >
              <option value="ALL">All Item Types</option>
              <option value="CASCADE_LINK">Cascade Links</option>
              <option value="OBJECTIVE">Strategic Objectives</option>
              <option value="KPI">KPI Assignments</option>
              <option value="GOAL_NODE">Aligned Goals</option>
            </select>
            <select
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value as 'ALL' | DraftLifecycleStatus)}
              className="px-2.5 py-1.5 text-xs rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
              aria-label="Filter by draft status"
            >
              <option value="ALL">All Statuses</option>
              <option value="DRAFT">Draft</option>
              <option value="RETURNED">Returned</option>
              <option value="SUBMITTED">Submitted</option>
              <option value="UNDER_REVIEW">Under Review</option>
              <option value="APPROVED">Approved</option>
              <option value="REJECTED">Rejected</option>
            </select>
          </div>
        }
      >
        <DataTable<CascadeDraftRecord>
          rows={visibleDrafts}
          searchPlaceholder="Search drafts by code, title, objective, or unit…"
          exportFilename="EPMS_Saved_Drafts"
          emptyMessage="No saved drafts match your current filter and role scope."
          onRowClick={(r) => setReviewDraft(r)}
          columns={[
            { key: 'code', label: 'Code', width: '120px' },
            {
              key: 'kind',
              label: 'Type',
              width: '120px',
              render: (d) => <span className="text-xs font-medium text-slate-600 dark:text-slate-300">{KIND_LABELS[d.kind]}</span>,
            },
            { key: 'title', label: 'Title / Allocation' },
            {
              key: 'perspective',
              label: 'Perspective',
              render: (d) =>
                d.perspective ? (
                  <span>{PERSPECTIVE_LABEL_MAP[d.perspective]}</span>
                ) : (
                  <span className="text-amber-700 dark:text-amber-400 text-xs font-medium">Unassigned</span>
                ),
            },
            { key: 'childUnit', label: 'Unit / Owner', render: (d) => d.childUnit || d.ownerUnit || '—' },
            {
              key: 'readiness',
              label: 'Submission Readiness',
              render: (d) => {
                const missing = getDraftMissingFields(d);
                if (d.status === 'APPROVED' || d.status === 'SUBMITTED' || d.status === 'UNDER_REVIEW') {
                  return (
                    <span className="inline-flex items-center gap-1 text-xs font-medium text-emerald-700 dark:text-emerald-400">
                      <Check className="w-3.5 h-3.5" />
                      <span>Validated</span>
                    </span>
                  );
                }
                return missing.length === 0 ? (
                  <span className="inline-flex items-center gap-1 text-xs font-semibold text-emerald-700 dark:text-emerald-400">
                    <Check className="w-3.5 h-3.5" />
                    <span>Ready to submit</span>
                  </span>
                ) : (
                  <span
                    className="inline-flex items-center gap-1 text-xs font-medium text-amber-700 dark:text-amber-400"
                    title={`Missing: ${missing.join(', ')}`}
                  >
                    <AlertTriangle className="w-3.5 h-3.5 shrink-0" />
                    <span>{missing.length} missing</span>
                  </span>
                );
              },
            },
            { key: 'status', label: 'Status', render: (d) => <StatusText status={d.status} /> },
            {
              key: 'id',
              label: 'Actions',
              render: (d) => {
                const editable = canUserEditDraft(d, role, USER_PROFILE.fullName);
                return (
                  <RowActions
                    onEdit={editable ? () => openEditDraft(d) : undefined}
                    editLabel="Continue"
                    onDelete={editable ? () => setDeleteTarget(d) : undefined}
                    extra={
                      <>
                        {(d.status === 'DRAFT' || d.status === 'RETURNED') && editable && (
                          <button
                            type="button"
                            onClick={() => handleSubmitRow(d)}
                            className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer whitespace-nowrap"
                          >
                            <Send className="w-3 h-3" />
                            <span>Submit</span>
                          </button>
                        )}
                        {d.status === 'SUBMITTED' && canApprove && (
                          <button
                            type="button"
                            onClick={() => handleStatusTransition(d, 'UNDER_REVIEW')}
                            className="px-2 py-1 text-[11px] font-semibold rounded border border-emerald-300 dark:border-emerald-700 text-emerald-700 dark:text-emerald-300 cursor-pointer whitespace-nowrap"
                          >
                            Start Review
                          </button>
                        )}
                        {(d.status === 'SUBMITTED' || d.status === 'UNDER_REVIEW') && canApprove && (
                          <button
                            type="button"
                            onClick={() => setReviewDraft(d)}
                            className="px-2 py-1 text-[11px] font-semibold rounded border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 cursor-pointer whitespace-nowrap"
                          >
                            Review
                          </button>
                        )}
                      </>
                    }
                  />
                );
              },
            },
          ]}
        />
      </Panel>

      {/* Draft Create / Continue Editing Modal */}
      <ModalDialog
        open={modalOpen}
        title={editingRecord ? `Continue Editing — ${editingRecord.code}` : 'New Cascading / Plan Draft'}
        subtitle="Save as Draft works even with incomplete fields. Full validation runs only when you click Validate & Submit."
        maxWidth="max-w-2xl"
        onClose={() => setModalOpen(false)}
      >
        <div className="space-y-4">
          {formErrors.length > 0 && (
            <div className="p-3 rounded-lg border border-red-300 dark:border-red-800 bg-red-50/80 dark:bg-red-950/30 text-xs text-red-800 dark:text-red-300 space-y-1">
              <div className="font-semibold flex items-center gap-1.5">
                <XCircle className="w-4 h-4 shrink-0" />
                <span>Complete these required fields before submitting:</span>
              </div>
              <p>{formErrors.join(' · ')}</p>
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <FormField label="Draft Type">
              <select
                className={INPUT_CLS}
                value={form.kind}
                onChange={(e) => setForm((f) => ({ ...f, kind: e.target.value as DraftEntityKind }))}
              >
                <option value="CASCADE_LINK">Cascade Link</option>
                <option value="OBJECTIVE">Strategic Objective</option>
                <option value="KPI">KPI Assignment</option>
                <option value="GOAL_NODE">Aligned Goal</option>
              </select>
            </FormField>
            <FormField label="Draft Code">
              <input
                className={`${INPUT_CLS} font-mono`}
                value={form.code}
                onChange={(e) => setForm((f) => ({ ...f, code: e.target.value }))}
                placeholder="e.g. CL-DRF-204"
              />
            </FormField>
            <FormField label="BSC Perspective">
              <select
                className={INPUT_CLS}
                value={form.perspective}
                onChange={(e) =>
                  setForm((f) => ({ ...f, perspective: e.target.value as CanonicalPerspectiveCode | '' }))
                }
              >
                <option value="">(Unassigned — set before submit)</option>
                {CANONICAL_PERSPECTIVES.map((p) => (
                  <option key={p.code} value={p.code}>
                    {p.label}
                  </option>
                ))}
              </select>
            </FormField>
          </div>

          <FormField label="Title / Performance Target Statement">
            <input
              className={INPUT_CLS}
              value={form.title}
              onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))}
              placeholder="Describe the cascading target, objective, or KPI assignment…"
            />
          </FormField>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Parent Plan Code">
              <input
                className={INPUT_CLS}
                value={form.parentPlan}
                onChange={(e) => setForm((f) => ({ ...f, parentPlan: e.target.value }))}
                placeholder="FY2025-26-BSC"
              />
            </FormField>
            <FormField label="Objective Code">
              <input
                className={`${INPUT_CLS} font-mono`}
                value={form.objectiveCode}
                onChange={(e) => setForm((f) => ({ ...f, objectiveCode: e.target.value }))}
                placeholder="e.g. SO-P2"
              />
            </FormField>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Subordinate Unit / Assignee">
              <input
                className={INPUT_CLS}
                value={form.childUnit}
                onChange={(e) => setForm((f) => ({ ...f, childUnit: e.target.value }))}
                placeholder="e.g. Mekelle Regional Hub"
              />
            </FormField>
            <FormField label="Owner Unit">
              <input
                className={INPUT_CLS}
                value={form.ownerUnit}
                onChange={(e) => setForm((f) => ({ ...f, ownerUnit: e.target.value }))}
                placeholder="Owning directorate or hub"
              />
            </FormField>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <FormField label="Weight %">
              <input
                type="number"
                step="0.5"
                min="0"
                max="100"
                className={`${INPUT_CLS} font-mono`}
                value={form.weightPct}
                onChange={(e) => setForm((f) => ({ ...f, weightPct: e.target.value }))}
                placeholder="Optional in draft"
              />
            </FormField>
            <FormField label="Target Value">
              <input
                type="number"
                step="0.1"
                className={`${INPUT_CLS} font-mono`}
                value={form.targetValue}
                onChange={(e) => setForm((f) => ({ ...f, targetValue: e.target.value }))}
                placeholder="Optional in draft"
              />
            </FormField>
            <FormField label="Unit of Measure">
              <input
                className={INPUT_CLS}
                value={form.unitMeasure}
                onChange={(e) => setForm((f) => ({ ...f, unitMeasure: e.target.value }))}
                placeholder="%, ETB, Days…"
              />
            </FormField>
          </div>

          <FormField label="Draft Working Notes / Justification">
            <textarea
              rows={3}
              className={INPUT_CLS}
              value={form.notes}
              onChange={(e) => setForm((f) => ({ ...f, notes: e.target.value }))}
              placeholder="Capture assumptions, pending data dependencies, or notes for reviewers…"
            />
          </FormField>

          <div className="flex flex-wrap items-center justify-between gap-2 pt-3 border-t border-slate-200 dark:border-slate-800">
            <SecondaryButton onClick={() => setModalOpen(false)}>Cancel</SecondaryButton>
            <div className="flex flex-wrap items-center gap-2">
              <SecondaryButton onClick={handleSaveAsDraft}>
                <Save className="w-3.5 h-3.5" />
                <span>Save as Draft</span>
              </SecondaryButton>
              <PrimaryButton onClick={handleSubmitFromModal}>
                <Send className="w-3.5 h-3.5" />
                <span>Validate &amp; Submit</span>
              </PrimaryButton>
            </div>
          </div>
        </div>
      </ModalDialog>

      {/* Inline Review & Audit Side Drawer */}
      <KpiApprovalDrawer
        open={!!reviewDraft}
        onClose={() => setReviewDraft(null)}
        item={
          reviewDraft
            ? {
                id: `draft:${reviewDraft.id}`,
                code: reviewDraft.code,
                title: reviewDraft.title || '(Untitled Draft)',
                kicker: `${KIND_LABELS[reviewDraft.kind]} · Draft Lifecycle Review`,
                subtitle: `${reviewDraft.parentPlan || 'Plan TBD'} · ${reviewDraft.objectiveCode || 'Objective TBD'}`,
                perspective: reviewDraft.perspective
                  ? PERSPECTIVE_LABEL_MAP[reviewDraft.perspective]
                  : 'Unassigned',
                objectiveCode: reviewDraft.objectiveCode || '—',
                owner: reviewDraft.createdBy,
                unit: reviewDraft.childUnit || reviewDraft.ownerUnit,
                periodLabel: 'FY 2025/26',
                status: reviewDraft.status,
                target: reviewDraft.targetValue,
                weightPct: reviewDraft.weightPct,
                unitMeasure: reviewDraft.unitMeasure || '',
                varianceNote:
                  reviewDraft.reviewComment ||
                  reviewDraft.notes ||
                  `Missing before submission: ${getDraftMissingFields(reviewDraft).join(', ') || 'None — ready to submit.'}`,
              }
            : null
        }
        reviewerName={USER_PROFILE.fullName}
        reviewerRole={role}
        onDecision={(decision, payload) => {
          if (!reviewDraft) return;
          if (decision === 'NOTE') {
            notify(`Saved review note on ${reviewDraft.code}.`);
            return;
          }
          if (!canApprove) {
            notify('Approving or rejecting requires PlanningDirector, BranchManager, DirectorGeneral, or SystemAdmin role.', 'warning');
            return;
          }
          if (reviewDraft.status === 'DRAFT' && decision === 'APPROVE') {
            notify('Drafts must be formally submitted before they can be approved.', 'warning');
            return;
          }
          const nextStatus: DraftLifecycleStatus =
            decision === 'APPROVE'
              ? 'APPROVED'
              : decision === 'RETURN'
              ? 'RETURNED'
              : 'REJECTED';
          handleStatusTransition(reviewDraft, nextStatus, payload.comment);
        }}
      />

      <ConfirmDialog
        open={!!deleteTarget}
        title={`Delete Draft ${deleteTarget?.code ?? ''}`}
        message={`Permanently remove "${deleteTarget?.title || deleteTarget?.code}" from saved drafts? This does not affect approved scorecards.`}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => {
          if (!deleteTarget) return;
          setDrafts(deleteDraftById(deleteTarget.id));
          notify(`Deleted draft ${deleteTarget.code}.`);
          setDeleteTarget(null);
        }}
      />
    </div>
  );
}
