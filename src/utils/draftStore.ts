import type { UserRole } from '../types/epms';
import {
  normalizePerspective,
  validatePerspectiveAssociation,
  type CanonicalPerspectiveCode,
} from './perspectiveValidation';

export type DraftLifecycleStatus =
  | 'DRAFT'
  | 'SUBMITTED'
  | 'UNDER_REVIEW'
  | 'APPROVED'
  | 'REJECTED'
  | 'RETURNED';

export type DraftEntityKind = 'CASCADE_LINK' | 'OBJECTIVE' | 'KPI' | 'GOAL_NODE';

export interface CascadeDraftRecord {
  id: string;
  code: string;
  title: string;
  kind: DraftEntityKind;
  status: DraftLifecycleStatus;
  perspective: CanonicalPerspectiveCode | '';
  parentPlan: string;
  objectiveCode: string;
  childUnit: string;
  ownerUnit: string;
  createdBy: string;
  createdByRole: UserRole;
  cascadeMode?: 'SHARED' | 'DIRECT_SPLIT' | 'CONTRIBUTION';
  weightPct?: number | null;
  targetValue?: number | null;
  targetLabel?: string;
  unitMeasure?: string;
  notes?: string;
  updatedAt: string;
  createdAt: string;
  submittedAt?: string;
  reviewedBy?: string;
  reviewComment?: string;
  /** True when the draft originated from the cascade links table or goal board */
  sourceRefId?: string;
}

const DRAFTS_STORAGE_KEY = 'epms.cascadeDrafts.v1';

const SEED_DRAFTS: CascadeDraftRecord[] = [
  {
    id: 'drf-seed-1',
    code: 'CL-DRF-201',
    title: 'Mekelle Hub Q3 Cold-Chain Availability Allocation',
    kind: 'CASCADE_LINK',
    status: 'DRAFT',
    perspective: 'INTERNAL_PROCESS',
    parentPlan: 'FY2025-26-BSC',
    objectiveCode: 'SO-P2',
    childUnit: 'Mekelle Regional Hub',
    ownerUnit: 'Supply Chain & Logistics',
    createdBy: 'Dr. Selamawit Tesfaye',
    createdByRole: 'PlanningDirector',
    cascadeMode: 'DIRECT_SPLIT',
    weightPct: 12,
    targetValue: null, // Intentionally incomplete to demonstrate Save as Draft
    unitMeasure: '%',
    notes: 'Waiting for Q2 cold-room commissioning actuals before finalizing target value.',
    createdAt: new Date(Date.now() - 1000 * 60 * 60 * 48).toISOString(),
    updatedAt: new Date(Date.now() - 1000 * 60 * 60 * 5).toISOString(),
  },
  {
    id: 'drf-seed-2',
    code: 'SO-C5-DRF',
    title: 'Reduce Rural Last-Mile Stock-Out Turnaround Time',
    kind: 'OBJECTIVE',
    status: 'RETURNED',
    perspective: 'CUSTOMER',
    parentPlan: 'FY2025-26-BSC',
    objectiveCode: 'SO-C5',
    childUnit: 'Bahir Dar Regional Hub',
    ownerUnit: 'Bahir Dar Regional Hub',
    createdBy: 'Tigist Hailu',
    createdByRole: 'BranchManager',
    weightPct: 8,
    targetValue: 92,
    unitMeasure: '%',
    notes: 'Draft objective returned for weight reconciliation with SO-C1.',
    reviewComment: 'Confirm whether 8% weight shifts from SO-C1 or SO-C2 before resubmitting.',
    reviewedBy: 'Planning Director',
    createdAt: new Date(Date.now() - 1000 * 60 * 60 * 72).toISOString(),
    updatedAt: new Date(Date.now() - 1000 * 60 * 60 * 14).toISOString(),
  },
  {
    id: 'drf-seed-3',
    code: 'KPI-312-DRF',
    title: 'Emergency Surge Order Dispatch SLA (<18h)',
    kind: 'KPI',
    status: 'UNDER_REVIEW',
    perspective: 'INTERNAL_PROCESS',
    parentPlan: 'FY2025-26-BSC',
    objectiveCode: 'SO-P1',
    childUnit: 'Addis Ababa Central Hub',
    ownerUnit: 'Addis Ababa Central Hub',
    createdBy: 'Dawit Bekele',
    createdByRole: 'Manager',
    weightPct: 10,
    targetValue: 94,
    unitMeasure: '%',
    notes: 'Submitted to Planning Directorate for methodology verification.',
    createdAt: new Date(Date.now() - 1000 * 60 * 60 * 96).toISOString(),
    updatedAt: new Date(Date.now() - 1000 * 60 * 60 * 2).toISOString(),
    submittedAt: new Date(Date.now() - 1000 * 60 * 60 * 8).toISOString(),
  },
  {
    id: 'drf-seed-4',
    code: 'IND-08-DRF',
    title: 'Complete Automated Telemetry Alerting Rollout',
    kind: 'GOAL_NODE',
    status: 'DRAFT',
    perspective: 'LEARNING_GROWTH',
    parentPlan: 'FY2025-26-BSC',
    objectiveCode: 'SO-L1',
    childUnit: 'Network Infrastructure Team',
    ownerUnit: 'Network Infrastructure Team',
    createdBy: 'Bereket Alemu',
    createdByRole: 'Manager',
    weightPct: null,
    targetValue: null,
    targetLabel: '',
    notes: 'Draft individual goal awaiting supervisor weight allocation.',
    createdAt: new Date(Date.now() - 1000 * 60 * 60 * 20).toISOString(),
    updatedAt: new Date(Date.now() - 1000 * 60 * 60 * 1).toISOString(),
  },
];

export function loadDrafts(): CascadeDraftRecord[] {
  try {
    const raw = window.localStorage.getItem(DRAFTS_STORAGE_KEY);
    if (!raw) {
      window.localStorage.setItem(DRAFTS_STORAGE_KEY, JSON.stringify(SEED_DRAFTS));
      return SEED_DRAFTS;
    }
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? (parsed as CascadeDraftRecord[]) : SEED_DRAFTS;
  } catch {
    return SEED_DRAFTS;
  }
}

export function saveDrafts(list: CascadeDraftRecord[]): void {
  try {
    window.localStorage.setItem(DRAFTS_STORAGE_KEY, JSON.stringify(list));
  } catch {
    // Ignore storage quota issues.
  }
}

export function upsertDraft(record: CascadeDraftRecord): CascadeDraftRecord[] {
  const existing = loadDrafts();
  const idx = existing.findIndex((d) => d.id === record.id);
  const stamped = { ...record, updatedAt: new Date().toISOString() };
  const next =
    idx >= 0
      ? existing.map((d, i) => (i === idx ? stamped : d))
      : [stamped, ...existing];
  saveDrafts(next);
  return next;
}

export function deleteDraftById(id: string): CascadeDraftRecord[] {
  const next = loadDrafts().filter((d) => d.id !== id);
  saveDrafts(next);
  return next;
}

/**
 * Computes missing mandatory submission fields so drafts can be saved partially
 * while showing clear readiness guidance before formal submission.
 */
export function getDraftMissingFields(draft: Partial<CascadeDraftRecord>): string[] {
  const missing: string[] = [];
  if (!draft.code?.trim()) missing.push('Code');
  if (!draft.title?.trim()) missing.push('Title / Statement');
  if (!draft.perspective || !normalizePerspective(draft.perspective)) missing.push('BSC Perspective');
  if (draft.kind === 'CASCADE_LINK') {
    if (!draft.parentPlan?.trim()) missing.push('Parent Plan');
    if (!draft.objectiveCode?.trim()) missing.push('Objective Code');
    if (!draft.childUnit?.trim()) missing.push('Subordinate Unit');
    if (draft.weightPct == null || Number(draft.weightPct) <= 0) missing.push('Weight % (> 0)');
    if (draft.targetValue == null || Number.isNaN(Number(draft.targetValue))) missing.push('Target Value');
  } else if (draft.kind === 'KPI') {
    if (!draft.objectiveCode?.trim()) missing.push('Linked Objective');
    if (!draft.unitMeasure?.trim()) missing.push('Unit of Measure');
    if (draft.weightPct == null || Number(draft.weightPct) <= 0) missing.push('Weight % (> 0)');
    if (draft.targetValue == null || Number.isNaN(Number(draft.targetValue))) missing.push('Target Value');
  } else if (draft.kind === 'OBJECTIVE') {
    if (!draft.ownerUnit?.trim()) missing.push('Owner Unit');
    if (draft.weightPct == null || Number(draft.weightPct) <= 0) missing.push('Weight % (> 0)');
  } else if (draft.kind === 'GOAL_NODE') {
    if (!draft.childUnit?.trim() && !draft.ownerUnit?.trim()) missing.push('Owner Unit / Tier');
    if (!draft.targetLabel?.trim() && draft.targetValue == null) missing.push('Target');
    if (draft.weightPct == null || Number(draft.weightPct) <= 0) missing.push('Weight % (> 0)');
  }
  return missing;
}

/**
 * Full strict validation executed ONLY on formal Submit (never on Save as Draft).
 */
export function validateDraftForSubmission(draft: CascadeDraftRecord): {
  valid: boolean;
  errors: string[];
} {
  const errors = getDraftMissingFields(draft);
  if (draft.perspective) {
    const pv = validatePerspectiveAssociation(
      draft.kind === 'KPI' ? 'KPI' : 'OBJECTIVE',
      { perspective: draft.perspective, objectiveCode: draft.objectiveCode }
    );
    if (!pv.valid && pv.error) {
      errors.push(pv.error);
    }
  }
  if (draft.weightPct != null && (Number(draft.weightPct) < 0 || Number(draft.weightPct) > 100)) {
    errors.push('Weight % must be between 0 and 100.');
  }
  return { valid: errors.length === 0, errors };
}

/**
 * Authorization scoping: controls which drafts a user may view, edit, delete, or approve.
 */
export function canUserViewDraft(
  draft: CascadeDraftRecord,
  role: UserRole,
  userName: string,
  userUnit: string
): boolean {
  if (role === 'SystemAdmin' || role === 'PlanningDirector' || role === 'DirectorGeneral') {
    return true;
  }
  if (role === 'Auditor') {
    return draft.status !== 'DRAFT';
  }
  if (role === 'BranchManager' || role === 'Manager') {
    return (
      draft.createdBy === userName ||
      draft.ownerUnit.toLowerCase() === userUnit.toLowerCase() ||
      draft.childUnit.toLowerCase() === userUnit.toLowerCase() ||
      draft.createdByRole === 'Manager' ||
      draft.createdByRole === 'BranchManager'
    );
  }
  return draft.createdBy === userName;
}

export function canUserEditDraft(
  draft: CascadeDraftRecord,
  role: UserRole,
  userName: string
): boolean {
  if (role === 'Auditor') return false;
  if (draft.status !== 'DRAFT' && draft.status !== 'RETURNED' && draft.status !== 'REJECTED') {
    return false;
  }
  if (role === 'SystemAdmin' || role === 'PlanningDirector' || role === 'DirectorGeneral') {
    return true;
  }
  return draft.createdBy === userName || role === 'BranchManager' || role === 'Manager';
}

export function canUserApproveDraft(role: UserRole): boolean {
  return (
    role === 'SystemAdmin' ||
    role === 'PlanningDirector' ||
    role === 'DirectorGeneral' ||
    role === 'BranchManager'
  );
}
