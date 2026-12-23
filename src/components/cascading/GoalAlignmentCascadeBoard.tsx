import React, { useMemo, useState } from 'react';
import {
  ArrowDownRight,
  ArrowRight,
  Check,
  Edit3,
  Eye,
  FileEdit,
  GitBranch,
  Plus,
  RotateCcw,
  Search,
  Send,
  Trash2,
  XCircle,
} from 'lucide-react';
import { USER_PROFILE } from '../../data/epmsData';
import { upsertDraft } from '../../utils/draftStore';
import {
  BSC_PERSPECTIVES,
  HIERARCHY_TIERS,
  INITIAL_GOAL_ALIGNMENT_NODES,
  type BscPerspectiveName,
  type CascadedGoalNode,
  type GoalAlignmentTier,
} from '../../data/goalAlignmentData';
import { DevExpressExportToolbar } from '../ui/DevExpressExportToolbar';
import { DuplicateWarningBanner } from '../ui/DuplicateWarningBanner';
import {
  PERSPECTIVE_LABEL_MAP,
  findDuplicateObjectives,
  normalizePerspective,
  validateCascadePerspectiveMatch,
  type CanonicalPerspectiveCode,
  type DuplicateMatchItem,
} from '../../utils/perspectiveValidation';
import {
  ConfirmDialog,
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
} from '../ui/WorkspacePrimitives';

interface GoalAlignmentCascadeBoardProps {
  onNotify?: (msg: string, tone?: 'success' | 'warning' | 'error') => void;
}

export function GoalAlignmentCascadeBoard({ onNotify }: GoalAlignmentCascadeBoardProps) {
  const [nodes, setNodes] = useState<CascadedGoalNode[]>(INITIAL_GOAL_ALIGNMENT_NODES);
  const [selectedId, setSelectedId] = useState<string>('net-1');
  const [perspectiveFilter, setPerspectiveFilter] = useState<'ALL' | BscPerspectiveName>('ALL');
  const [tierFilter, setTierFilter] = useState<'ALL' | GoalAlignmentTier>('ALL');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [layoutMode, setLayoutMode] = useState<'board' | 'matrix'>('board');
  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);

  const [goalModal, setGoalModal] = useState<{
    mode: 'create' | 'edit' | 'cascade';
    item?: CascadedGoalNode;
  } | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<CascadedGoalNode | null>(null);

  const [form, setForm] = useState({
    code: '',
    tier: 'NETWORK_TEAM' as GoalAlignmentTier,
    perspective: 'Customer' as BscPerspectiveName,
    title: '',
    targetExample: '',
    actualExample: '',
    scorePct: 92,
    weightPct: 15,
    ownerUnit: 'Network Infrastructure Team',
    ownerPerson: 'Bereket Alemu (Network Lead)',
    linkedCompanyMeasure: 'Response Time',
    supportRationale: '',
    parentIds: [] as string[],
    approvalStatus: 'DRAFT' as CascadedGoalNode['approvalStatus'],
  });

  function pushToast(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
    onNotify?.(msg, tone);
  }

  const nodeMap = useMemo(() => {
    const map = new Map<string, CascadedGoalNode>();
    nodes.forEach((n) => map.set(n.id, n));
    return map;
  }, [nodes]);

  const selectedNode = useMemo(
    () => (selectedId ? nodeMap.get(selectedId) ?? null : null),
    [selectedId, nodeMap]
  );

  // Recursive upstream + downstream lineage trace from selectedNode
  const lineageTrace = useMemo(() => {
    const ancestors = new Set<string>();
    const descendants = new Set<string>();
    if (!selectedNode) {
      return { ancestors, descendants, activeSet: new Set<string>() };
    }

    const upQueue = [...selectedNode.parentIds];
    while (upQueue.length > 0) {
      const pid = upQueue.shift()!;
      if (ancestors.has(pid)) continue;
      ancestors.add(pid);
      const pNode = nodeMap.get(pid);
      if (pNode) upQueue.push(...pNode.parentIds);
    }

    const downQueue = [selectedNode.id];
    const visitedDown = new Set<string>([selectedNode.id]);
    while (downQueue.length > 0) {
      const cid = downQueue.shift()!;
      nodes.forEach((candidate) => {
        if (candidate.parentIds.includes(cid) && !visitedDown.has(candidate.id)) {
          visitedDown.add(candidate.id);
          descendants.add(candidate.id);
          downQueue.push(candidate.id);
        }
      });
    }

    const activeSet = new Set<string>([selectedNode.id, ...ancestors, ...descendants]);
    return { ancestors, descendants, activeSet };
  }, [selectedNode, nodeMap, nodes]);

  const filteredNodes = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return nodes.filter((n) => {
      if (perspectiveFilter !== 'ALL' && n.perspective !== perspectiveFilter) return false;
      if (tierFilter !== 'ALL' && n.tier !== tierFilter) return false;
      if (
        q &&
        !`${n.code} ${n.title} ${n.linkedCompanyMeasure} ${n.supportRationale} ${n.ownerUnit} ${n.ownerPerson}`
          .toLowerCase()
          .includes(q)
      ) {
        return false;
      }
      return true;
    });
  }, [nodes, perspectiveFilter, tierFilter, searchQuery]);

  const visibleTiers = useMemo(() => {
    if (tierFilter === 'ALL') return HIERARCHY_TIERS;
    return HIERARCHY_TIERS.filter((t) => t.id === tierFilter);
  }, [tierFilter]);

  function getNextTier(tier: GoalAlignmentTier): GoalAlignmentTier {
    const idx = HIERARCHY_TIERS.findIndex((t) => t.id === tier);
    if (idx < 0 || idx >= HIERARCHY_TIERS.length - 1) return 'INDIVIDUAL';
    return HIERARCHY_TIERS[idx + 1].id;
  }

  function getPrevTier(tier: GoalAlignmentTier): GoalAlignmentTier | null {
    const idx = HIERARCHY_TIERS.findIndex((t) => t.id === tier);
    if (idx <= 0) return null;
    return HIERARCHY_TIERS[idx - 1].id;
  }

  function openCreateModal(defaultTier: GoalAlignmentTier = 'ICT_DEPT') {
    const tierMeta = HIERARCHY_TIERS.find((t) => t.id === defaultTier)!;
    const prevTier = getPrevTier(defaultTier);
    const defaultParent = prevTier ? nodes.find((n) => n.tier === prevTier) : undefined;
    setForm({
      code: `${tierMeta.shortLabel.toUpperCase().replace(/\s+/g, '')}-${nodes.length + 1}`,
      tier: defaultTier,
      perspective: 'Customer',
      title: '',
      targetExample: '95%',
      actualExample: '90%',
      scorePct: 94.7,
      weightPct: 15,
      ownerUnit: tierMeta.label,
      ownerPerson: tierMeta.roleTitle,
      linkedCompanyMeasure: defaultParent?.linkedCompanyMeasure ?? 'Response Time',
      supportRationale: '',
      parentIds: defaultParent ? [defaultParent.id] : [],
      approvalStatus: 'DRAFT',
    });
    setGoalModal({ mode: 'create' });
  }

  function openCascadeDownModal(parent: CascadedGoalNode) {
    const nextTier = getNextTier(parent.tier);
    const tierMeta = HIERARCHY_TIERS.find((t) => t.id === nextTier)!;
    setForm({
      code: `${tierMeta.shortLabel.toUpperCase().replace(/\s+/g, '')}-${nodes.length + 1}`,
      tier: nextTier,
      perspective: parent.perspective,
      title: '',
      targetExample: parent.targetExample,
      actualExample: 'Pending',
      scorePct: parent.scorePct,
      weightPct: 15,
      ownerUnit: tierMeta.label,
      ownerPerson: nextTier === 'INDIVIDUAL' ? 'Abel Teshome (Network Engineer)' : tierMeta.roleTitle,
      linkedCompanyMeasure: parent.linkedCompanyMeasure,
      supportRationale: `Supports ${parent.code} (${parent.linkedCompanyMeasure})`,
      parentIds: [parent.id],
      approvalStatus: 'DRAFT',
    });
    setGoalModal({ mode: 'cascade', item: parent });
  }

  function openEditModal(item: CascadedGoalNode) {
    setForm({
      code: item.code,
      tier: item.tier,
      perspective: item.perspective,
      title: item.title,
      targetExample: item.targetExample,
      actualExample: item.actualExample,
      scorePct: item.scorePct,
      weightPct: item.weightPct,
      ownerUnit: item.ownerUnit,
      ownerPerson: item.ownerPerson,
      linkedCompanyMeasure: item.linkedCompanyMeasure,
      supportRationale: item.supportRationale,
      parentIds: [...item.parentIds],
      approvalStatus: item.approvalStatus,
    });
    setGoalModal({ mode: 'edit', item });
  }

  const prevTierForForm = getPrevTier(form.tier);
  const candidateParents = useMemo(() => {
    if (!prevTierForForm) return [];
    const formPersp = normalizePerspective(form.perspective);
    return nodes.filter(
      (n) =>
        n.tier === prevTierForForm &&
        (!formPersp || normalizePerspective(n.perspective) === formPersp)
    );
  }, [nodes, prevTierForForm, form.perspective]);

  const goalDuplicateCheck = useMemo(
    () =>
      findDuplicateObjectives(
        { code: form.code, title: form.title, perspective: form.perspective },
        nodes.map((n) => ({
          id: n.id,
          code: n.code,
          title: n.title,
          perspective: n.perspective,
          ownerUnit: n.ownerUnit,
          source: 'ALIGNMENT',
        })),
        goalModal?.mode === 'edit' ? goalModal.item?.id : null
      ),
    [form.code, form.title, form.perspective, goalModal, nodes]
  );

  function handleReuseAlignmentGoal(match: DuplicateMatchItem) {
    const existing = nodes.find(
      (n) => n.id === match.id || n.code.toUpperCase() === match.code.toUpperCase()
    );
    if (existing) {
      setGoalModal(null);
      setSelectedId(existing.id);
      pushToast(`Reusing existing goal ${existing.code} (${match.perspectiveLabel}).`, 'warning');
    }
  }

  function saveGoalAsDraft() {
    const code = form.code.trim() || `GOAL-DRF-${nodes.length + 1}`;
    const title = form.title.trim() || 'Untitled Cascaded Goal Draft';
    const refId = goalModal?.mode === 'edit' && goalModal.item ? goalModal.item.id : `goal-drf-${Date.now()}`;
    const draftNode: CascadedGoalNode = {
      id: refId,
      code,
      tier: form.tier,
      perspective: form.perspective,
      title,
      targetExample: form.targetExample.trim(),
      actualExample: form.actualExample.trim() || 'Pending',
      scorePct: Number(form.scorePct) || 0,
      weightPct: Number(form.weightPct) || 0,
      ownerUnit: form.ownerUnit.trim(),
      ownerPerson: form.ownerPerson.trim(),
      linkedCompanyMeasure: form.linkedCompanyMeasure.trim(),
      supportRationale: form.supportRationale.trim(),
      parentIds: form.parentIds,
      approvalStatus: 'DRAFT',
    };
    setNodes((prev) =>
      prev.some((n) => n.id === refId) ? prev.map((n) => (n.id === refId ? draftNode : n)) : [...prev, draftNode]
    );
    setSelectedId(draftNode.id);
    upsertDraft({
      id: `drf-${refId}`,
      code,
      title,
      kind: 'GOAL_NODE',
      status: 'DRAFT',
      perspective: normalizePerspective(form.perspective) ?? '',
      parentPlan: 'FY2025-26-BSC',
      objectiveCode: code,
      childUnit: form.ownerUnit.trim(),
      ownerUnit: form.ownerUnit.trim() || USER_PROFILE.unit,
      createdBy: USER_PROFILE.fullName,
      createdByRole: 'DirectorGeneral',
      weightPct: Number(form.weightPct) > 0 ? Number(form.weightPct) : null,
      targetValue: null,
      targetLabel: form.targetExample.trim(),
      notes: form.supportRationale.trim() || 'Saved as draft on 6-Tier Goal Alignment board.',
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      sourceRefId: refId,
    });
    setGoalModal(null);
    pushToast(`Saved goal "${code}" as Draft. Submit when all required fields are complete.`);
  }

  function submitGoalForm(e: React.FormEvent) {
    e.preventDefault();
    if (!form.code.trim() || !form.title.trim()) {
      pushToast('Goal Code and Objective Statement are required before submission. Use "Save as Draft" to save partial progress.', 'error');
      return;
    }
    if (!form.targetExample.trim()) {
      pushToast('Target is required before submitting. Save as Draft if target is pending.', 'error');
      return;
    }
    if (Number(form.weightPct) <= 0 || Number(form.weightPct) > 100) {
      pushToast('Weight % must be between 1 and 100 to submit.', 'error');
      return;
    }
    const selectedParent = form.parentIds[0] ? nodeMap.get(form.parentIds[0]) : undefined;
    const pv = validateCascadePerspectiveMatch(
      selectedParent?.perspective,
      form.perspective,
      form.code.trim()
    );
    if (!pv.valid) {
      pushToast(pv.error ?? 'Mandatory Balanced Scorecard perspective required.', 'error');
      return;
    }
    if (goalDuplicateCheck.hasExactDuplicate) {
      pushToast(
        `Duplicate goal prevented: reuse existing ${goalDuplicateCheck.matches[0]?.code} under ${pv.canonicalLabel}.`,
        'error'
      );
      return;
    }
    if (goalModal?.mode === 'edit' && goalModal.item) {
      const updatedId = goalModal.item.id;
      setNodes((prev) =>
        prev.map((n) =>
          n.id === updatedId
            ? {
                ...n,
                ...form,
                code: form.code.trim(),
                title: form.title.trim(),
                scorePct: Number(form.scorePct),
                weightPct: Number(form.weightPct),
                approvalStatus: 'SUBMITTED',
              }
            : n
        )
      );
      pushToast(`Submitted goal ${form.code.trim()} (${pv.canonicalLabel}) for review.`);
    } else {
      const created: CascadedGoalNode = {
        id: `goal-${Date.now()}`,
        code: form.code.trim(),
        tier: form.tier,
        perspective: form.perspective,
        title: form.title.trim(),
        targetExample: form.targetExample.trim(),
        actualExample: form.actualExample.trim() || 'In Progress',
        scorePct: Number(form.scorePct),
        weightPct: Number(form.weightPct),
        ownerUnit: form.ownerUnit.trim(),
        ownerPerson: form.ownerPerson.trim(),
        linkedCompanyMeasure: form.linkedCompanyMeasure.trim() || 'Enterprise BSC',
        supportRationale: form.supportRationale.trim() || 'Aligned to parent strategic objective.',
        parentIds: form.parentIds,
        approvalStatus: 'SUBMITTED',
      };
      setNodes((prev) => [...prev, created]);
      setSelectedId(created.id);
      pushToast(
        goalModal?.mode === 'cascade' && goalModal.item
          ? `Cascaded & submitted ${created.code} from ${goalModal.item.code} under ${pv.canonicalLabel}.`
          : `Submitted ${created.code} under ${pv.canonicalLabel} for review.`
      );
    }
    setGoalModal(null);
  }

  return (
    <div className="space-y-4">
      <ToastBanner
        message={toast?.msg ?? null}
        tone={toast?.tone ?? 'success'}
        onDismiss={() => setToast(null)}
      />

      {/* 6-Tier Cascading Logic Chain */}
      <Panel
        title="Hierarchical Goal Alignment Plan (Company → DG → DDG → ICT Department → Network Team → Individual)"
        subtitle="Select any objective below to trace its complete upstream strategy link and downstream operational execution."
        action={
          <div className="flex flex-wrap items-center gap-2">
            <div className="inline-flex items-center p-0.5 rounded-lg bg-slate-100 dark:bg-slate-800 border border-slate-200 dark:border-slate-700">
              <button
                type="button"
                onClick={() => setLayoutMode('board')}
                className={`px-2.5 py-1 text-xs font-medium rounded-md transition-colors whitespace-nowrap cursor-pointer ${
                  layoutMode === 'board'
                    ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
                }`}
              >
                6-Tier Cascade Board
              </button>
              <button
                type="button"
                onClick={() => setLayoutMode('matrix')}
                className={`px-2.5 py-1 text-xs font-medium rounded-md transition-colors whitespace-nowrap cursor-pointer ${
                  layoutMode === 'matrix'
                    ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
                }`}
              >
                Full Matrix Table
              </button>
            </div>
            <DevExpressExportToolbar
              defaultScope="cascade"
              cascadeNodes={filteredNodes}
              showPrint={false}
              onExported={(msg) => pushToast(msg)}
            />
            <PrimaryButton onClick={() => openCreateModal(tierFilter === 'ALL' ? 'ICT_DEPT' : tierFilter)}>
              <Plus className="w-3.5 h-3.5" />
              <span>Add Goal</span>
            </PrimaryButton>
          </div>
        }
      >
        {/* Step-by-step Tier Strip */}
        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-2.5 mb-4">
          {HIERARCHY_TIERS.map((tier, idx) => {
            const tierNodes = nodes.filter((n) => n.tier === tier.id);
            const avgScore =
              tierNodes.length > 0
                ? tierNodes.reduce((s, n) => s + n.scorePct, 0) / tierNodes.length
                : 0;
            const isSelectedTier = tierFilter === tier.id;
            return (
              <button
                key={tier.id}
                type="button"
                onClick={() => setTierFilter(isSelectedTier ? 'ALL' : tier.id)}
                className={`text-left p-3 rounded-lg border transition-colors cursor-pointer ${
                  isSelectedTier
                    ? 'border-[#16a34a] dark:border-emerald-400 bg-emerald-50/70 dark:bg-emerald-950/30'
                    : 'border-slate-200 dark:border-slate-800 bg-slate-50/60 dark:bg-[#0e151e] hover:border-slate-300 dark:hover:border-slate-700'
                }`}
              >
                <div className="flex items-center justify-between gap-1 text-[11px] font-medium text-slate-500 dark:text-slate-400">
                  <span className="tabular-nums">0{tier.step}. {tier.shortLabel}</span>
                  {idx < HIERARCHY_TIERS.length - 1 && (
                    <ArrowRight className="w-3 h-3 text-slate-400 hidden sm:inline shrink-0" />
                  )}
                </div>
                <div className="text-xs font-semibold text-slate-900 dark:text-slate-100 mt-1 truncate">
                  {tier.roleTitle}
                </div>
                <div className="flex items-center justify-between mt-2 text-[11px] tabular-nums">
                  <span className="text-slate-600 dark:text-slate-300 font-medium">
                    {tierNodes.length} goals
                  </span>
                  <ScoreValue value={avgScore} />
                </div>
              </button>
            );
          })}
        </div>

        {/* Perspective Segmented Filter + Search */}
        <div className="flex flex-wrap items-center justify-between gap-3 pb-4 mb-4 border-b border-slate-200 dark:border-slate-800">
          <div className="flex flex-wrap items-center gap-1 p-1 rounded-lg bg-slate-100 dark:bg-slate-800">
            <button
              type="button"
              onClick={() => setPerspectiveFilter('ALL')}
              className={`px-2.5 py-1.5 text-xs font-medium rounded-md transition-colors whitespace-nowrap cursor-pointer ${
                perspectiveFilter === 'ALL'
                  ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                  : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
              }`}
            >
              All Perspectives
            </button>
            {BSC_PERSPECTIVES.map((p) => (
              <button
                key={p}
                type="button"
                onClick={() => setPerspectiveFilter(p)}
                className={`px-2.5 py-1.5 text-xs font-medium rounded-md transition-colors whitespace-nowrap cursor-pointer ${
                  perspectiveFilter === p
                    ? 'bg-white dark:bg-[#131b26] text-slate-900 dark:text-slate-100 shadow-sm'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900'
                }`}
              >
                {p}
              </button>
            ))}
          </div>

          <div className="flex items-center gap-2">
            {(selectedId || tierFilter !== 'ALL' || perspectiveFilter !== 'ALL' || searchQuery) && (
              <button
                type="button"
                onClick={() => {
                  setTierFilter('ALL');
                  setPerspectiveFilter('ALL');
                  setSearchQuery('');
                  setSelectedId('');
                }}
                className="inline-flex items-center gap-1 px-2.5 py-1.5 text-xs font-medium text-slate-600 dark:text-slate-300 hover:text-slate-900 border border-slate-200 dark:border-slate-700 rounded-lg cursor-pointer whitespace-nowrap"
              >
                <RotateCcw className="w-3 h-3" />
                <span>Clear Trace &amp; Filters</span>
              </button>
            )}
            <div className="relative">
              <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2" />
              <input
                type="search"
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                placeholder="Filter objectives, measures, team…"
                className="pl-8 pr-3 py-1.5 text-xs rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0e151e] text-slate-800 dark:text-slate-100 w-64 focus:outline-none focus:border-[#16a34a]"
              />
            </div>
          </div>
        </div>

        {/* Lineage Trace Banner when a node is selected */}
        {selectedNode && (
          <div className="mb-4 px-3.5 py-2.5 rounded-lg border border-emerald-300 dark:border-emerald-800 bg-emerald-50/60 dark:bg-emerald-950/20 flex flex-wrap items-center justify-between gap-2 text-xs">
            <div className="flex items-center gap-2 text-slate-800 dark:text-slate-200 min-w-0">
              <GitBranch className="w-4 h-4 text-[#16a34a] dark:text-emerald-400 shrink-0" />
              <span className="font-semibold">Active Lineage Trace:</span>
              <span className="font-mono font-bold text-[#16a34a] dark:text-emerald-400">
                {selectedNode.code}
              </span>
              <span className="truncate">{selectedNode.title}</span>
              <span aria-hidden="true" className="text-slate-400">·</span>
              <span className="tabular-nums text-slate-600 dark:text-slate-300 whitespace-nowrap">
                {lineageTrace.ancestors.size} upstream · {lineageTrace.descendants.size} downstream
              </span>
            </div>
            <div className="flex items-center gap-2 shrink-0">
              {selectedNode.tier !== 'INDIVIDUAL' && (
                <button
                  type="button"
                  onClick={() => openCascadeDownModal(selectedNode)}
                  className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-semibold rounded bg-[#16a34a] text-white hover:bg-[#15803d] cursor-pointer whitespace-nowrap"
                >
                  <ArrowDownRight className="w-3.5 h-3.5" />
                  <span>Cascade to {HIERARCHY_TIERS.find((t) => t.id === getNextTier(selectedNode.tier))?.shortLabel}</span>
                </button>
              )}
            </div>
          </div>
        )}

        {layoutMode === 'board' ? (
          <div className="overflow-x-auto pb-2">
            <div
              className={`grid gap-3 ${
                visibleTiers.length === 1
                  ? 'grid-cols-1'
                  : 'min-w-[1160px] grid-cols-6'
              }`}
            >
              {visibleTiers.map((tier) => {
                const colNodes = filteredNodes.filter((n) => n.tier === tier.id);
                return (
                  <div
                    key={tier.id}
                    className="rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50/50 dark:bg-[#0d141d] flex flex-col"
                  >
                    <div className="px-3 py-2.5 border-b border-slate-200 dark:border-slate-800 flex items-center justify-between gap-2">
                      <div className="min-w-0">
                        <div className="text-[11px] font-semibold text-[#16a34a] dark:text-emerald-400 tabular-nums">
                          Level {tier.step} · {tier.shortLabel}
                        </div>
                        <div className="text-xs font-bold text-slate-900 dark:text-slate-100 truncate">
                          {tier.label}
                        </div>
                      </div>
                      <button
                        type="button"
                        onClick={() => openCreateModal(tier.id)}
                        title={`Add goal to ${tier.label}`}
                        className="p-1 rounded border border-slate-200 dark:border-slate-700 text-slate-500 hover:text-[#16a34a] hover:border-[#16a34a] cursor-pointer shrink-0"
                      >
                        <Plus className="w-3.5 h-3.5" />
                      </button>
                    </div>

                    <div className="p-2.5 space-y-2 flex-1 max-h-[540px] overflow-y-auto epms-scroll">
                      {colNodes.length === 0 ? (
                        <div className="text-xs text-slate-400 text-center py-6">
                          No matching goals
                        </div>
                      ) : (
                        colNodes.map((goal) => {
                          const isSelected = selectedId === goal.id;
                          const inTrace = lineageTrace.activeSet.has(goal.id);
                          const isDimmed = Boolean(selectedId) && !inTrace;
                          return (
                            <button
                              key={goal.id}
                              type="button"
                              onClick={() => setSelectedId(isSelected ? '' : goal.id)}
                              className={`w-full text-left p-2.5 rounded-lg border transition-all cursor-pointer ${
                                isSelected
                                  ? 'border-[#16a34a] dark:border-emerald-400 bg-emerald-50/80 dark:bg-emerald-950/35 ring-1 ring-[#16a34a]/30'
                                  : inTrace && selectedId
                                  ? 'border-emerald-400/70 dark:border-emerald-700 bg-white dark:bg-[#131b26]'
                                  : 'border-slate-200 dark:border-slate-800 bg-white dark:bg-[#131b26] hover:border-slate-300 dark:hover:border-slate-700'
                              } ${isDimmed ? 'opacity-45' : 'opacity-100'}`}
                            >
                              <div className="flex items-center justify-between gap-1.5 text-[11px]">
                                <span className="font-mono font-bold text-slate-700 dark:text-slate-200">
                                  {goal.code}
                                </span>
                                <ScoreValue value={goal.scorePct} />
                              </div>
                              <div className="text-xs font-semibold text-slate-900 dark:text-slate-100 mt-1 leading-snug">
                                {goal.title}
                              </div>
                              <div className="mt-2 pt-1.5 border-t border-slate-100 dark:border-slate-800/80 text-[11px] text-slate-500 dark:text-slate-400 space-y-0.5">
                                <div className="truncate">{goal.perspective}</div>
                                <div className="flex items-center justify-between gap-1 tabular-nums">
                                  <span className="truncate font-medium text-slate-700 dark:text-slate-300">
                                    Target: {goal.targetExample}
                                  </span>
                                  <span>{goal.weightPct}%</span>
                                </div>
                              </div>
                            </button>
                          );
                        })
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        ) : (
          <DataTable
            rows={filteredNodes}
            exportFilename="Hierarchical_Goal_Alignment_Matrix"
            searchPlaceholder="Search cascaded goals across all 6 tiers…"
            columns={[
              { key: 'code', label: 'Code', width: '80px' },
              {
                key: 'tier',
                label: 'Hierarchy Tier',
                render: (g) => HIERARCHY_TIERS.find((t) => t.id === g.tier)?.label ?? g.tier,
              },
              { key: 'perspective', label: 'Perspective' },
              { key: 'title', label: 'Objective' },
              { key: 'linkedCompanyMeasure', label: 'Linked Company Measure' },
              { key: 'targetExample', label: 'Target', align: 'right' },
              { key: 'weightPct', label: 'Wt %', align: 'right' },
              {
                key: 'scorePct',
                label: 'Score',
                align: 'right',
                render: (g) => <ScoreValue value={g.scorePct} />,
              },
              {
                key: 'approvalStatus',
                label: 'Status',
                render: (g) => <StatusText status={g.approvalStatus} />,
              },
              {
                key: 'id',
                label: 'Actions',
                render: (g) => (
                  <RowActions
                    onEdit={() => openEditModal(g)}
                    onDelete={() => setConfirmDelete(g)}
                    extra={
                      g.tier !== 'INDIVIDUAL' ? (
                        <button
                          type="button"
                          onClick={() => openCascadeDownModal(g)}
                          className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
                        >
                          <ArrowDownRight className="w-3 h-3" />
                          <span>Cascade</span>
                        </button>
                      ) : undefined
                    }
                  />
                ),
              },
            ]}
          />
        )}
      </Panel>

      {/* Selected Goal Lineage & Support Inspector */}
      {selectedNode && (
        <Panel
          title={`${selectedNode.code} — ${selectedNode.title}`}
          subtitle={`${HIERARCHY_TIERS.find((t) => t.id === selectedNode.tier)?.label} · ${selectedNode.perspective} · Owner: ${selectedNode.ownerPerson}`}
          action={
            <div className="flex flex-wrap items-center gap-2">
              <StatusText status={selectedNode.approvalStatus} />
              {(selectedNode.approvalStatus === 'DRAFT' || selectedNode.approvalStatus === 'RETURNED') && (
                <PrimaryButton
                  onClick={() => {
                    if (!selectedNode.title.trim() || !selectedNode.targetExample.trim() || selectedNode.weightPct <= 0) {
                      openEditModal(selectedNode);
                      pushToast('Complete Title, Target, and Weight % (> 0) before submitting.', 'warning');
                      return;
                    }
                    setNodes((prev) =>
                      prev.map((n) =>
                        n.id === selectedNode.id ? { ...n, approvalStatus: 'SUBMITTED' } : n
                      )
                    );
                    pushToast(`Submitted ${selectedNode.code} for review and approval.`);
                  }}
                >
                  <Send className="w-3.5 h-3.5" />
                  <span>Submit</span>
                </PrimaryButton>
              )}
              {selectedNode.approvalStatus === 'SUBMITTED' && (
                <SecondaryButton
                  onClick={() => {
                    setNodes((prev) =>
                      prev.map((n) =>
                        n.id === selectedNode.id ? { ...n, approvalStatus: 'UNDER_REVIEW' } : n
                      )
                    );
                    pushToast(`Moved ${selectedNode.code} to Under Review.`);
                  }}
                >
                  <Eye className="w-3.5 h-3.5" />
                  <span>Start Review</span>
                </SecondaryButton>
              )}
              {(selectedNode.approvalStatus === 'SUBMITTED' || selectedNode.approvalStatus === 'UNDER_REVIEW') && (
                <>
                  <PrimaryButton
                    onClick={() => {
                      setNodes((prev) =>
                        prev.map((n) =>
                          n.id === selectedNode.id ? { ...n, approvalStatus: 'APPROVED' } : n
                        )
                      );
                      pushToast(`Approved alignment for ${selectedNode.code}.`);
                    }}
                  >
                    <Check className="w-3.5 h-3.5" />
                    <span>Approve</span>
                  </PrimaryButton>
                  <SecondaryButton
                    onClick={() => {
                      setNodes((prev) =>
                        prev.map((n) =>
                          n.id === selectedNode.id ? { ...n, approvalStatus: 'RETURNED' } : n
                        )
                      );
                      pushToast(`Returned ${selectedNode.code} for revision.`, 'warning');
                    }}
                  >
                    <RotateCcw className="w-3.5 h-3.5" />
                    <span>Return</span>
                  </SecondaryButton>
                  <SecondaryButton
                    onClick={() => {
                      setNodes((prev) =>
                        prev.map((n) =>
                          n.id === selectedNode.id ? { ...n, approvalStatus: 'REJECTED' } : n
                        )
                      );
                      pushToast(`Rejected ${selectedNode.code}.`, 'warning');
                    }}
                  >
                    <XCircle className="w-3.5 h-3.5 text-rose-600" />
                    <span>Reject</span>
                  </SecondaryButton>
                </>
              )}
              {selectedNode.tier !== 'INDIVIDUAL' && (
                <SecondaryButton onClick={() => openCascadeDownModal(selectedNode)}>
                  <ArrowDownRight className="w-3.5 h-3.5" />
                  <span>Cascade Down</span>
                </SecondaryButton>
              )}
              <SecondaryButton onClick={() => openEditModal(selectedNode)}>
                <Edit3 className="w-3.5 h-3.5" />
                <span>Edit</span>
              </SecondaryButton>
              <SecondaryButton onClick={() => setConfirmDelete(selectedNode)}>
                <Trash2 className="w-3.5 h-3.5 text-rose-600" />
                <span>Delete</span>
              </SecondaryButton>
            </div>
          }
        >
          <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
            <div className="space-y-3 text-xs">
              <div className="grid grid-cols-2 gap-3">
                <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                  <div className="text-[11px] text-slate-500 dark:text-slate-400">Target Example</div>
                  <div className="font-semibold text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                    {selectedNode.targetExample}
                  </div>
                </div>
                <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
                  <div className="text-[11px] text-slate-500 dark:text-slate-400">Current Actual</div>
                  <div className="font-semibold text-slate-900 dark:text-slate-100 mt-0.5 tabular-nums">
                    {selectedNode.actualExample}
                  </div>
                </div>
              </div>
              <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 space-y-1.5">
                <div className="text-[11px] text-slate-500 dark:text-slate-400">
                  Linked Company Measure
                </div>
                <div className="font-semibold text-[#16a34a] dark:text-emerald-400">
                  {selectedNode.linkedCompanyMeasure}
                </div>
                <div className="text-[11px] text-slate-500 dark:text-slate-400 pt-1">
                  How It Supports Parent / Company
                </div>
                <div className="text-slate-700 dark:text-slate-300 leading-relaxed">
                  {selectedNode.supportRationale}
                </div>
              </div>
            </div>

            {/* Upstream Parents */}
            <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
              <div className="text-xs font-semibold text-slate-900 dark:text-slate-100 mb-2">
                Upstream Strategy Alignment ({lineageTrace.ancestors.size})
              </div>
              <div className="space-y-1.5 max-h-48 overflow-y-auto epms-scroll">
                {Array.from(lineageTrace.ancestors).length === 0 ? (
                  <div className="text-xs text-slate-500">Top-level Company Strategy objective.</div>
                ) : (
                  Array.from(lineageTrace.ancestors).map((aid) => {
                    const anc = nodeMap.get(aid);
                    if (!anc) return null;
                    return (
                      <button
                        key={anc.id}
                        type="button"
                        onClick={() => setSelectedId(anc.id)}
                        className="w-full text-left px-2.5 py-2 rounded border border-slate-200 dark:border-slate-800 hover:border-[#16a34a] text-xs cursor-pointer"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-mono font-semibold text-[#16a34a] dark:text-emerald-400">
                            {anc.code} · {HIERARCHY_TIERS.find((t) => t.id === anc.tier)?.shortLabel}
                          </span>
                          <ScoreValue value={anc.scorePct} />
                        </div>
                        <div className="text-slate-800 dark:text-slate-200 mt-0.5 truncate">
                          {anc.title}
                        </div>
                      </button>
                    );
                  })
                )}
              </div>
            </div>

            {/* Downstream Children */}
            <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800">
              <div className="text-xs font-semibold text-slate-900 dark:text-slate-100 mb-2">
                Downstream Cascaded Execution ({lineageTrace.descendants.size})
              </div>
              <div className="space-y-1.5 max-h-48 overflow-y-auto epms-scroll">
                {Array.from(lineageTrace.descendants).length === 0 ? (
                  <div className="text-xs text-slate-500">
                    Individual execution leaf goal (Network Engineer / Technician).
                  </div>
                ) : (
                  Array.from(lineageTrace.descendants).map((did) => {
                    const desc = nodeMap.get(did);
                    if (!desc) return null;
                    return (
                      <button
                        key={desc.id}
                        type="button"
                        onClick={() => setSelectedId(desc.id)}
                        className="w-full text-left px-2.5 py-2 rounded border border-slate-200 dark:border-slate-800 hover:border-[#16a34a] text-xs cursor-pointer"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-mono font-semibold text-[#16a34a] dark:text-emerald-400">
                            {desc.code} · {HIERARCHY_TIERS.find((t) => t.id === desc.tier)?.shortLabel}
                          </span>
                          <ScoreValue value={desc.scorePct} />
                        </div>
                        <div className="text-slate-800 dark:text-slate-200 mt-0.5 truncate">
                          {desc.title}
                        </div>
                      </button>
                    );
                  })
                )}
              </div>
            </div>
          </div>
        </Panel>
      )}

      {/* Create / Edit / Cascade Modal */}
      <ModalDialog
        open={!!goalModal}
        title={
          goalModal?.mode === 'edit'
            ? `Edit Goal — ${goalModal.item?.code}`
            : goalModal?.mode === 'cascade'
            ? `Cascade Down from ${goalModal.item?.code}`
            : 'Add Hierarchical Goal'
        }
        onClose={() => setGoalModal(null)}
      >
        <form onSubmit={submitGoalForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <FormField label="Goal Code">
              <input
                className={INPUT_CLS}
                value={form.code}
                onChange={(e) => setForm((f) => ({ ...f, code: e.target.value }))}
              />
            </FormField>
            <FormField label="Hierarchy Tier" required>
              <select
                className={INPUT_CLS}
                value={form.tier}
                onChange={(e) =>
                  setForm((f) => ({ ...f, tier: e.target.value as GoalAlignmentTier, parentIds: [] }))
                }
              >
                {HIERARCHY_TIERS.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.step}. {t.label}
                  </option>
                ))}
              </select>
            </FormField>
            <FormField label="BSC Perspective" required>
              <select
                className={INPUT_CLS}
                required
                disabled={goalModal?.mode === 'cascade'}
                value={form.perspective}
                onChange={(e) => {
                  const nextPersp = e.target.value as BscPerspectiveName;
                  const nextCanonical: CanonicalPerspectiveCode | null = normalizePerspective(nextPersp);
                  const keepParent =
                    form.parentIds[0] &&
                    normalizePerspective(nodeMap.get(form.parentIds[0])?.perspective) === nextCanonical;
                  setForm((f) => ({
                    ...f,
                    perspective: nextPersp,
                    parentIds: keepParent ? f.parentIds : [],
                  }));
                }}
              >
                {BSC_PERSPECTIVES.map((p) => {
                  const c = normalizePerspective(p);
                  return (
                    <option key={p} value={p}>
                      {c ? PERSPECTIVE_LABEL_MAP[c] : p}
                    </option>
                  );
                })}
              </select>
            </FormField>
          </div>

          <DuplicateWarningBanner
            entityLabel="Objective"
            result={goalDuplicateCheck}
            onReuse={handleReuseAlignmentGoal}
            reuseLabel="Reuse Existing"
          />

          <FormField label="Objective / Goal Statement">
            <input
              className={INPUT_CLS}
              value={form.title}
              onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))}
              placeholder="e.g. Maintain core SD-WAN uptime >= 99.6%"
            />
          </FormField>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
            <FormField label="Target">
              <input
                className={INPUT_CLS}
                value={form.targetExample}
                onChange={(e) => setForm((f) => ({ ...f, targetExample: e.target.value }))}
              />
            </FormField>
            <FormField label="Current Actual">
              <input
                className={INPUT_CLS}
                value={form.actualExample}
                onChange={(e) => setForm((f) => ({ ...f, actualExample: e.target.value }))}
              />
            </FormField>
            <FormField label="Score %">
              <input
                type="number"
                step="0.1"
                className={INPUT_CLS}
                value={form.scorePct}
                onChange={(e) => setForm((f) => ({ ...f, scorePct: Number(e.target.value) }))}
              />
            </FormField>
            <FormField label="Weight %">
              <input
                type="number"
                className={INPUT_CLS}
                value={form.weightPct}
                onChange={(e) => setForm((f) => ({ ...f, weightPct: Number(e.target.value) }))}
              />
            </FormField>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Linked Company Measure">
              <input
                className={INPUT_CLS}
                value={form.linkedCompanyMeasure}
                onChange={(e) => setForm((f) => ({ ...f, linkedCompanyMeasure: e.target.value }))}
              />
            </FormField>
            <FormField label="Owner">
              <input
                className={INPUT_CLS}
                value={form.ownerPerson}
                onChange={(e) => setForm((f) => ({ ...f, ownerPerson: e.target.value }))}
              />
            </FormField>
          </div>

          {candidateParents.length > 0 && (
            <FormField label={`Parent Goal (${HIERARCHY_TIERS.find((t) => t.id === prevTierForForm)?.shortLabel})`}>
              <select
                className={INPUT_CLS}
                value={form.parentIds[0] ?? ''}
                onChange={(e) =>
                  setForm((f) => ({ ...f, parentIds: e.target.value ? [e.target.value] : [] }))
                }
              >
                <option value="">— Select parent goal —</option>
                {candidateParents.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code} — {p.title}
                  </option>
                ))}
              </select>
            </FormField>
          )}

          <FormField label="How It Supports Parent / Company">
            <textarea
              rows={2}
              className={INPUT_CLS}
              value={form.supportRationale}
              onChange={(e) => setForm((f) => ({ ...f, supportRationale: e.target.value }))}
            />
          </FormField>

          <div className="flex flex-wrap items-center justify-between gap-2 pt-2">
            <span className="text-[11px] text-slate-500 dark:text-slate-400">
              Save incomplete goals as Draft. Strict validation runs on Submit.
            </span>
            <div className="flex items-center gap-2">
              <SecondaryButton onClick={() => setGoalModal(null)}>Cancel</SecondaryButton>
              <SecondaryButton onClick={saveGoalAsDraft}>
                <FileEdit className="w-3.5 h-3.5" />
                <span>Save as Draft</span>
              </SecondaryButton>
              <PrimaryButton type="submit" disabled={!normalizePerspective(form.perspective) || goalDuplicateCheck.hasExactDuplicate}>
                <Send className="w-3.5 h-3.5" />
                <span>{goalModal?.mode === 'cascade' ? 'Cascade & Submit' : 'Save & Submit'}</span>
              </PrimaryButton>
            </div>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={!!confirmDelete}
        title={confirmDelete ? `Delete Goal ${confirmDelete.code}` : ''}
        message={confirmDelete ? `Remove "${confirmDelete.title}" from the goal alignment hierarchy?` : ''}
        onCancel={() => setConfirmDelete(null)}
        onConfirm={() => {
          if (!confirmDelete) return;
          setNodes((prev) =>
            prev
              .filter((x) => x.id !== confirmDelete.id)
              .map((x) => ({
                ...x,
                parentIds: x.parentIds.filter((pid) => pid !== confirmDelete.id),
              }))
          );
          if (selectedId === confirmDelete.id) setSelectedId('');
          pushToast(`Removed ${confirmDelete.code} from goal alignment hierarchy.`);
          setConfirmDelete(null);
        }}
      />
    </div>
  );
}
