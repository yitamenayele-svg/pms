import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ArrowDown,
  ArrowUp,
  Briefcase,
  CalendarRange,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Clock3,
  Copy,
  Download,
  Edit3,
  FileText,
  FolderKanban,
  GanttChart,
  GitFork,
  Globe,
  GripVertical,
  History,
  Info,
  Layers,
  ListChecks,
  Lock,
  Plus,
  Printer,
  Redo2,
  Save,
  Scale,
  Search,
  Settings,
  Sliders,
  Target,
  Trash2,
  Undo2,
  UserCheck,
  AlertTriangle,
} from 'lucide-react';
import type { UserRole } from '../types/epms';
import { EXECUTIVE_DATASETS, PLANNING_CYCLES } from '../data/epmsData';
import { KPI_CATALOGUE, ORG_UNITS, STRATEGIC_OBJECTIVES } from '../data/epmsViewsData';
import {
  BSC_PERSPECTIVES,
  HIERARCHY_TIERS,
  INITIAL_GOAL_ALIGNMENT_NODES,
} from '../data/goalAlignmentData';
import { ModalDialog, Panel, StatusText, exportRowsToCsv } from '../components/ui/WorkspacePrimitives';
import { DuplicateWarningBanner } from '../components/ui/DuplicateWarningBanner';
import {
  CANONICAL_PERSPECTIVES,
  PERSPECTIVE_LABEL_MAP,
  findDuplicateKpis,
  findDuplicateObjectives,
  getPerspectiveMeta,
  normalizePerspective,
  validatePerspectiveAssociation,
  validatePerspectiveTree,
  type CanonicalPerspectiveCode,
  type DuplicateCheckResult,
  type DuplicateMatchItem,
} from '../utils/perspectiveValidation';

export type NodeType = 'PLAN' | 'PERSPECTIVE' | 'OBJECTIVE' | 'KPI' | 'INITIATIVE';

export interface DesignerNode {
  id: string;
  parentId: string | null;
  type: NodeType;
  code: string;
  name: string;
  description: string;
  weightPct: number;
  order: number;
  ownerUnit: string;
  ownerPerson: string;
  status: 'DRAFT' | 'SUBMITTED' | 'UNDER_REVIEW' | 'APPROVED' | 'ACTIVE' | 'CLOSED' | 'ON_TRACK' | 'AT_RISK' | 'RETURNED' | 'REJECTED';
  startDate: string;
  endDate: string;
  inherited?: boolean;
  // KPI / Plan settings metadata
  kpiType?: 'HIGHER_IS_BETTER' | 'LOWER_IS_BETTER' | 'EXACT_TARGET' | 'MILESTONE_BASED' | 'BINARY_COMPLETION';
  accumulation?: 'PERIOD_RATE' | 'CUMULATIVE_SUM' | 'POINT_IN_TIME' | 'WEIGHTED_AVERAGE';
  frequency?: 'DAILY' | 'WEEKLY' | 'MONTHLY' | 'QUARTERLY' | 'ANNUAL';
  unitMeasure?: string;
  baseline?: number;
  annualTarget?: number;
  q1Target?: number;
  q2Target?: number;
  q3Target?: number;
  q4Target?: number;
  floorPct?: number;
  capPct?: number;
  dataSource?: string;
  evidenceRequired?: 'OPTIONAL' | 'MANDATORY';
  minVerification?: 'SELF' | 'MANAGER' | 'AUDITOR';
  formulaExpression?: string;
}

interface PlanBlueprint {
  cycleId: string;
  code: string;
  label: string;
  status: 'DRAFT' | 'ACTIVE' | 'CLOSED';
  calendar: 'ET' | 'GC';
  weightTolerancePct: number;
  nodes: DesignerNode[];
}

interface ChangeLogEntry {
  id: string;
  nodeId: string;
  code: string;
  event: string;
  actor: string;
  timestamp: string;
  detail: string;
}

interface ContextMenuState {
  x: number;
  y: number;
  node: DesignerNode;
}

type DetailTab = 'general' | 'objectives' | 'kpis' | 'settings';
type GanttScale = 'year' | 'quarter' | 'month' | 'day';

const PEOPLE_POOL = [
  'Yitamen Ayele',
  'Selamawit Tadesse',
  'Tigist Hailu',
  'Yohannes Kebede',
  'Abebe Bikila',
  'Dawit Bekele',
  'Mulugeta Assefa',
  'Biniyam Tesfaye',
];

function buildInitialPlans(): Record<string, PlanBlueprint> {
  const cyc2026 = PLANNING_CYCLES[0];
  const perspectives = EXECUTIVE_DATASETS['cyc-2026:ALL'].perspectives;
  const planId = 'plan-cyc-2026';

  const nodes: DesignerNode[] = [
    {
      id: planId,
      parentId: null,
      type: 'PLAN',
      code: cyc2026.code,
      name: cyc2026.label,
      description: 'Enterprise Balanced Scorecard cascading across HQ Directorates and 19 Regional Pharmaceutical Supply Hubs.',
      weightPct: 100,
      order: 1,
      ownerUnit: cyc2026.ownerUnit,
      ownerPerson: 'Yitamen Ayele',
      status: 'ACTIVE',
      startDate: cyc2026.startDate,
      endDate: cyc2026.endDate,
    },
  ];

  const perspIdByName: Record<string, string> = {};
  perspectives.forEach((p, idx) => {
    const pid = `persp-${p.id}`;
    perspIdByName[p.name] = pid;
    nodes.push({
      id: pid,
      parentId: planId,
      type: 'PERSPECTIVE',
      code: p.code,
      name: p.name,
      description: `${p.name} Balanced Scorecard strategic dimension (${p.kpiLines} KPI lines).`,
      weightPct: p.weightPct,
      order: idx + 1,
      ownerUnit: cyc2026.ownerUnit,
      ownerPerson: 'Planning & M&E Directorate',
      status: 'ACTIVE',
      startDate: cyc2026.startDate,
      endDate: cyc2026.endDate,
    });
  });

  const objIdByCode: Record<string, string> = {};
  STRATEGIC_OBJECTIVES.forEach((obj, idx) => {
    const oid = `obj-${obj.id}`;
    objIdByCode[obj.code] = oid;
    nodes.push({
      id: oid,
      parentId: perspIdByName[obj.perspective] ?? planId,
      type: 'OBJECTIVE',
      code: obj.code,
      name: obj.title,
      description: `Corporate strategic objective anchored to ${obj.ownerUnit}.`,
      weightPct: obj.weightPct,
      order: idx + 1,
      ownerUnit: obj.ownerUnit,
      ownerPerson: PEOPLE_POOL[idx % PEOPLE_POOL.length],
      status: obj.status,
      startDate: idx % 2 === 0 ? '2025-07-08' : '2025-09-01',
      endDate: idx % 3 === 0 ? '2026-06-15' : '2026-07-07',
    });
  });

  KPI_CATALOGUE.forEach((k, idx) => {
    const parentObjId = objIdByCode[k.objectiveCode] ?? `obj-${STRATEGIC_OBJECTIVES[0].id}`;
    const siblings = KPI_CATALOGUE.filter((x) => x.objectiveCode === k.objectiveCode);
    const localWeight = siblings.length === 1 ? 100 : Math.round((100 / siblings.length) * 10) / 10;
    nodes.push({
      id: `kpi-${k.id}`,
      parentId: parentObjId,
      type: 'KPI',
      code: k.code,
      name: k.name,
      description: `${k.perspective} measure tracked ${k.frequency.toLowerCase()} via ERP/HCMIS feed.`,
      weightPct: localWeight,
      order: idx + 1,
      ownerUnit: STRATEGIC_OBJECTIVES.find((o) => o.code === k.objectiveCode)?.ownerUnit ?? 'EPSS Headquarters',
      ownerPerson: PEOPLE_POOL[(idx + 2) % PEOPLE_POOL.length],
      status: k.status,
      startDate: idx % 2 === 0 ? '2025-07-08' : '2025-08-15',
      endDate: idx % 2 === 0 ? '2026-06-30' : '2026-07-07',
      kpiType: k.polarity === 'LOWER_BETTER' ? 'LOWER_IS_BETTER' : 'HIGHER_IS_BETTER',
      accumulation: k.frequency === 'MONTHLY' ? 'PERIOD_RATE' : 'POINT_IN_TIME',
      frequency: k.frequency,
      unitMeasure: k.unitMeasure,
      baseline: k.baseline,
      annualTarget: k.target,
      q1Target: Number((k.baseline + (k.target - k.baseline) * 0.25).toFixed(1)),
      q2Target: Number((k.baseline + (k.target - k.baseline) * 0.5).toFixed(1)),
      q3Target: Number((k.baseline + (k.target - k.baseline) * 0.75).toFixed(1)),
      q4Target: k.target,
      floorPct: 0,
      capPct: 120,
      dataSource: 'HCMIS / IFMIS Telemetry',
      evidenceRequired: 'MANDATORY',
      minVerification: 'MANAGER',
      formulaExpression:
        k.polarity === 'LOWER_BETTER' ? '(Target / Actual) * 100' : '(Actual / Target) * 100',
    });
  });

  // Supporting Initiatives
  nodes.push(
    {
      id: 'init-1',
      parentId: objIdByCode['SO-L1'] ?? planId,
      type: 'INITIATIVE',
      code: 'INI-01',
      name: '19-Hub Real-Time HCMIS Cloud Rollout',
      description: 'Deploy automated warehouse & cold-chain telemetry integration across all regional hubs.',
      weightPct: 100,
      order: 10,
      ownerUnit: 'HCMIS & Digital Ops',
      ownerPerson: 'Yohannes Kebede',
      status: 'IN_PROGRESS' as DesignerNode['status'],
      startDate: '2025-07-15',
      endDate: '2026-04-30',
    },
    {
      id: 'init-2',
      parentId: objIdByCode['SO-P2'] ?? planId,
      type: 'INITIATIVE',
      code: 'INI-02',
      name: 'Solar Backup & Vaccine Fleet Cold-Room Upgrade',
      description: 'Retrofit backup generators and IoT temperature probes at Hawassa and Mekelle depots.',
      weightPct: 100,
      order: 11,
      ownerUnit: 'Fleet & Cold-Chain Dist.',
      ownerPerson: 'Dawit Bekele',
      status: 'AT_RISK',
      startDate: '2025-08-01',
      endDate: '2026-05-20',
    }
  );

  // Secondary 5-Year Strategic Plan
  const strat = PLANNING_CYCLES[2];
  const stratNodes: DesignerNode[] = [
    {
      id: 'plan-cyc-5yr',
      parentId: null,
      type: 'PLAN',
      code: strat.code,
      name: strat.label,
      description: 'Five-year transformation roadmap toward national pharmaceutical resilience.',
      weightPct: 100,
      order: 1,
      ownerUnit: strat.ownerUnit,
      ownerPerson: 'Yitamen Ayele',
      status: 'ACTIVE',
      startDate: strat.startDate,
      endDate: strat.endDate,
    },
    {
      id: 'persp-5y-cust',
      parentId: 'plan-cyc-5yr',
      type: 'PERSPECTIVE',
      code: 'CUST',
      name: 'Customer & Health Impact',
      description: 'National essential medicines security & health facility SLA.',
      weightPct: 40,
      order: 1,
      ownerUnit: 'Procurement & Tender',
      ownerPerson: 'Selamawit Tadesse',
      status: 'ACTIVE',
      startDate: '2025-01-01',
      endDate: '2029-12-31',
    },
    {
      id: 'persp-5y-proc',
      parentId: 'plan-cyc-5yr',
      type: 'PERSPECTIVE',
      code: 'PROC',
      name: 'Supply Process & Cold-Chain',
      description: 'Automated replenishment and zero-excursion distribution network.',
      weightPct: 35,
      order: 2,
      ownerUnit: 'Fleet & Cold-Chain Dist.',
      ownerPerson: 'Dawit Bekele',
      status: 'ACTIVE',
      startDate: '2025-01-01',
      endDate: '2029-12-31',
    },
    {
      id: 'persp-5y-fin',
      parentId: 'plan-cyc-5yr',
      type: 'PERSPECTIVE',
      code: 'FIN',
      name: 'Financial Sustainability',
      description: 'Revolving Drug Fund capital growth & cost efficiency.',
      weightPct: 25,
      order: 3,
      ownerUnit: 'Finance & Accounts',
      ownerPerson: 'Abebe Bikila',
      status: 'ACTIVE',
      startDate: '2025-01-01',
      endDate: '2029-12-31',
    },
    {
      id: 'obj-5y-1',
      parentId: 'persp-5y-cust',
      type: 'OBJECTIVE',
      code: 'SO-2030-1',
      name: 'Achieve 98% Essential Medicine Availability Nationwide',
      description: 'Long-horizon availability mandate covering federal & regional tiers.',
      weightPct: 100,
      order: 1,
      ownerUnit: 'Procurement & Tender',
      ownerPerson: 'Selamawit Tadesse',
      status: 'ON_TRACK',
      startDate: '2025-01-01',
      endDate: '2029-12-31',
    },
    {
      id: 'kpi-5y-1',
      parentId: 'obj-5y-1',
      type: 'KPI',
      code: 'KPI-5Y-01',
      name: 'National Vital Tracer Line Availability (%)',
      description: '5-year strategic availability target.',
      weightPct: 100,
      order: 1,
      ownerUnit: 'Procurement & Tender',
      ownerPerson: 'Selamawit Tadesse',
      status: 'ON_TRACK',
      startDate: '2025-01-01',
      endDate: '2029-12-31',
      kpiType: 'HIGHER_IS_BETTER',
      accumulation: 'POINT_IN_TIME',
      frequency: 'ANNUAL',
      unitMeasure: '%',
      baseline: 86,
      annualTarget: 98,
      q1Target: 90,
      q2Target: 93,
      q3Target: 96,
      q4Target: 98,
      floorPct: 0,
      capPct: 120,
      dataSource: 'National Supply Chain Warehouse BI',
      evidenceRequired: 'MANDATORY',
      minVerification: 'AUDITOR',
      formulaExpression: '(Actual / Target) * 100',
    },
  ];

  // Closed Historical Plan
  const closed = PLANNING_CYCLES[1];
  const closedNodes: DesignerNode[] = [
    {
      id: 'plan-cyc-2025',
      parentId: null,
      type: 'PLAN',
      code: closed.code,
      name: closed.label,
      description: 'Archived closed fiscal cycle with immutable finalized snapshots.',
      weightPct: 100,
      order: 1,
      ownerUnit: closed.ownerUnit,
      ownerPerson: 'Yitamen Ayele',
      status: 'CLOSED',
      startDate: closed.startDate,
      endDate: closed.endDate,
    },
    {
      id: 'persp-25-cust',
      parentId: 'plan-cyc-2025',
      type: 'PERSPECTIVE',
      code: 'CUST',
      name: 'Customer & Health Impact',
      description: '2017 EFY Customer dimension.',
      weightPct: 100,
      order: 1,
      ownerUnit: closed.ownerUnit,
      ownerPerson: 'Planning & M&E Directorate',
      status: 'CLOSED',
      startDate: closed.startDate,
      endDate: closed.endDate,
    },
  ];

  return {
    'cyc-2026': {
      cycleId: 'cyc-2026',
      code: cyc2026.code,
      label: cyc2026.label,
      status: 'ACTIVE',
      calendar: 'ET',
      weightTolerancePct: 0.01,
      nodes,
    },
    'cyc-5yr': {
      cycleId: 'cyc-5yr',
      code: strat.code,
      label: strat.label,
      status: 'ACTIVE',
      calendar: 'GC',
      weightTolerancePct: 0.01,
      nodes: stratNodes,
    },
    'cyc-it-cascade': (() => {
      const itPlanId = 'plan-it-cascade';
      const itNodes: DesignerNode[] = [
        {
          id: itPlanId,
          parentId: null,
          type: 'PLAN',
          code: 'IT-BSC-ALIGN',
          name: 'Company → DG → DDG → ICT → Network → Individual Scorecard',
          description:
            '6-Tier Hierarchical Goal Alignment Plan cascading Company Balanced Scorecard targets down through DG, DDG, ICT Department, Network Team, and Individual Network Engineer KPIs.',
          weightPct: 100,
          order: 1,
          ownerUnit: 'Company Strategy · ICT Cascade',
          ownerPerson: 'Yitamen Ayele',
          status: 'ACTIVE',
          startDate: '2025-07-08',
          endDate: '2026-07-07',
        },
      ];

      const perspWeights = {
        Finance: 25,
        Customer: 35,
        'Internal Business Processes': 15,
        'Learning & Growth': 25,
      } as const;

      const perspNodeIds: Record<string, string> = {};
      BSC_PERSPECTIVES.forEach((pName, idx) => {
        const pid = `it-persp-${idx + 1}`;
        perspNodeIds[pName] = pid;
        itNodes.push({
          id: pid,
          parentId: itPlanId,
          type: 'PERSPECTIVE',
          code: `BSC-${idx + 1}`,
          name: pName,
          description: `${pName} perspective cascaded across all 6 organizational tiers.`,
          weightPct: perspWeights[pName],
          order: idx + 1,
          ownerUnit: 'Company Strategy',
          ownerPerson: 'Planning & M&E Directorate',
          status: 'ACTIVE',
          startDate: '2025-07-08',
          endDate: '2026-07-07',
        });
      });

      INITIAL_GOAL_ALIGNMENT_NODES.filter((g) => g.tier === 'COMPANY').forEach((co, idx) => {
        const coNodeId = `it-${co.id}`;
        itNodes.push({
          id: coNodeId,
          parentId: perspNodeIds[co.perspective] ?? itPlanId,
          type: 'OBJECTIVE',
          code: co.code,
          name: `${co.title} (Target: ${co.targetExample})`,
          description: co.supportRationale,
          weightPct: co.weightPct,
          order: idx + 1,
          ownerUnit: co.ownerUnit,
          ownerPerson: co.ownerPerson,
          status: co.scorePct >= 95 ? 'ON_TRACK' : 'ACTIVE',
          startDate: '2025-07-08',
          endDate: '2026-07-07',
        });
      });

      // Cascaded ICT, Network Team & Individual KPIs linked under parent Company / Network nodes (preserving canonical BSC perspective)
      INITIAL_GOAL_ALIGNMENT_NODES.filter((g) => g.tier !== 'COMPANY').forEach((g, idx) => {
        const tierLabel = HIERARCHY_TIERS.find((t) => t.id === g.tier)?.shortLabel ?? g.tier;
        const gCanonical = normalizePerspective(g.perspective);
        const rawParent = g.parentIds[0]
          ? INITIAL_GOAL_ALIGNMENT_NODES.find((p) => p.id === g.parentIds[0])
          : undefined;
        const samePerspParent =
          rawParent && normalizePerspective(rawParent.perspective) === gCanonical
            ? rawParent
            : undefined;
        const rootCompany = INITIAL_GOAL_ALIGNMENT_NODES.find(
          (c) =>
            c.tier === 'COMPANY' &&
            normalizePerspective(c.perspective) === gCanonical &&
            g.linkedCompanyMeasure
              .toLowerCase()
              .includes(
                c.title
                  .toLowerCase()
                  .replace('measure and increase ', '')
                  .replace('improve ', '')
                  .replace('increase ', '')
                  .trim()
              )
        ) ??
        INITIAL_GOAL_ALIGNMENT_NODES.find(
          (c) => c.tier === 'COMPANY' && normalizePerspective(c.perspective) === gCanonical
        );
        const parentNodeId = samePerspParent
          ? `it-${samePerspParent.id}`
          : rootCompany
          ? `it-${rootCompany.id}`
          : perspNodeIds[g.perspective] ?? itPlanId;

        itNodes.push({
          id: `it-${g.id}`,
          parentId: parentNodeId,
          type: g.tier === 'INDIVIDUAL' || g.tier === 'NETWORK_TEAM' ? 'KPI' : 'OBJECTIVE',
          code: g.code,
          name: `[${tierLabel}] ${g.title}`,
          description: `${g.supportRationale} · Linked Company Measure: ${g.linkedCompanyMeasure}`,
          weightPct: g.weightPct,
          order: idx + 20,
          ownerUnit: g.ownerUnit,
          ownerPerson: g.ownerPerson,
          status: g.scorePct >= 95 ? 'ON_TRACK' : 'ACTIVE',
          startDate: '2025-07-08',
          endDate: '2026-07-07',
          ...(g.tier === 'INDIVIDUAL' || g.tier === 'NETWORK_TEAM'
            ? {
                kpiType: 'HIGHER_IS_BETTER' as const,
                accumulation: 'PERIOD_RATE' as const,
                frequency: 'MONTHLY' as const,
                unitMeasure: '%',
                baseline: 85,
                annualTarget: 95,
                q1Target: 88,
                q2Target: 91,
                q3Target: 93,
                q4Target: 95,
                floorPct: 0,
                capPct: 120,
                dataSource: 'IT Service Desk / Network Telemetry',
                evidenceRequired: 'MANDATORY' as const,
                minVerification: 'MANAGER' as const,
                formulaExpression: '(Actual / Target) * 100',
              }
            : {}),
        });
      });

      return {
        cycleId: 'cyc-it-cascade',
        code: 'IT-BSC-ALIGN',
        label: '6-Tier Goal Alignment (Company → ICT → Network → Individual)',
        status: 'ACTIVE' as const,
        calendar: 'GC' as const,
        weightTolerancePct: 0.01,
        nodes: itNodes,
      };
    })(),
    'cyc-2025': {
      cycleId: 'cyc-2025',
      code: closed.code,
      label: closed.label,
      status: 'CLOSED',
      calendar: 'ET',
      weightTolerancePct: 0.01,
      nodes: closedNodes,
    },
  };
}

function getTypeStyle(type: NodeType): { label: string; cls: string; bar: string } {
  switch (type) {
    case 'PLAN':
      return {
        label: 'Plan',
        cls: 'bg-[#16a34a]/10 text-[#16a34a] dark:bg-teal-500/15 dark:text-teal-300 border-[#16a34a]/25',
        bar: 'bg-[#16a34a]',
      };
    case 'PERSPECTIVE':
      return {
        label: 'Perspective',
        cls: 'bg-blue-500/10 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300 border-blue-500/25',
        bar: 'bg-blue-600',
      };
    case 'OBJECTIVE':
      return {
        label: 'Objective',
        cls: 'bg-violet-500/10 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300 border-violet-500/25',
        bar: 'bg-violet-600',
      };
    case 'KPI':
      return {
        label: 'KPI',
        cls: 'bg-emerald-500/10 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300 border-emerald-500/25',
        bar: 'bg-emerald-600',
      };
    case 'INITIATIVE':
      return {
        label: 'Initiative',
        cls: 'bg-amber-500/10 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300 border-amber-500/25',
        bar: 'bg-amber-600',
      };
  }
}

export function PlanDesignerView({ role }: { role: UserRole }) {
  const [plans, setPlans] = useState<Record<string, PlanBlueprint>>(() => buildInitialPlans());
  const [activeCycleId, setActiveCycleId] = useState<string>('cyc-2026');
  const [expandedIds, setExpandedIds] = useState<Set<string>>(
    () => new Set(['plan-cyc-2026', 'persp-p-cust', 'persp-p-fin', 'persp-p-proc', 'persp-p-learn'])
  );
  const [selectedId, setSelectedId] = useState<string>('plan-cyc-2026');
  const [detailTab, setDetailTab] = useState<DetailTab>('general');
  const [treeSearch, setTreeSearch] = useState('');
  const [showGantt, setShowGantt] = useState(true);
  const [ganttScale, setGanttScale] = useState<GanttScale>('quarter');
  const [addMenuOpen, setAddMenuOpen] = useState(false);
  const [exportMenuOpen, setExportMenuOpen] = useState(false);
  const [contextMenu, setContextMenu] = useState<ContextMenuState | null>(null);
  const [dragNodeId, setDragNodeId] = useState<string | null>(null);
  const [dropTargetId, setDropTargetId] = useState<string | null>(null);

  // Undo / Redo Stacks
  const [undoStack, setUndoStack] = useState<DesignerNode[][]>([]);
  const [redoStack, setRedoStack] = useState<DesignerNode[][]>([]);
  const [toastMsg, setToastMsg] = useState<{ text: string; tone: 'ok' | 'warn' | 'err' } | null>(null);
  const [dirty, setDirty] = useState(false);
  const [historyLogs, setHistoryLogs] = useState<ChangeLogEntry[]>([
    {
      id: 'h-1',
      nodeId: 'plan-cyc-2026',
      code: 'FY2025-26-BSC',
      event: 'PLAN_ACTIVATED',
      actor: 'yitamen.ayele@epss.gov.et',
      timestamp: '2026-12-10 09:15',
      detail: 'Balanced Scorecard perspective weights validated at 100.0%.',
    },
  ]);

  // Modals
  const [addModal, setAddModal] = useState<{ type: NodeType; parentId: string | null } | null>(null);
  const [addForm, setAddForm] = useState({ code: '', name: '', perspective: '' as string, weightPct: '25', ownerUnit: ORG_UNITS[0].name, ownerPerson: PEOPLE_POOL[0], startDate: '2025-07-08', endDate: '2026-07-07', description: '' });
  const [saveAsOpen, setSaveAsOpen] = useState(false);
  const [saveAsForm, setSaveAsForm] = useState({ code: '', label: '' });
  const [quarterlyTargetNodeId, setQuarterlyTargetNodeId] = useState<string | null>(null);
  const [formulaModalNodeId, setFormulaModalNodeId] = useState<string | null>(null);
  const [weightModalNodeId, setWeightModalNodeId] = useState<string | null>(null);
  const [weightInput, setWeightInput] = useState('25');

  const addMenuRef = useRef<HTMLDivElement>(null);
  const exportMenuRef = useRef<HTMLDivElement>(null);

  const activePlan = plans[activeCycleId] ?? Object.values(plans)[0];
  const nodes = activePlan.nodes;
  const canConfigure = role === 'SystemAdmin' || role === 'PlanningDirector' || role === 'DirectorGeneral';
  const isClosedPlan = activePlan.status === 'CLOSED';
  const isEditable = canConfigure && !isClosedPlan;

  const selectedNode = useMemo(
    () => nodes.find((n) => n.id === selectedId) ?? nodes[0] ?? null,
    [nodes, selectedId]
  );

  // Form buffer synchronized with selected node
  const [draftNode, setDraftNode] = useState<DesignerNode | null>(null);
  useEffect(() => {
    setDraftNode(selectedNode ? { ...selectedNode } : null);
    setDirty(false);
  }, [selectedNode]);

  const notify = useCallback((text: string, tone: 'ok' | 'warn' | 'err' = 'ok') => {
    setToastMsg({ text, tone });
  }, []);

  useEffect(() => {
    if (!toastMsg) return;
    const t = setTimeout(() => setToastMsg(null), 3500);
    return () => clearTimeout(t);
  }, [toastMsg]);

  // Close menus on outside click
  useEffect(() => {
    function handleOutside(e: MouseEvent) {
      setContextMenu(null);
      if (addMenuRef.current && !addMenuRef.current.contains(e.target as Node)) setAddMenuOpen(false);
      if (exportMenuRef.current && !exportMenuRef.current.contains(e.target as Node)) setExportMenuOpen(false);
    }
    window.addEventListener('click', handleOutside);
    return () => window.removeEventListener('click', handleOutside);
  }, []);

  const commitNodesMutation = useCallback(
    (updater: (prev: DesignerNode[]) => DesignerNode[], eventName: string, targetNode?: DesignerNode, detailText?: string) => {
      setPlans((prevPlans) => {
        const cur = prevPlans[activeCycleId];
        if (!cur) return prevPlans;
        const snapshot = cur.nodes.map((n) => ({ ...n }));
        setUndoStack((u) => [...u.slice(-24), snapshot]);
        setRedoStack([]);
        const nextNodes = updater(snapshot);
        return {
          ...prevPlans,
          [activeCycleId]: { ...cur, nodes: nextNodes },
        };
      });
      setHistoryLogs((prev) => [
        {
          id: `h-${Date.now()}`,
          nodeId: targetNode?.id ?? activePlan.cycleId,
          code: targetNode?.code ?? activePlan.code,
          event: eventName,
          actor: 'yitamen.ayele@epss.gov.et',
          timestamp: new Date().toISOString().slice(0, 16).replace('T', ' '),
          detail: detailText ?? `${eventName} committed in designer.`,
        },
        ...prev,
      ]);
    },
    [activeCycleId, activePlan.code, activePlan.cycleId]
  );

  const handleUndo = useCallback(() => {
    if (!undoStack.length || !isEditable) return;
    const prevSnapshot = undoStack[undoStack.length - 1];
    setUndoStack((u) => u.slice(0, -1));
    setRedoStack((r) => [...r, nodes.map((n) => ({ ...n }))]);
    setPlans((p) => ({
      ...p,
      [activeCycleId]: { ...p[activeCycleId], nodes: prevSnapshot },
    }));
    notify('Reverted last change.', 'ok');
  }, [activeCycleId, isEditable, nodes, notify, undoStack]);

  const handleRedo = useCallback(() => {
    if (!redoStack.length || !isEditable) return;
    const nextSnapshot = redoStack[redoStack.length - 1];
    setRedoStack((r) => r.slice(0, -1));
    setUndoStack((u) => [...u, nodes.map((n) => ({ ...n }))]);
    setPlans((p) => ({
      ...p,
      [activeCycleId]: { ...p[activeCycleId], nodes: nextSnapshot },
    }));
    notify('Reapplied change.', 'ok');
  }, [activeCycleId, isEditable, nodes, notify, redoStack]);

  // Ctrl+Z / Ctrl+Y shortcuts
  useEffect(() => {
    function onKey(ev: KeyboardEvent) {
      const tag = (ev.target as HTMLElement)?.tagName;
      if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
      if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'z') {
        ev.preventDefault();
        if (ev.shiftKey) handleRedo();
        else handleUndo();
      } else if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'y') {
        ev.preventDefault();
        handleRedo();
      }
    }
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [handleRedo, handleUndo]);

  // Build visible flattened tree rows respecting expansion & search filter
  const visibleTreeRows = useMemo(() => {
    const query = treeSearch.trim().toLowerCase();
    const byParent = new Map<string | null, DesignerNode[]>();
    nodes.forEach((n) => {
      const list = byParent.get(n.parentId) ?? [];
      list.push(n);
      byParent.set(n.parentId, list);
    });
    byParent.forEach((list) => list.sort((a, b) => a.order - b.order));

    const matchSet = new Set<string>();
    if (query) {
      nodes.forEach((n) => {
        if (
          n.name.toLowerCase().includes(query) ||
          n.code.toLowerCase().includes(query) ||
          n.ownerUnit.toLowerCase().includes(query) ||
          n.ownerPerson.toLowerCase().includes(query)
        ) {
          let cur: DesignerNode | undefined = n;
          while (cur) {
            matchSet.add(cur.id);
            cur = nodes.find((x) => x.id === cur?.parentId);
          }
        }
      });
    }

    const result: Array<{ node: DesignerNode; depth: number; hasChildren: boolean }> = [];
    function walk(parentId: string | null, depth: number) {
      const children = byParent.get(parentId) ?? [];
      children.forEach((child) => {
        if (query && !matchSet.has(child.id)) return;
        const grandChildren = byParent.get(child.id) ?? [];
        const hasChildren = grandChildren.length > 0;
        result.push({ node: child, depth, hasChildren });
        if (hasChildren && (query || expandedIds.has(child.id))) {
          walk(child.id, depth + 1);
        }
      });
    }
    walk(null, 0);
    return result;
  }, [expandedIds, nodes, treeSearch]);

  // Weight validation summary across Perspectives, Objectives & KPIs
  const weightSummary = useMemo(() => {
    const issues: string[] = [];
    const tol = activePlan.weightTolerancePct;
    const persps = nodes.filter((n) => n.type === 'PERSPECTIVE');
    const pSum = persps.reduce((s, p) => s + p.weightPct, 0);
    if (persps.length > 0 && Math.abs(pSum - 100) > tol) {
      issues.push(`Perspectives total ${pSum.toFixed(1)}% (target 100%)`);
    }

    persps.forEach((p) => {
      const objs = nodes.filter((o) => o.type === 'OBJECTIVE' && o.parentId === p.id);
      const oSum = objs.reduce((s, o) => s + o.weightPct, 0);
      if (objs.length > 0 && Math.abs(oSum - p.weightPct) > tol && Math.abs(oSum - 100) > tol) {
        issues.push(`Objectives under ${p.code} sum to ${oSum.toFixed(1)}% (perspective ${p.weightPct}%)`);
      }
    });

    nodes
      .filter((n) => n.type === 'OBJECTIVE')
      .forEach((o) => {
        const kpis = nodes.filter((k) => k.type === 'KPI' && k.parentId === o.id);
        const kSum = kpis.reduce((s, k) => s + k.weightPct, 0);
        if (kpis.length > 0 && Math.abs(kSum - 100) > 0.5) {
          issues.push(`KPIs under ${o.code} sum to ${kSum.toFixed(1)}% (expected 100%)`);
        }
      });

    return { valid: issues.length === 0, pSum, issues };
  }, [activePlan.weightTolerancePct, nodes]);

  function toggleExpand(id: string) {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  function expandAll() {
    setExpandedIds(new Set(nodes.map((n) => n.id)));
  }

  function collapseAll() {
    const root = nodes.find((n) => n.type === 'PLAN');
    setExpandedIds(new Set(root ? [root.id] : []));
  }

  function autoRebalanceSiblings(levelType: NodeType, parentId: string | null) {
    if (!isEditable) return;
    commitNodesMutation(
      (prev) => {
        const siblings = prev.filter((n) => n.type === levelType && n.parentId === parentId);
        if (!siblings.length) return prev;
        const base = Math.floor((100 / siblings.length) * 10) / 10;
        let rem = 100;
        const weightMap = new Map<string, number>();
        siblings.forEach((s, idx) => {
          const w = idx === siblings.length - 1 ? Number(rem.toFixed(1)) : base;
          rem -= w;
          weightMap.set(s.id, w);
        });
        return prev.map((n) => (weightMap.has(n.id) ? { ...n, weightPct: weightMap.get(n.id)! } : n));
      },
      'WEIGHTS_REBALANCED',
      selectedNode ?? undefined,
      `Auto-rebalanced ${levelType} sibling weights to 100%.`
    );
    notify(`Balanced ${levelType.toLowerCase()} weights to 100%.`);
  }

  // Unified command handler shared across Top Toolbar, Context Menu & Tabs
  function execCommand(cmd: string, target?: DesignerNode | null) {
    const node = target ?? selectedNode;
    if (cmd === 'expand-all') {
      expandAll();
      return;
    }
    if (cmd === 'collapse-all') {
      collapseAll();
      return;
    }
    if (!node && !cmd.startsWith('add-')) return;

    if (cmd === 'view-details' && node) {
      setSelectedId(node.id);
      setDetailTab('general');
      return;
    }
    if (cmd === 'open-settings') {
      if (node) setSelectedId(node.id);
      setDetailTab('settings');
      return;
    }
    if (cmd === 'open-kpis-tab') {
      if (node) setSelectedId(node.id);
      setDetailTab('kpis');
      return;
    }
    if (cmd === 'modify' && node) {
      setSelectedId(node.id);
      setDetailTab('general');
      notify(`Editing ${node.code} in General panel.`);
      return;
    }
    if (cmd === 'assign-owner' && node) {
      setSelectedId(node.id);
      setDetailTab('general');
      notify(`Update Owner Unit / Responsible Person for ${node.code}.`);
      return;
    }
    if (cmd === 'configure-weight' && node) {
      if (!isEditable) return;
      setWeightModalNodeId(node.id);
      setWeightInput(String(node.weightPct));
      return;
    }
    if ((cmd === 'configure-quarterly-targets' || cmd === 'configure-annual-target') && node?.type === 'KPI') {
      setSelectedId(node.id);
      setQuarterlyTargetNodeId(node.id);
      return;
    }
    if ((cmd === 'configure-formula' || cmd === 'configure-measurement' || cmd === 'configure-evidence' || cmd === 'configure-data-source') && node?.type === 'KPI') {
      setSelectedId(node.id);
      setFormulaModalNodeId(node.id);
      return;
    }
    if ((cmd === 'move-up' || cmd === 'move-down') && node) {
      if (!isEditable || node.type === 'PLAN') return;
      commitNodesMutation(
        (prev) => {
          const siblings = prev
            .filter((s) => s.parentId === node.parentId && s.type === node.type)
            .sort((a, b) => a.order - b.order);
          const idx = siblings.findIndex((s) => s.id === node.id);
          const swapIdx = cmd === 'move-up' ? idx - 1 : idx + 1;
          if (idx < 0 || swapIdx < 0 || swapIdx >= siblings.length) return prev;
          const a = siblings[idx];
          const b = siblings[swapIdx];
          return prev.map((x) => {
            if (x.id === a.id) return { ...x, order: b.order };
            if (x.id === b.id) return { ...x, order: a.order };
            return x;
          });
        },
        cmd === 'move-up' ? 'MOVED_UP' : 'MOVED_DOWN',
        node
      );
      return;
    }
    if (cmd === 'clone' && node) {
      if (!canConfigure) return;
      if (node.type === 'PLAN') {
        const newCycleId = `cyc-${Date.now()}`;
        const clonedNodes = nodes.map((n) => ({
          ...n,
          id: `${newCycleId}-${n.id}`,
          parentId: n.parentId ? `${newCycleId}-${n.parentId}` : null,
          code: n.type === 'PLAN' ? `${n.code}-COPY` : n.code,
          name: n.type === 'PLAN' ? `${n.name} (Clone)` : n.name,
          status: 'DRAFT' as const,
        }));
        setPlans((p) => ({
          ...p,
          [newCycleId]: {
            ...activePlan,
            cycleId: newCycleId,
            code: `${activePlan.code}-COPY`,
            label: `${activePlan.label} (Clone)`,
            status: 'DRAFT',
            nodes: clonedNodes,
          },
        }));
        setActiveCycleId(newCycleId);
        setSelectedId(clonedNodes[0].id);
        setExpandedIds(new Set([clonedNodes[0].id]));
        notify(`Cloned full strategic plan into ${activePlan.code}-COPY.`);
        return;
      }
      if (!isEditable) return;
      const clonePrefix = `cln-${Date.now()}`;
      commitNodesMutation(
        (prev) => {
          const collected: DesignerNode[] = [];
          function cloneSubtree(src: DesignerNode, newParentId: string | null, isRootClone: boolean) {
            const newId = `${clonePrefix}-${src.id}`;
            collected.push({
              ...src,
              id: newId,
              parentId: newParentId,
              code: isRootClone ? `${src.code}-C` : `${src.code}-C`,
              name: isRootClone ? `${src.name} (Copy)` : src.name,
              weightPct: isRootClone && src.type === 'PERSPECTIVE' ? 0 : src.weightPct,
              order: src.order + 1,
              status: 'DRAFT',
            });
            prev.filter((c) => c.parentId === src.id).forEach((child) => cloneSubtree(child, newId, false));
          }
          cloneSubtree(node, node.parentId, true);
          return [...prev, ...collected];
        },
        'NODE_CLONED',
        node,
        `Cloned ${node.code} and child items.`
      );
      notify(`Cloned ${node.code}.`);
      return;
    }
    if (cmd === 'delete' && node) {
      if (!isEditable) return;
      if (node.type === 'PLAN') {
        if (Object.keys(plans).length <= 1) {
          notify('At least one strategic plan must remain active.', 'warn');
          return;
        }
        const remainingKeys = Object.keys(plans).filter((k) => k !== activeCycleId);
        setPlans((p) => {
          const copy = { ...p };
          delete copy[activeCycleId];
          return copy;
        });
        setActiveCycleId(remainingKeys[0]);
        notify(`Deleted draft plan ${node.code}.`);
        return;
      }
      const hasChildren = nodes.some((n) => n.parentId === node.id);
      if (hasChildren) {
        notify(`Cannot delete ${node.code}: remove or move child items first.`, 'err');
        return;
      }
      commitNodesMutation(
        (prev) => prev.filter((x) => x.id !== node.id),
        'NODE_DELETED',
        node,
        `Removed ${node.code} (${node.type}).`
      );
      if (node.parentId) setSelectedId(node.parentId);
      notify(`Deleted ${node.code}.`);
      return;
    }
    if (cmd.startsWith('add-')) {
      if (!isEditable && cmd !== 'add-plan') return;
      const typeMap: Record<string, NodeType> = {
        'add-plan': 'PLAN',
        'add-perspective': 'PERSPECTIVE',
        'add-objective': 'OBJECTIVE',
        'add-kpi': 'KPI',
        'add-initiative': 'INITIATIVE',
      };
      const newType = typeMap[cmd];
      const rootPlan = nodes.find((n) => n.type === 'PLAN');
      let parentId: string | null = null;
      const selectedPerspCode = node ? resolveNodePerspective(node, nodes) : null;
      const defaultPerspCode: CanonicalPerspectiveCode =
        selectedPerspCode ??
        normalizePerspective(nodes.find((n) => n.type === 'PERSPECTIVE')?.name) ??
        'CUSTOMER';
      if (newType === 'PERSPECTIVE') parentId = rootPlan?.id ?? null;
      else if (newType === 'OBJECTIVE') {
        parentId =
          node?.type === 'PERSPECTIVE'
            ? node.id
            : nodes.find((n) => n.type === 'PERSPECTIVE' && normalizePerspective(n.name) === defaultPerspCode)?.id ??
              nodes.find((n) => n.type === 'PERSPECTIVE')?.id ??
              null;
      } else if (newType === 'KPI' || newType === 'INITIATIVE') {
        parentId =
          node?.type === 'OBJECTIVE'
            ? node.id
            : nodes.find((n) => n.type === 'OBJECTIVE' && resolveNodePerspective(n, nodes) === defaultPerspCode)?.id ??
              nodes.find((n) => n.type === 'OBJECTIVE')?.id ??
              null;
      }
      if (newType !== 'PLAN' && !parentId) {
        notify(`Create a parent ${newType === 'OBJECTIVE' ? 'Perspective' : 'Strategic Objective'} first.`, 'warn');
        return;
      }
      setAddForm({
        code: `${newType.slice(0, 3)}-${Math.floor(100 + Math.random() * 899)}`,
        name: '',
        perspective: newType === 'OBJECTIVE' || newType === 'KPI' || newType === 'PERSPECTIVE' ? defaultPerspCode : '',
        weightPct: newType === 'KPI' || newType === 'OBJECTIVE' ? '20' : '25',
        ownerUnit: ORG_UNITS[0].name,
        ownerPerson: PEOPLE_POOL[0],
        startDate: activePlan.nodes[0]?.startDate ?? '2025-07-08',
        endDate: activePlan.nodes[0]?.endDate ?? '2026-07-07',
        description: '',
      });
      setAddModal({ type: newType, parentId });
    }
  }

  function resolveNodePerspective(
    node: DesignerNode | null | undefined,
    list: readonly DesignerNode[]
  ): CanonicalPerspectiveCode | null {
    let cur: DesignerNode | undefined = node ?? undefined;
    const guard = new Set<string>();
    while (cur && !guard.has(cur.id)) {
      guard.add(cur.id);
      if (cur.type === 'PERSPECTIVE') {
        return normalizePerspective(cur.name) ?? normalizePerspective(cur.code);
      }
      cur = cur.parentId ? list.find((n) => n.id === cur!.parentId) : undefined;
    }
    return null;
  }

  const orgObjectivePool = useMemo(() => {
    const local = nodes
      .filter((n) => n.type === 'OBJECTIVE')
      .map((n) => ({
        id: n.id,
        code: n.code,
        title: n.name,
        perspective: resolveNodePerspective(n, nodes),
        ownerUnit: n.ownerUnit,
        source: 'PLAN',
      }));
    const catalogue = STRATEGIC_OBJECTIVES.map((o) => ({
      id: o.id,
      code: o.code,
      title: o.title,
      perspective: o.perspective,
      ownerUnit: o.ownerUnit,
      source: 'CATALOGUE',
    }));
    return [...local, ...catalogue];
  }, [nodes]);

  const orgKpiPool = useMemo(() => {
    const local = nodes
      .filter((n) => n.type === 'KPI')
      .map((n) => {
        const parentObj = nodes.find((o) => o.id === n.parentId);
        return {
          id: n.id,
          code: n.code,
          name: n.name,
          perspective: resolveNodePerspective(n, nodes),
          objectiveCode: parentObj?.code,
          source: 'PLAN',
        };
      });
    const catalogue = KPI_CATALOGUE.map((k) => ({
      id: k.id,
      code: k.code,
      name: k.name,
      perspective: k.perspective,
      objectiveCode: k.objectiveCode,
      source: 'CATALOGUE',
    }));
    return [...local, ...catalogue];
  }, [nodes]);

  const perspectiveIntegrity = useMemo(() => {
    const auditItems = nodes
      .filter((n): n is DesignerNode & { type: 'OBJECTIVE' | 'KPI' } => n.type === 'OBJECTIVE' || n.type === 'KPI')
      .map((n) => {
        const parent = n.parentId ? nodes.find((p) => p.id === n.parentId) : undefined;
        return {
          id: n.id,
          code: n.code,
          name: n.name,
          type: n.type,
          perspective: resolveNodePerspective(n, nodes),
          parentId: n.parentId,
          parentCode: parent?.code ?? null,
          parentPerspective: parent ? resolveNodePerspective(parent, nodes) : null,
        };
      });
    return validatePerspectiveTree(auditItems);
  }, [nodes]);

  const addDuplicateCheck: DuplicateCheckResult = useMemo(() => {
    if (!addModal || (addModal.type !== 'OBJECTIVE' && addModal.type !== 'KPI')) {
      return { perspectiveCode: null, hasExactDuplicate: false, hasSimilarMatch: false, matches: [] };
    }
    if (addModal.type === 'OBJECTIVE') {
      return findDuplicateObjectives(
        { code: addForm.code, title: addForm.name, perspective: addForm.perspective },
        orgObjectivePool
      );
    }
    return findDuplicateKpis(
      { code: addForm.code, name: addForm.name, perspective: addForm.perspective },
      orgKpiPool
    );
  }, [addForm.code, addForm.name, addForm.perspective, addModal, orgKpiPool, orgObjectivePool]);

  const draftDuplicateCheck: DuplicateCheckResult = useMemo(() => {
    if (!draftNode || (draftNode.type !== 'OBJECTIVE' && draftNode.type !== 'KPI')) {
      return { perspectiveCode: null, hasExactDuplicate: false, hasSimilarMatch: false, matches: [] };
    }
    const pCode = resolveNodePerspective(draftNode, nodes);
    if (draftNode.type === 'OBJECTIVE') {
      return findDuplicateObjectives(
        { code: draftNode.code, title: draftNode.name, perspective: pCode },
        orgObjectivePool,
        draftNode.id
      );
    }
    return findDuplicateKpis(
      { code: draftNode.code, name: draftNode.name, perspective: pCode },
      orgKpiPool,
      draftNode.id
    );
  }, [draftNode, nodes, orgKpiPool, orgObjectivePool]);

  function handleReuseMatch(match: DuplicateMatchItem) {
    const existingNode = nodes.find(
      (n) => n.id === match.id || n.code.toUpperCase() === match.code.toUpperCase()
    );
    if (existingNode) {
      let cur: DesignerNode | undefined = existingNode;
      const toExpand = new Set<string>();
      while (cur?.parentId) {
        toExpand.add(cur.parentId);
        cur = nodes.find((x) => x.id === cur!.parentId);
      }
      setExpandedIds((prev) => new Set([...prev, ...toExpand]));
      setSelectedId(existingNode.id);
      setAddModal(null);
      setDetailTab('general');
      notify(`Reusing existing ${existingNode.type} ${existingNode.code} in this plan.`, 'ok');
      return;
    }
    if (addModal) {
      // Organizational catalogue record not yet in this plan — adopt its canonical details cleanly
      setAddForm((prev) => ({
        ...prev,
        code: match.code,
        name: match.title,
        perspective: match.perspective,
        ownerUnit: match.ownerUnit ?? prev.ownerUnit,
      }));
      notify(`Loaded existing organizational record ${match.code}. Avoid creating duplicates within ${match.perspectiveLabel}.`, 'warn');
      return;
    }
    if (draftNode && isEditable) {
      setDraftNode({
        ...draftNode,
        code: match.code,
        name: match.title,
        ownerUnit: match.ownerUnit ?? draftNode.ownerUnit,
      });
      setDirty(true);
      notify(`Aligned with existing organizational record ${match.code} (${match.perspectiveLabel}).`, 'warn');
    }
  }

  function handleSaveDraftNode() {
    if (!draftNode || !isEditable) return;
    if (draftNode.endDate < draftNode.startDate) {
      notify('Invalid date range: End date must be on or after Start date.', 'err');
      return;
    }
    if (draftNode.type === 'OBJECTIVE' || draftNode.type === 'KPI') {
      const pCode = resolveNodePerspective(draftNode, nodes);
      const pv = validatePerspectiveAssociation(draftNode.type, { perspective: pCode });
      if (!pv.valid) {
        notify(pv.error ?? 'Balanced Scorecard perspective is required.', 'err');
        return;
      }
      if (draftDuplicateCheck.hasExactDuplicate) {
        notify(
          `Duplicate ${draftNode.type} blocked: "${draftDuplicateCheck.matches[0]?.code}" already exists under ${pv.canonicalLabel}.`,
          'err'
        );
        return;
      }
    }
    commitNodesMutation(
      (prev) => prev.map((n) => (n.id === draftNode.id ? { ...draftNode } : n)),
      'NODE_UPDATED',
      draftNode,
      `Updated properties for ${draftNode.code}.`
    );
    setDirty(false);
    notify(`Saved changes to ${draftNode.code}.`);
  }

  function handleCreateNode(e: React.FormEvent) {
    e.preventDefault();
    if (!addModal || !addForm.name.trim() || !addForm.code.trim()) return;
    if (addForm.endDate < addForm.startDate) {
      notify('End date cannot be earlier than Start date.', 'err');
      return;
    }
    if (addModal.type === 'OBJECTIVE' || addModal.type === 'KPI') {
      const selectedParent = nodes.find((n) => n.id === addModal.parentId);
      const parentPersp = selectedParent ? resolveNodePerspective(selectedParent, nodes) : null;
      const pv = validatePerspectiveAssociation(addModal.type, {
        perspective: addForm.perspective,
        objectivePerspective: addModal.type === 'KPI' ? parentPersp : undefined,
        objectiveCode: selectedParent?.code,
      });
      if (!pv.valid) {
        notify(pv.error ?? 'Mandatory Balanced Scorecard perspective assignment required.', 'err');
        return;
      }
      if (addModal.type === 'OBJECTIVE' && selectedParent?.type === 'PERSPECTIVE' && parentPersp !== pv.canonicalPerspective) {
        notify(`Parent perspective mismatch: select a "${pv.canonicalLabel}" perspective container.`, 'err');
        return;
      }
      if (addDuplicateCheck.hasExactDuplicate) {
        notify(
          `Duplicate ${addModal.type} prevented: reuse existing ${addDuplicateCheck.matches[0]?.code} under ${pv.canonicalLabel}.`,
          'err'
        );
        return;
      }
    }
    if (addModal.type === 'PLAN') {
      const newCycId = `cyc-${Date.now()}`;
      const newPlanNode: DesignerNode = {
        id: `plan-${newCycId}`,
        parentId: null,
        type: 'PLAN',
        code: addForm.code.trim(),
        name: addForm.name.trim(),
        description: addForm.description.trim(),
        weightPct: 100,
        order: 1,
        ownerUnit: addForm.ownerUnit,
        ownerPerson: addForm.ownerPerson,
        status: 'DRAFT',
        startDate: addForm.startDate,
        endDate: addForm.endDate,
      };
      setPlans((p) => ({
        ...p,
        [newCycId]: {
          cycleId: newCycId,
          code: newPlanNode.code,
          label: newPlanNode.name,
          status: 'DRAFT',
          calendar: 'ET',
          weightTolerancePct: 0.01,
          nodes: [newPlanNode],
        },
      }));
      setActiveCycleId(newCycId);
      setSelectedId(newPlanNode.id);
      setAddModal(null);
      notify(`Created Strategic Plan ${newPlanNode.code}.`);
      return;
    }

    const newNode: DesignerNode = {
      id: `${addModal.type.toLowerCase()}-${Date.now()}`,
      parentId: addModal.parentId,
      type: addModal.type,
      code: addForm.code.trim(),
      name: addForm.name.trim(),
      description: addForm.description.trim(),
      weightPct: Math.max(0, Math.min(100, Number(addForm.weightPct) || 0)),
      order: nodes.filter((n) => n.parentId === addModal.parentId).length + 1,
      ownerUnit: addForm.ownerUnit,
      ownerPerson: addForm.ownerPerson,
      status: 'DRAFT',
      startDate: addForm.startDate,
      endDate: addForm.endDate,
      ...(addModal.type === 'KPI'
        ? {
            kpiType: 'HIGHER_IS_BETTER' as const,
            accumulation: 'PERIOD_RATE' as const,
            frequency: 'QUARTERLY' as const,
            unitMeasure: '%',
            baseline: 0,
            annualTarget: 100,
            q1Target: 25,
            q2Target: 50,
            q3Target: 75,
            q4Target: 100,
            floorPct: 0,
            capPct: 120,
            dataSource: 'Manual / HCMIS',
            evidenceRequired: 'OPTIONAL' as const,
            minVerification: 'MANAGER' as const,
            formulaExpression: '(Actual / Target) * 100',
          }
        : {}),
    };
    commitNodesMutation(
      (prev) => [...prev, newNode],
      'NODE_CREATED',
      newNode,
      `Added ${newNode.type} ${newNode.code}.`
    );
    if (addModal.parentId) {
      setExpandedIds((prev) => new Set([...prev, addModal.parentId!]));
    }
    setSelectedId(newNode.id);
    setAddModal(null);
    notify(`Added ${newNode.code}.`);
  }

  function handleDropNode(targetNode: DesignerNode) {
    if (!dragNodeId || dragNodeId === targetNode.id || !isEditable) return;
    const src = nodes.find((n) => n.id === dragNodeId);
    setDragNodeId(null);
    setDropTargetId(null);
    if (!src || src.type === 'PLAN') return;

    // Validate valid hierarchy transfer / sibling reorder
    let nextParentId = src.parentId;
    if (src.type === 'PERSPECTIVE' && targetNode.type === 'PERSPECTIVE') {
      nextParentId = src.parentId;
    } else if (src.type === 'OBJECTIVE' && targetNode.type === 'PERSPECTIVE') {
      nextParentId = targetNode.id;
    } else if (src.type === 'OBJECTIVE' && targetNode.type === 'OBJECTIVE') {
      nextParentId = targetNode.parentId;
    } else if ((src.type === 'KPI' || src.type === 'INITIATIVE') && targetNode.type === 'OBJECTIVE') {
      nextParentId = targetNode.id;
    } else if (src.type === 'KPI' && targetNode.type === 'KPI') {
      nextParentId = targetNode.parentId;
    } else {
      notify(`Invalid drop: a ${src.type} cannot be nested under a ${targetNode.type}.`, 'err');
      return;
    }

    // Enforce Balanced Scorecard perspective integrity on reparenting
    if ((src.type === 'KPI' || src.type === 'OBJECTIVE') && nextParentId !== src.parentId) {
      const srcPersp = resolveNodePerspective(src, nodes);
      const nextParentNode = nodes.find((n) => n.id === nextParentId);
      const dstPersp = resolveNodePerspective(nextParentNode, nodes);
      if (srcPersp && dstPersp && srcPersp !== dstPersp) {
        notify(
          `Blocked cross-perspective move: ${src.code} (${PERSPECTIVE_LABEL_MAP[srcPersp]}) cannot be moved under ${nextParentNode?.code} (${PERSPECTIVE_LABEL_MAP[dstPersp]}).`,
          'err'
        );
        return;
      }
    }

    commitNodesMutation(
      (prev) =>
        prev.map((n) => {
          if (n.id === src.id) {
            return { ...n, parentId: nextParentId, order: targetNode.order };
          }
          if (n.id === targetNode.id && n.parentId === src.parentId) {
            return { ...n, order: src.order };
          }
          return n;
        }),
      'NODE_MOVED',
      src,
      `Moved ${src.code} via drag-and-drop.`
    );
    if (nextParentId) setExpandedIds((prev) => new Set([...prev, nextParentId!]));
    notify(`Moved ${src.code}.`);
  }

  function handleExport(kind: 'csv' | 'pdf' | 'json') {
    setExportMenuOpen(false);
    if (kind === 'pdf') {
      window.print();
      return;
    }
    if (kind === 'json') {
      const blob = new Blob([JSON.stringify(activePlan, null, 2)], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `${activePlan.code}-blueprint.json`;
      a.click();
      URL.revokeObjectURL(url);
      notify(`Exported ${activePlan.code} JSON blueprint.`);
      return;
    }
    exportRowsToCsv(
      nodes.map((n) => ({
        Code: n.code,
        Name: n.name,
        Type: n.type,
        WeightPct: n.weightPct,
        OwnerUnit: n.ownerUnit,
        ResponsiblePerson: n.ownerPerson,
        Status: n.status,
        StartDate: n.startDate,
        EndDate: n.endDate,
      })),
      `${activePlan.code}-hierarchy`
    );
    notify(`Exported ${nodes.length} plan rows to CSV/Excel.`);
  }

  // Gantt timeline calculations
  const ganttBounds = useMemo(() => {
    let minMs = Infinity;
    let maxMs = -Infinity;
    nodes.forEach((n) => {
      const s = new Date(n.startDate).getTime();
      const e = new Date(n.endDate).getTime();
      if (!Number.isNaN(s)) minMs = Math.min(minMs, s);
      if (!Number.isNaN(e)) maxMs = Math.max(maxMs, e);
    });
    if (!Number.isFinite(minMs) || !Number.isFinite(maxMs) || maxMs <= minMs) {
      minMs = Date.UTC(2025, 6, 8);
      maxMs = Date.UTC(2026, 6, 7);
    }
    return { minMs, maxMs, span: Math.max(86400000, maxMs - minMs) };
  }, [nodes]);

  const ganttTicks = useMemo(() => {
    const start = new Date(ganttBounds.minMs);
    const end = new Date(ganttBounds.maxMs);
    if (ganttScale === 'year') {
      const yrs: string[] = [];
      for (let y = start.getUTCFullYear(); y <= end.getUTCFullYear(); y++) yrs.push(String(y));
      return yrs.length > 1 ? yrs : [String(start.getUTCFullYear()), 'Mid-Year', String(end.getUTCFullYear())];
    }
    if (ganttScale === 'quarter') return ['Q1', 'Q2', 'Q3', 'Q4'];
    if (ganttScale === 'month') return ['Jul', 'Sep', 'Nov', 'Jan', 'Mar', 'May', 'Jul'];
    return ['W1', 'W4', 'W8', 'W12', 'W16', 'W20', 'W24', 'W28', 'W32', 'W36', 'W40', 'W48'];
  }, [ganttBounds, ganttScale]);

  function updateNodeDate(node: DesignerNode, field: 'startDate' | 'endDate', val: string) {
    if (!isEditable) return;
    const nextStart = field === 'startDate' ? val : node.startDate;
    const nextEnd = field === 'endDate' ? val : node.endDate;
    if (nextEnd < nextStart) {
      notify(`Invalid date range on ${node.code}: End date must be >= Start date.`, 'err');
      return;
    }
    commitNodesMutation(
      (prev) => prev.map((n) => (n.id === node.id ? { ...n, [field]: val } : n)),
      'DATES_UPDATED',
      node,
      `Timeline updated: ${nextStart} -> ${nextEnd}`
    );
  }

  // Context menu items matched exactly to node type
  const contextItems = useMemo(() => {
    if (!contextMenu) return [];
    const n = contextMenu.node;
    type CtxItem = { id: string; label: string; icon: React.ReactNode; sep?: boolean; disabled?: boolean; danger?: boolean };
    const mk = (id: string, label: string, icon: React.ReactNode, opts?: { sep?: boolean; reqEdit?: boolean; danger?: boolean; disabled?: boolean }): CtxItem => ({
      id,
      label,
      icon,
      sep: opts?.sep,
      danger: opts?.danger,
      disabled: opts?.disabled ?? (opts?.reqEdit ? !isEditable : false),
    });

    if (n.type === 'PLAN') {
      return [
        mk('add-perspective', 'Add Perspective', <Plus className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('modify', 'Modify Plan', <Edit3 className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('clone', 'Clone Plan', <Copy className="w-3.5 h-3.5" />, { disabled: !canConfigure }),
        mk('view-details', 'View Details', <Info className="w-3.5 h-3.5" />, { sep: true }),
        mk('open-settings', 'Configure Settings', <Settings className="w-3.5 h-3.5" />),
        mk('expand-all', 'Expand All', <ChevronDown className="w-3.5 h-3.5" />, { sep: true }),
        mk('collapse-all', 'Collapse All', <ChevronRight className="w-3.5 h-3.5" />),
        mk('delete', 'Delete Plan', <Trash2 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true, danger: true }),
      ];
    }
    if (n.type === 'PERSPECTIVE') {
      return [
        mk('add-objective', 'Add Objective', <Plus className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('modify', 'Modify Perspective', <Edit3 className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('clone', 'Clone Perspective', <Copy className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('move-up', 'Move Up', <ArrowUp className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('move-down', 'Move Down', <ArrowDown className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('assign-owner', 'Assign Owner', <UserCheck className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('configure-weight', 'Configure Weight', <Scale className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('view-details', 'View Details', <Info className="w-3.5 h-3.5" />, { sep: true }),
        mk('delete', 'Delete Perspective', <Trash2 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true, danger: true }),
      ];
    }
    if (n.type === 'OBJECTIVE') {
      return [
        mk('add-kpi', 'Add KPI', <Plus className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('add-initiative', 'Add Initiative', <FolderKanban className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('modify', 'Modify Objective', <Edit3 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('clone', 'Clone Objective', <Copy className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('move-up', 'Move Up', <ArrowUp className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('move-down', 'Move Down', <ArrowDown className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('assign-owner', 'Assign Responsible Person', <UserCheck className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('configure-weight', 'Configure Weight', <Scale className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('open-kpis-tab', 'Configure Targets', <Target className="w-3.5 h-3.5" />),
        mk('view-details', 'View Details', <Info className="w-3.5 h-3.5" />, { sep: true }),
        mk('delete', 'Delete Objective', <Trash2 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true, danger: true }),
      ];
    }
    if (n.type === 'KPI') {
      return [
        mk('modify', 'Modify KPI', <Edit3 className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('clone', 'Clone KPI', <Copy className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('configure-measurement', 'Configure Measurement', <Clock3 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('configure-annual-target', 'Configure Annual Target', <Target className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('configure-quarterly-targets', 'Configure Quarterly Targets', <CalendarRange className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('assign-owner', 'Assign KPI Owner', <UserCheck className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('configure-weight', 'Configure Weight', <Scale className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('configure-data-source', 'Configure Data Source', <Sliders className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('configure-formula', 'Configure Scoring Formula', <GitFork className="w-3.5 h-3.5" />, { sep: true, reqEdit: true }),
        mk('configure-evidence', 'Configure Evidence Requirements', <FileText className="w-3.5 h-3.5" />, { reqEdit: true }),
        mk('view-details', 'View KPI Details', <Info className="w-3.5 h-3.5" />, { sep: true }),
        mk('delete', 'Delete KPI', <Trash2 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true, danger: true }),
      ];
    }
    return [
      mk('view-details', 'View Initiative Details', <Info className="w-3.5 h-3.5" />),
      mk('modify', 'Modify Initiative', <Edit3 className="w-3.5 h-3.5" />, { reqEdit: true }),
      mk('delete', 'Remove Initiative', <Trash2 className="w-3.5 h-3.5" />, { sep: true, reqEdit: true, danger: true }),
    ];
  }, [canConfigure, contextMenu, isEditable]);

  const childObjectives = useMemo(() => {
    const objs = nodes.filter((n) => n.type === 'OBJECTIVE');
    if (selectedNode?.type === 'PERSPECTIVE') return objs.filter((o) => o.parentId === selectedNode.id);
    if (selectedNode?.type === 'OBJECTIVE') return [selectedNode];
    if (selectedNode?.type === 'KPI') {
      const parentObj = nodes.find((o) => o.id === selectedNode.parentId);
      return parentObj ? [parentObj] : [];
    }
    return objs;
  }, [nodes, selectedNode]);

  const childKpis = useMemo(() => {
    const allKpis = nodes.filter((n) => n.type === 'KPI');
    if (selectedNode?.type === 'OBJECTIVE') return allKpis.filter((k) => k.parentId === selectedNode.id);
    if (selectedNode?.type === 'PERSPECTIVE') {
      const objIds = new Set(nodes.filter((o) => o.type === 'OBJECTIVE' && o.parentId === selectedNode.id).map((o) => o.id));
      return allKpis.filter((k) => k.parentId && objIds.has(k.parentId));
    }
    if (selectedNode?.type === 'KPI') return [selectedNode];
    return allKpis;
  }, [nodes, selectedNode]);

  const quarterlyNode = nodes.find((n) => n.id === quarterlyTargetNodeId) ?? null;
  const formulaNode = nodes.find((n) => n.id === formulaModalNodeId) ?? null;
  const weightNode = nodes.find((n) => n.id === weightModalNodeId) ?? null;

  return (
    <div className="space-y-4">
      {/* Page Title */}
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl sm:text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">
            Enterprise Strategic Plan Designer
          </h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-0.5">
            Design hierarchical Balanced Scorecard structures, balance weights, configure targets &amp; formulas, and synchronize execution timelines.
          </p>
        </div>
        {toastMsg && (
          <div
            role="status"
            className={`px-3 py-2 rounded-lg border text-xs font-semibold flex items-center gap-2 ${
              toastMsg.tone === 'err'
                ? 'bg-red-50 dark:bg-red-950/40 border-red-200 dark:border-red-800 text-red-800 dark:text-red-300'
                : toastMsg.tone === 'warn'
                ? 'bg-amber-50 dark:bg-amber-950/40 border-amber-200 dark:border-amber-800 text-amber-800 dark:text-amber-300'
                : 'bg-emerald-50 dark:bg-emerald-950/40 border-emerald-200 dark:border-emerald-800 text-emerald-800 dark:text-emerald-300'
            }`}
          >
            <CheckCircle2 className="w-3.5 h-3.5 shrink-0" />
            <span>{toastMsg.text}</span>
          </div>
        )}
      </div>

      {/* A. Top Toolbar – Strategic Plan Management */}
      <div className="bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-800 rounded-lg p-2.5 flex flex-wrap items-center gap-1.5 print:hidden">
        <select
          aria-label="Strategic Plan selector"
          value={activeCycleId}
          onChange={(e) => {
            const nextId = e.target.value;
            setActiveCycleId(nextId);
            const nextPlan = plans[nextId];
            if (nextPlan?.nodes[0]) {
              setSelectedId(nextPlan.nodes[0].id);
              setExpandedIds(new Set(nextPlan.nodes.filter((n) => n.type === 'PLAN' || n.type === 'PERSPECTIVE').map((n) => n.id)));
            }
          }}
          className="px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] text-xs font-semibold text-slate-800 dark:text-slate-100 max-w-[260px]"
        >
          {Object.values(plans).map((pl) => (
            <option key={pl.cycleId} value={pl.cycleId}>
              {pl.code} — {pl.label} ({pl.status})
            </option>
          ))}
        </select>

        {/* Add Dropdown */}
        <div className="relative" ref={addMenuRef}>
          <button
            type="button"
            disabled={!canConfigure}
            onClick={(e) => {
              e.stopPropagation();
              setAddMenuOpen((v) => !v);
            }}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-md bg-[#16a34a] text-white text-xs font-semibold hover:bg-[#084543] disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
          >
            <Plus className="w-3.5 h-3.5" />
            <span>Add</span>
            <ChevronDown className="w-3 h-3" />
          </button>
          {addMenuOpen && (
            <div className="absolute left-0 top-9 w-52 bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-700 rounded-lg shadow-lg z-40 py-1">
              {[
                { id: 'add-plan', label: 'New Strategic Plan', icon: Globe },
                { id: 'add-perspective', label: 'Add Perspective', icon: Layers },
                { id: 'add-objective', label: 'Add Strategic Objective', icon: Target },
                { id: 'add-kpi', label: 'Add KPI', icon: ListChecks },
                { id: 'add-initiative', label: 'Add Initiative', icon: FolderKanban },
              ].map((it) => (
                <button
                  key={it.id}
                  type="button"
                  disabled={!isEditable && it.id !== 'add-plan'}
                  onClick={() => {
                    setAddMenuOpen(false);
                    execCommand(it.id, selectedNode);
                  }}
                  className="w-full px-3 py-1.5 text-left text-xs font-medium text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800 flex items-center gap-2 disabled:opacity-40 cursor-pointer"
                >
                  <it.icon className="w-3.5 h-3.5 text-[#16a34a] dark:text-teal-400" />
                  <span>{it.label}</span>
                </button>
              ))}
            </div>
          )}
        </div>

        <button
          type="button"
          disabled={!canConfigure || !selectedNode}
          onClick={() => execCommand('clone', selectedNode)}
          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Copy className="w-3.5 h-3.5" />
          <span>Clone</span>
        </button>

        <button
          type="button"
          disabled={!isEditable || !selectedNode}
          onClick={() => execCommand('modify', selectedNode)}
          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Edit3 className="w-3.5 h-3.5" />
          <span>Modify</span>
        </button>

        <button
          type="button"
          disabled={!isEditable || !selectedNode}
          onClick={() => execCommand('delete', selectedNode)}
          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-red-200 dark:border-red-900 text-red-700 dark:text-red-400 text-xs font-medium hover:bg-red-50 dark:hover:bg-red-950/30 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Trash2 className="w-3.5 h-3.5" />
          <span>Delete</span>
        </button>

        <div className="h-5 w-px bg-slate-200 dark:bg-slate-800 mx-0.5" />

        <button
          type="button"
          disabled={!undoStack.length || !isEditable}
          onClick={handleUndo}
          title="Undo (Ctrl+Z)"
          className="inline-flex items-center gap-1 px-2 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Undo2 className="w-3.5 h-3.5" />
          <span>Undo</span>
        </button>

        <button
          type="button"
          disabled={!redoStack.length || !isEditable}
          onClick={handleRedo}
          title="Redo (Ctrl+Y)"
          className="inline-flex items-center gap-1 px-2 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Redo2 className="w-3.5 h-3.5" />
          <span>Redo</span>
        </button>

        <button
          type="button"
          onClick={expandAll}
          className="inline-flex items-center gap-1 px-2 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <ChevronDown className="w-3.5 h-3.5" />
          <span>Expand All</span>
        </button>

        <button
          type="button"
          onClick={collapseAll}
          className="inline-flex items-center gap-1 px-2 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <ChevronRight className="w-3.5 h-3.5" />
          <span>Collapse All</span>
        </button>

        <button
          type="button"
          onClick={() => setShowGantt((v) => !v)}
          className={`inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border text-xs font-semibold whitespace-nowrap shrink-0 cursor-pointer ${
            showGantt
              ? 'bg-[#16a34a]/10 border-[#16a34a]/30 text-[#16a34a] dark:text-teal-300'
              : 'border-slate-200 dark:border-slate-700 hover:bg-slate-50 dark:hover:bg-slate-800'
          }`}
        >
          <GanttChart className="w-3.5 h-3.5" />
          <span>View Gantt</span>
        </button>

        <div className="flex-1" />

        <button
          type="button"
          onClick={() => window.print()}
          className="inline-flex items-center gap-1 px-2 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Printer className="w-3.5 h-3.5" />
          <span>Print</span>
        </button>

        <button
          type="button"
          disabled={!isEditable}
          onClick={handleSaveDraftNode}
          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md bg-slate-900 dark:bg-teal-600 text-white text-xs font-semibold hover:opacity-90 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Save className="w-3.5 h-3.5" />
          <span>Save{dirty ? '*' : ''}</span>
        </button>

        <button
          type="button"
          disabled={!canConfigure}
          onClick={() => {
            setSaveAsForm({ code: `${activePlan.code}-V2`, label: `${activePlan.label} v2` });
            setSaveAsOpen(true);
          }}
          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 whitespace-nowrap shrink-0 cursor-pointer"
        >
          <Copy className="w-3.5 h-3.5" />
          <span>Save As</span>
        </button>

        <div className="relative" ref={exportMenuRef}>
          <button
            type="button"
            onClick={(e) => {
              e.stopPropagation();
              setExportMenuOpen((v) => !v);
            }}
            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 whitespace-nowrap shrink-0 cursor-pointer"
          >
            <Download className="w-3.5 h-3.5" />
            <span>Export</span>
            <ChevronDown className="w-3 h-3" />
          </button>
          {exportMenuOpen && (
            <div className="absolute right-0 top-9 w-48 bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-700 rounded-lg shadow-lg z-40 py-1">
              <button type="button" onClick={() => handleExport('csv')} className="w-full px-3 py-1.5 text-left text-xs hover:bg-slate-50 dark:hover:bg-slate-800 cursor-pointer">
                Excel / CSV (.csv)
              </button>
              <button type="button" onClick={() => handleExport('pdf')} className="w-full px-3 py-1.5 text-left text-xs hover:bg-slate-50 dark:hover:bg-slate-800 cursor-pointer">
                PDF / Print Report
              </button>
              <button type="button" onClick={() => handleExport('json')} className="w-full px-3 py-1.5 text-left text-xs hover:bg-slate-50 dark:hover:bg-slate-800 cursor-pointer">
                Plan Blueprint (.json)
              </button>
            </div>
          )}
        </div>
      </div>

      {/* Governance & Weight Validation Status Strip */}
      <div className="bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-800 rounded-lg px-3.5 py-2 flex flex-wrap items-center justify-between gap-3 text-xs">
        <div className="flex flex-wrap items-center gap-3">
          <StatusText status={activePlan.status} />
          {!canConfigure && (
            <span className="inline-flex items-center gap-1 text-amber-700 dark:text-amber-400 font-medium">
              <Lock className="w-3.5 h-3.5" />
              Read-only role ({role})
            </span>
          )}
          {weightSummary.valid ? (
            <span className="inline-flex items-center gap-1.5 text-emerald-700 dark:text-emerald-400 font-semibold tabular-nums">
              <CheckCircle2 className="w-3.5 h-3.5" />
              Perspective Weights Balanced ({weightSummary.pSum.toFixed(1)}%)
            </span>
          ) : (
            <span className="inline-flex items-center gap-1.5 text-amber-700 dark:text-amber-400 font-semibold tabular-nums">
              <AlertTriangle className="w-3.5 h-3.5" />
              {weightSummary.issues[0]}
            </span>
          )}
          {perspectiveIntegrity.valid ? (
            <span className="inline-flex items-center gap-1.5 text-sky-700 dark:text-sky-400 font-semibold">
              <CheckCircle2 className="w-3.5 h-3.5" />
              BSC Perspectives Validated ({perspectiveIntegrity.totalChecked})
            </span>
          ) : (
            <span className="inline-flex items-center gap-1.5 text-red-700 dark:text-red-400 font-semibold">
              <AlertTriangle className="w-3.5 h-3.5" />
              {perspectiveIntegrity.issues.length} Perspective/Duplicate Issue(s)
            </span>
          )}
        </div>
        <div className="text-slate-500 dark:text-slate-400 tabular-nums">
          {selectedNode ? (
            <span>
              Selected: <strong className="text-slate-800 dark:text-slate-200">{selectedNode.code}</strong> · {selectedNode.name}
            </span>
          ) : (
            'Select a hierarchy node'
          )}
        </div>
      </div>

      {/* B. Main Workspace – Split Layout */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 items-stretch">
        {/* Left Panel: Strategic Plan Hierarchy Tree */}
        <div className="lg:col-span-7 bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-800 rounded-lg flex flex-col min-h-[500px] overflow-hidden">
          <div className="px-4 py-3 border-b border-slate-200 dark:border-slate-800 flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="text-sm font-semibold text-slate-900 dark:text-slate-100">Strategic Plan Hierarchy</h2>
              <p className="text-[11px] text-slate-500 dark:text-slate-400">
                Right-click any row for actions · Drag rows to reorder or reparent
              </p>
            </div>
            <div className="relative">
              <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2" />
              <input
                type="search"
                value={treeSearch}
                onChange={(e) => setTreeSearch(e.target.value)}
                placeholder="Search hierarchy…"
                className="pl-8 pr-2.5 py-1 rounded-md border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] text-xs w-48 focus:outline-none focus:border-[#16a34a]"
              />
            </div>
          </div>

          <div className="flex-1 overflow-auto">
            <table className="w-full text-left border-collapse text-xs">
              <thead className="sticky top-0 z-10 bg-slate-50 dark:bg-[#0e151e] border-b border-slate-200 dark:border-slate-800 text-[11px] uppercase tracking-wider text-slate-500">
                <tr>
                  <th className="py-2.5 px-3 font-semibold">Name</th>
                  <th className="py-2.5 px-2.5 font-semibold w-28">Type</th>
                  <th className="py-2.5 px-2.5 font-semibold text-right w-20">Weight (%)</th>
                  <th className="py-2.5 px-2.5 font-semibold w-36">Owner</th>
                  <th className="py-2.5 px-2.5 font-semibold w-28">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                {visibleTreeRows.map(({ node, depth, hasChildren }) => {
                  const isSelected = selectedNode?.id === node.id;
                  const isExpanded = expandedIds.has(node.id) || !!treeSearch.trim();
                  const badge = getTypeStyle(node.type);
                  return (
                    <tr
                      key={node.id}
                      draggable={isEditable && node.type !== 'PLAN'}
                      onDragStart={() => setDragNodeId(node.id)}
                      onDragOver={(e) => {
                        if (!isEditable) return;
                        e.preventDefault();
                        setDropTargetId(node.id);
                      }}
                      onDragLeave={() => setDropTargetId((cur) => (cur === node.id ? null : cur))}
                      onDrop={(e) => {
                        e.preventDefault();
                        handleDropNode(node);
                      }}
                      onClick={() => setSelectedId(node.id)}
                      onContextMenu={(e) => {
                        e.preventDefault();
                        e.stopPropagation();
                        setSelectedId(node.id);
                        setContextMenu({ x: Math.min(e.clientX, window.innerWidth - 250), y: Math.min(e.clientY, window.innerHeight - 340), node });
                      }}
                      className={`cursor-pointer transition-colors ${
                        isSelected
                          ? 'bg-[#16a34a]/10 dark:bg-teal-500/15'
                          : dropTargetId === node.id
                          ? 'bg-blue-50 dark:bg-blue-950/30'
                          : 'hover:bg-slate-50 dark:hover:bg-slate-800/40'
                      }`}
                    >
                      <td className="py-2 pr-2.5" style={{ paddingLeft: `${10 + depth * 18}px` }}>
                        <div className="flex items-center gap-1.5 min-w-0">
                          {isEditable && node.type !== 'PLAN' && (
                            <GripVertical className="w-3 h-3 text-slate-300 dark:text-slate-600 shrink-0" />
                          )}
                          {hasChildren ? (
                            <button
                              type="button"
                              aria-label={isExpanded ? 'Collapse' : 'Expand'}
                              onClick={(e) => {
                                e.stopPropagation();
                                toggleExpand(node.id);
                              }}
                              className="p-0.5 rounded hover:bg-slate-200/70 dark:hover:bg-slate-700 shrink-0 cursor-pointer"
                            >
                              {isExpanded ? <ChevronDown className="w-3.5 h-3.5" /> : <ChevronRight className="w-3.5 h-3.5" />}
                            </button>
                          ) : (
                            <span className="w-4 shrink-0" />
                          )}
                          <span className="font-mono font-bold text-[11px] text-slate-500 dark:text-slate-400 shrink-0">
                            {node.code}
                          </span>
                          <span className="font-medium text-slate-800 dark:text-slate-100 truncate">{node.name}</span>
                        </div>
                      </td>
                      <td className="py-2 px-2.5">
                        <span className={`inline-flex items-center px-1.5 py-0.5 rounded border text-[10px] font-bold uppercase tracking-wide whitespace-nowrap ${badge.cls}`}>
                          {badge.label}
                        </span>
                      </td>
                      <td className="py-2 px-2.5 text-right font-semibold tabular-nums">
                        <span className={node.type !== 'PLAN' && node.weightPct <= 0 ? 'text-red-600' : ''}>
                          {node.weightPct.toFixed(1)}%
                        </span>
                      </td>
                      <td className="py-2 px-2.5 text-slate-600 dark:text-slate-300 truncate max-w-[140px]" title={`${node.ownerPerson} (${node.ownerUnit})`}>
                        {node.ownerPerson}
                      </td>
                      <td className="py-2 px-2.5">
                        <StatusText status={node.status} />
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>

        {/* Right Panel: Plan Details (General / Objectives / KPIs / Settings) */}
        <div className="lg:col-span-5 bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-800 rounded-lg flex flex-col min-h-[500px] overflow-hidden">
          <div className="px-4 pt-3 border-b border-slate-200 dark:border-slate-800">
            <div className="flex items-center justify-between gap-2 mb-2.5">
              <div className="min-w-0">
                <h2 className="text-sm font-semibold text-slate-900 dark:text-slate-100 truncate">
                  {selectedNode ? `${selectedNode.code} · ${selectedNode.name}` : 'Plan Element Details'}
                </h2>
              </div>
              {selectedNode && (
                <span className={`px-2 py-0.5 rounded border text-[10px] font-bold uppercase shrink-0 ${getTypeStyle(selectedNode.type).cls}`}>
                  {selectedNode.type}
                </span>
              )}
            </div>
            <div className="flex items-center gap-1 -mb-px overflow-x-auto">
              {(
                [
                  { id: 'general', label: 'General', icon: Info },
                  { id: 'objectives', label: 'Objectives', icon: Target },
                  { id: 'kpis', label: 'KPIs', icon: ListChecks },
                  { id: 'settings', label: 'Settings', icon: Settings },
                ] as const
              ).map((t) => (
                <button
                  key={t.id}
                  type="button"
                  onClick={() => setDetailTab(t.id)}
                  className={`inline-flex items-center gap-1.5 px-3 py-2 text-xs font-semibold border-b-2 transition-colors whitespace-nowrap cursor-pointer ${
                    detailTab === t.id
                      ? 'border-[#16a34a] dark:border-teal-400 text-[#16a34a] dark:text-teal-300'
                      : 'border-transparent text-slate-500 hover:text-slate-800 dark:hover:text-slate-200'
                  }`}
                >
                  <t.icon className="w-3.5 h-3.5" />
                  <span>{t.label}</span>
                </button>
              ))}
            </div>
          </div>

          <div className="p-4 flex-1 overflow-y-auto space-y-4">
            {/* TAB 1: GENERAL */}
            {detailTab === 'general' && draftNode && (
              <div className="space-y-3">
                {(draftNode.type === 'OBJECTIVE' || draftNode.type === 'KPI') && (
                  (() => {
                    const pMeta = getPerspectiveMeta(resolveNodePerspective(draftNode, nodes));
                    return (
                      <div className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e] text-xs">
                        <span className="font-semibold text-slate-600 dark:text-slate-300">
                          BSC Perspective Classification
                        </span>
                        {pMeta ? (
                          <span className={`inline-flex items-center gap-1.5 px-2 py-0.5 rounded border text-[11px] font-bold ${pMeta.badgeCls}`}>
                            <span className="w-2 h-2 rounded-full" style={{ backgroundColor: pMeta.dotColor }} />
                            <span>{pMeta.label}</span>
                          </span>
                        ) : (
                          <span className="text-red-600 font-bold">Unclassified (Required)</span>
                        )}
                      </div>
                    );
                  })()
                )}

                {(draftNode.type === 'OBJECTIVE' || draftNode.type === 'KPI') && (
                  <DuplicateWarningBanner
                    entityLabel={draftNode.type === 'OBJECTIVE' ? 'Objective' : 'KPI'}
                    result={draftDuplicateCheck}
                    onReuse={handleReuseMatch}
                    reuseLabel="Open Existing"
                  />
                )}

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Code</label>
                    <input
                      type="text"
                      disabled={!isEditable}
                      value={draftNode.code}
                      onChange={(e) => { setDraftNode({ ...draftNode, code: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    />
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Weight (%)</label>
                    <input
                      type="number"
                      min={0}
                      max={100}
                      step={0.1}
                      disabled={!isEditable || draftNode.type === 'PLAN'}
                      value={draftNode.weightPct}
                      onChange={(e) => { setDraftNode({ ...draftNode, weightPct: Number(e.target.value) }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums disabled:opacity-60"
                    />
                  </div>
                  <div className="sm:col-span-2">
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Name</label>
                    <input
                      type="text"
                      disabled={!isEditable}
                      value={draftNode.name}
                      onChange={(e) => { setDraftNode({ ...draftNode, name: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    />
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">
                      {draftNode.type === 'PLAN' ? 'Start Year / Date' : 'Start Date'}
                    </label>
                    <input
                      type="date"
                      disabled={!isEditable}
                      value={draftNode.startDate}
                      onChange={(e) => { setDraftNode({ ...draftNode, startDate: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums disabled:opacity-60"
                    />
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">
                      {draftNode.type === 'PLAN' ? 'End Year / Date' : 'End Date'}
                    </label>
                    <input
                      type="date"
                      disabled={!isEditable}
                      value={draftNode.endDate}
                      onChange={(e) => { setDraftNode({ ...draftNode, endDate: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums disabled:opacity-60"
                    />
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Owner Unit</label>
                    <select
                      disabled={!isEditable}
                      value={draftNode.ownerUnit}
                      onChange={(e) => { setDraftNode({ ...draftNode, ownerUnit: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    >
                      {ORG_UNITS.map((u) => (
                        <option key={u.id} value={u.name}>{u.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Owner</label>
                    <select
                      disabled={!isEditable}
                      value={draftNode.ownerPerson}
                      onChange={(e) => { setDraftNode({ ...draftNode, ownerPerson: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    >
                      {PEOPLE_POOL.map((p) => (
                        <option key={p} value={p}>{p}</option>
                      ))}
                      <option value="Planning & M&E Directorate">Planning &amp; M&amp;E Directorate</option>
                    </select>
                  </div>
                  <div>
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Status</label>
                    <select
                      disabled={!isEditable}
                      value={draftNode.status}
                      onChange={(e) => { setDraftNode({ ...draftNode, status: e.target.value as DesignerNode['status'] }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    >
                      {['DRAFT', 'SUBMITTED', 'APPROVED', 'ACTIVE', 'ON_TRACK', 'AT_RISK', 'CLOSED'].map((s) => (
                        <option key={s} value={s}>{s}</option>
                      ))}
                    </select>
                  </div>
                  <div className="sm:col-span-2">
                    <label className="block font-semibold text-slate-600 dark:text-slate-300 mb-1">Description</label>
                    <textarea
                      rows={3}
                      disabled={!isEditable}
                      value={draftNode.description}
                      onChange={(e) => { setDraftNode({ ...draftNode, description: e.target.value }); setDirty(true); }}
                      className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] disabled:opacity-60"
                    />
                  </div>
                </div>

                {isEditable && (
                  <div className="flex justify-end gap-2 pt-2 border-t border-slate-100 dark:border-slate-800">
                    <button
                      type="button"
                      onClick={() => execCommand('clone', selectedNode)}
                      className="px-3 py-1.5 rounded-md border border-slate-200 dark:border-slate-700 text-xs font-medium hover:bg-slate-50 dark:hover:bg-slate-800 cursor-pointer"
                    >
                      Clone Item
                    </button>
                    <button
                      type="button"
                      disabled={draftDuplicateCheck.hasExactDuplicate}
                      onClick={handleSaveDraftNode}
                      className="px-3.5 py-1.5 rounded-md bg-[#16a34a] text-white text-xs font-semibold hover:bg-[#084543] disabled:opacity-45 cursor-pointer"
                    >
                      Save Properties
                    </button>
                  </div>
                )}
              </div>
            )}

            {/* TAB 2: OBJECTIVES */}
            {detailTab === 'objectives' && (
              <div className="space-y-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-xs text-slate-500 dark:text-slate-400 tabular-nums">
                    {childObjectives.length} Objective(s) · Combined Weight:{' '}
                    <strong>{childObjectives.reduce((s, o) => s + o.weightPct, 0).toFixed(1)}%</strong>
                  </span>
                  {isEditable && (
                    <div className="flex items-center gap-1.5">
                      <button
                        type="button"
                        onClick={() => execCommand('add-objective', selectedNode)}
                        className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-[#16a34a] text-white text-xs font-semibold cursor-pointer"
                      >
                        <Plus className="w-3 h-3" /> Add Objective
                      </button>
                      {selectedNode?.type === 'PERSPECTIVE' && (
                        <button
                          type="button"
                          onClick={() => autoRebalanceSiblings('OBJECTIVE', selectedNode.id)}
                          className="inline-flex items-center gap-1 px-2.5 py-1 rounded border border-slate-200 dark:border-slate-700 text-xs font-medium cursor-pointer"
                        >
                          <Scale className="w-3 h-3" /> Rebalance
                        </button>
                      )}
                    </div>
                  )}
                </div>
                <div className="divide-y divide-slate-100 dark:divide-slate-800 border border-slate-200 dark:border-slate-800 rounded-lg overflow-hidden">
                  {childObjectives.map((obj) => (
                    <button
                      key={obj.id}
                      type="button"
                      onClick={() => setSelectedId(obj.id)}
                      className="w-full text-left px-3 py-2.5 hover:bg-slate-50 dark:hover:bg-slate-800/40 flex items-center justify-between gap-2 cursor-pointer"
                    >
                      <div className="min-w-0">
                        <div className="text-xs font-bold text-[#16a34a] dark:text-teal-400 font-mono">{obj.code}</div>
                        <div className="text-xs font-medium text-slate-800 dark:text-slate-100 truncate">{obj.name}</div>
                        <div className="text-[11px] text-slate-500">{obj.ownerPerson} · {obj.ownerUnit}</div>
                      </div>
                      <div className="text-right shrink-0">
                        <div className="text-xs font-bold tabular-nums">{obj.weightPct.toFixed(1)}%</div>
                        <StatusText status={obj.status} />
                      </div>
                    </button>
                  ))}
                  {!childObjectives.length && (
                    <div className="p-6 text-center text-xs text-slate-500">No objectives under this node yet.</div>
                  )}
                </div>
              </div>
            )}

            {/* TAB 3: KPIs */}
            {detailTab === 'kpis' && (
              <div className="space-y-3">
                {selectedNode?.type === 'KPI' ? (
                  <div className="space-y-3 text-xs">
                    <div className="flex flex-wrap gap-1.5">
                      {isEditable && (
                        <>
                          <button
                            type="button"
                            onClick={() => setQuarterlyTargetNodeId(selectedNode.id)}
                            className="px-2.5 py-1.5 rounded bg-[#16a34a] text-white font-semibold cursor-pointer"
                          >
                            Edit Quarterly Targets
                          </button>
                          <button
                            type="button"
                            onClick={() => setFormulaModalNodeId(selectedNode.id)}
                            className="px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 font-medium cursor-pointer"
                          >
                            Scoring Formula &amp; Evidence
                          </button>
                        </>
                      )}
                    </div>
                    <div className="border border-slate-200 dark:border-slate-800 rounded-lg divide-y divide-slate-100 dark:divide-slate-800">
                      {[
                        ['KPI Scoring Type', selectedNode.kpiType ?? 'HIGHER_IS_BETTER'],
                        ['Accumulation & Cadence', `${selectedNode.accumulation ?? 'PERIOD_RATE'} · ${selectedNode.frequency ?? 'QUARTERLY'}`],
                        ['Baseline -> Annual Target', `${selectedNode.baseline ?? 0} -> ${selectedNode.annualTarget ?? 100} ${selectedNode.unitMeasure ?? '%'}`],
                        ['Quarterly Breakdown', `Q1: ${selectedNode.q1Target ?? '—'} | Q2: ${selectedNode.q2Target ?? '—'} | Q3: ${selectedNode.q3Target ?? '—'} | Q4: ${selectedNode.q4Target ?? '—'}`],
                        ['Floor / Stretch Cap', `${selectedNode.floorPct ?? 0}% / ${selectedNode.capPct ?? 120}%`],
                        ['Data Source', selectedNode.dataSource ?? 'HCMIS / IFMIS'],
                        ['Evidence Policy', `${selectedNode.evidenceRequired ?? 'OPTIONAL'} (Min: ${selectedNode.minVerification ?? 'MANAGER'})`],
                        ['Formula Expression', selectedNode.formulaExpression ?? '(Actual / Target) * 100'],
                      ].map(([lbl, val]) => (
                        <div key={lbl} className="px-3 py-2 flex items-center justify-between gap-3">
                          <span className="text-slate-500 font-medium">{lbl}</span>
                          <span className="font-semibold text-slate-800 dark:text-slate-100 tabular-nums text-right">{val}</span>
                        </div>
                      ))}
                    </div>
                  </div>
                ) : (
                  <>
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-xs text-slate-500 tabular-nums">
                        {childKpis.length} KPI(s) · Weight Sum: <strong>{childKpis.reduce((s, k) => s + k.weightPct, 0).toFixed(1)}%</strong>
                      </span>
                      {isEditable && (
                        <div className="flex items-center gap-1.5">
                          <button
                            type="button"
                            onClick={() => execCommand('add-kpi', selectedNode)}
                            className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-[#16a34a] text-white text-xs font-semibold cursor-pointer"
                          >
                            <Plus className="w-3 h-3" /> Add KPI
                          </button>
                          {selectedNode?.type === 'OBJECTIVE' && (
                            <button
                              type="button"
                              onClick={() => autoRebalanceSiblings('KPI', selectedNode.id)}
                              className="inline-flex items-center gap-1 px-2.5 py-1 rounded border border-slate-200 dark:border-slate-700 text-xs font-medium cursor-pointer"
                            >
                              <Scale className="w-3 h-3" /> Rebalance
                            </button>
                          )}
                        </div>
                      )}
                    </div>
                    <div className="divide-y divide-slate-100 dark:divide-slate-800 border border-slate-200 dark:border-slate-800 rounded-lg overflow-hidden">
                      {childKpis.map((k) => (
                        <button
                          key={k.id}
                          type="button"
                          onClick={() => setSelectedId(k.id)}
                          className="w-full text-left px-3 py-2.5 hover:bg-slate-50 dark:hover:bg-slate-800/40 flex items-center justify-between gap-2 cursor-pointer"
                        >
                          <div className="min-w-0">
                            <div className="text-xs font-bold text-emerald-700 dark:text-emerald-400 font-mono">{k.code}</div>
                            <div className="text-xs font-medium text-slate-800 dark:text-slate-100 truncate">{k.name}</div>
                            <div className="text-[11px] text-slate-500 tabular-nums">
                              Target: {k.annualTarget ?? '—'} {k.unitMeasure ?? '%'} · {k.frequency ?? 'QUARTERLY'}
                            </div>
                          </div>
                          <div className="text-right shrink-0">
                            <div className="text-xs font-bold tabular-nums">{k.weightPct.toFixed(1)}%</div>
                            <StatusText status={k.status} />
                          </div>
                        </button>
                      ))}
                    </div>
                  </>
                )}
              </div>
            )}

            {/* TAB 4: SETTINGS & AUDIT LOG */}
            {detailTab === 'settings' && (
              <div className="space-y-4 text-xs">
                <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e] space-y-2">
                  <div className="font-semibold text-slate-800 dark:text-slate-100 flex items-center justify-between">
                    <span>Weight Rules &amp; Validation (±{activePlan.weightTolerancePct}%)</span>
                    <span className={weightSummary.valid ? 'text-emerald-600' : 'text-amber-600'}>
                      {weightSummary.valid ? 'VALIDATED' : `${weightSummary.issues.length} WARNING(S)`}
                    </span>
                  </div>
                  {weightSummary.issues.length > 0 && (
                    <ul className="list-disc pl-4 text-amber-700 dark:text-amber-300 space-y-0.5">
                      {weightSummary.issues.map((iss, idx) => (
                        <li key={idx}>{iss}</li>
                      ))}
                    </ul>
                  )}
                  {isEditable && (
                    <div className="flex flex-wrap gap-1.5 pt-1">
                      <button
                        type="button"
                        onClick={() => autoRebalanceSiblings('PERSPECTIVE', nodes.find((n) => n.type === 'PLAN')?.id ?? null)}
                        className="px-2.5 py-1 rounded border border-slate-300 dark:border-slate-700 bg-white dark:bg-[#151e29] font-medium cursor-pointer"
                      >
                        Balance Perspectives (100%)
                      </button>
                      {selectedNode && (selectedNode.type === 'PERSPECTIVE' || selectedNode.type === 'OBJECTIVE') && (
                        <button
                          type="button"
                          onClick={() => autoRebalanceSiblings(selectedNode.type === 'PERSPECTIVE' ? 'OBJECTIVE' : 'KPI', selectedNode.id)}
                          className="px-2.5 py-1 rounded border border-slate-300 dark:border-slate-700 bg-white dark:bg-[#151e29] font-medium cursor-pointer"
                        >
                          Balance Children (100%)
                        </button>
                      )}
                    </div>
                  )}
                </div>

                <div className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e] space-y-2">
                  <div className="font-semibold text-slate-800 dark:text-slate-100 flex items-center justify-between">
                    <span>BSC Perspective &amp; Duplicate Audit</span>
                    <span className={perspectiveIntegrity.valid ? 'text-emerald-600' : 'text-red-600'}>
                      {perspectiveIntegrity.valid
                        ? 'VALIDATED'
                        : `${perspectiveIntegrity.issues.length} ISSUE(S)`}
                    </span>
                  </div>
                  <div className="grid grid-cols-3 gap-2 text-[11px] text-slate-600 dark:text-slate-300 tabular-nums">
                    <div>Checked: <strong className="text-slate-900 dark:text-slate-100">{perspectiveIntegrity.totalChecked}</strong></div>
                    <div>Unclassified: <strong className={perspectiveIntegrity.unclassifiedCount > 0 ? 'text-red-600' : 'text-emerald-600'}>{perspectiveIntegrity.unclassifiedCount}</strong></div>
                    <div>Duplicates: <strong className={perspectiveIntegrity.duplicateCount > 0 ? 'text-red-600' : 'text-emerald-600'}>{perspectiveIntegrity.duplicateCount}</strong></div>
                  </div>
                  {perspectiveIntegrity.mismatchCount > 0 && (
                    <div className="text-[11px] text-red-600 dark:text-red-400 tabular-nums">
                      Cross-perspective mismatches: <strong>{perspectiveIntegrity.mismatchCount}</strong>
                    </div>
                  )}
                  {perspectiveIntegrity.issues.length > 0 ? (
                    <ul className="list-disc pl-4 text-red-700 dark:text-red-300 space-y-0.5 max-h-36 overflow-y-auto">
                      {perspectiveIntegrity.issues.map((iss, idx) => (
                        <li key={`${iss.id}-${iss.kind}-${idx}`}>{iss.message}</li>
                      ))}
                    </ul>
                  ) : (
                    <p className="text-[11px] text-slate-500 dark:text-slate-400">
                      All Objectives and KPIs are classified under Financial, Customer, Internal Business Processes, or Learning and Growth with no duplicates detected.
                    </p>
                  )}
                </div>

                <div>
                  <div className="flex items-center gap-1.5 font-semibold text-slate-800 dark:text-slate-200 mb-2">
                    <History className="w-3.5 h-3.5 text-[#16a34a]" />
                    <span>Recent Plan Change Ledger</span>
                  </div>
                  <div className="border border-slate-200 dark:border-slate-800 rounded-lg divide-y divide-slate-100 dark:divide-slate-800 max-h-56 overflow-y-auto">
                    {historyLogs.map((h) => (
                      <div key={h.id} className="px-3 py-2 space-y-0.5">
                        <div className="flex items-center justify-between">
                          <span className="font-mono font-bold text-[#16a34a] dark:text-teal-400">{h.code} · {h.event}</span>
                          <span className="text-[11px] text-slate-400 tabular-nums">{h.timestamp}</span>
                        </div>
                        <div className="text-slate-600 dark:text-slate-300">{h.detail}</div>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            )}
          </div>
        </div>
      </div>

      {/* C. Bottom Panel – Synchronized Strategic Plan Gantt Chart */}
      {showGantt && (
        <Panel
          title="Strategic Plan Timeline (Gantt)"
          subtitle="Synchronized with hierarchy selection · Validates date ranges & reflects updates immediately"
          action={
            <div className="flex items-center gap-1.5">
              {(['year', 'quarter', 'month', 'day'] as const).map((sc) => (
                <button
                  key={sc}
                  type="button"
                  onClick={() => setGanttScale(sc)}
                  className={`px-2.5 py-1 rounded text-xs font-semibold capitalize cursor-pointer ${
                    ganttScale === sc
                      ? 'bg-[#16a34a] text-white'
                      : 'border border-slate-200 dark:border-slate-700 text-slate-600 dark:text-slate-300 hover:bg-slate-50 dark:hover:bg-slate-800'
                  }`}
                >
                  {sc}
                </button>
              ))}
            </div>
          }
        >
          <div className="overflow-auto max-h-[340px] border border-slate-200 dark:border-slate-800 rounded-lg">
            <table className="w-full text-left border-collapse text-xs min-w-[920px]">
              <thead className="sticky top-0 z-10 bg-slate-50 dark:bg-[#0e151e] border-b border-slate-200 dark:border-slate-800 text-[11px] uppercase tracking-wider text-slate-500">
                <tr>
                  <th className="py-2 px-3 w-72">Strategic Element</th>
                  <th className="py-2 px-2.5 w-32">Start Date</th>
                  <th className="py-2 px-2.5 w-32">End Date</th>
                  <th className="py-2 px-2.5 w-20 text-right">Duration</th>
                  <th className="py-2 px-3">
                    <div className="flex justify-between text-[10px] font-semibold">
                      {ganttTicks.map((t, idx) => (
                        <span key={idx}>{t}</span>
                      ))}
                    </div>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                {visibleTreeRows.map(({ node, depth, hasChildren }) => {
                  const sMs = new Date(node.startDate).getTime();
                  const eMs = new Date(node.endDate).getTime();
                  const invalid = Number.isNaN(sMs) || Number.isNaN(eMs) || eMs < sMs;
                  const days = invalid ? 0 : Math.round((eMs - sMs) / 86400000) + 1;
                  const leftPct = Math.max(0, Math.min(97, ((sMs - ganttBounds.minMs) / ganttBounds.span) * 100));
                  const widthPct = invalid ? 8 : Math.max(3, Math.min(100 - leftPct, ((eMs - sMs) / ganttBounds.span) * 100));
                  const badge = getTypeStyle(node.type);
                  const isSel = selectedNode?.id === node.id;

                  return (
                    <tr
                      key={node.id}
                      onClick={() => setSelectedId(node.id)}
                      className={`cursor-pointer ${
                        invalid
                          ? 'bg-red-50/70 dark:bg-red-950/30'
                          : isSel
                          ? 'bg-[#16a34a]/10 dark:bg-teal-500/15'
                          : 'hover:bg-slate-50 dark:hover:bg-slate-800/40'
                      }`}
                    >
                      <td className="py-1.5 pr-2" style={{ paddingLeft: `${10 + depth * 16}px` }}>
                        <div className="flex items-center gap-1 truncate max-w-[260px]">
                          {hasChildren && (
                            <button
                              type="button"
                              onClick={(e) => {
                                e.stopPropagation();
                                toggleExpand(node.id);
                              }}
                              className="p-0.5 rounded hover:bg-slate-200 dark:hover:bg-slate-700 cursor-pointer"
                            >
                              {expandedIds.has(node.id) ? <ChevronDown className="w-3 h-3" /> : <ChevronRight className="w-3 h-3" />}
                            </button>
                          )}
                          <span className="font-mono font-bold text-[11px] text-slate-500">{node.code}</span>
                          <span className="truncate font-medium">{node.name}</span>
                        </div>
                      </td>
                      <td className="py-1.5 px-2">
                        <input
                          type="date"
                          disabled={!isEditable}
                          value={node.startDate}
                          onClick={(e) => e.stopPropagation()}
                          onChange={(e) => updateNodeDate(node, 'startDate', e.target.value)}
                          className="w-full px-1.5 py-0.5 rounded border border-slate-200 dark:border-slate-700 bg-transparent tabular-nums text-[11px] disabled:opacity-60"
                        />
                      </td>
                      <td className="py-1.5 px-2">
                        <input
                          type="date"
                          disabled={!isEditable}
                          value={node.endDate}
                          onClick={(e) => e.stopPropagation()}
                          onChange={(e) => updateNodeDate(node, 'endDate', e.target.value)}
                          className="w-full px-1.5 py-0.5 rounded border border-slate-200 dark:border-slate-700 bg-transparent tabular-nums text-[11px] disabled:opacity-60"
                        />
                      </td>
                      <td className="py-1.5 px-2 text-right font-semibold tabular-nums">
                        {invalid ? <span className="text-red-600">Invalid</span> : `${days}d`}
                      </td>
                      <td className="py-1.5 px-3">
                        <div className="relative h-5 bg-slate-100 dark:bg-[#0e151e] rounded overflow-hidden">
                          <div
                            style={{ left: `${leftPct}%`, width: `${widthPct}%` }}
                            title={`${node.code}: ${node.startDate} -> ${node.endDate}`}
                            className={`absolute top-0.5 bottom-0.5 rounded px-1.5 flex items-center text-[10px] font-bold text-white truncate ${
                              invalid ? 'bg-red-600' : badge.bar
                            }`}
                          >
                            {node.code}
                          </div>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </Panel>
      )}

      {/* Right-Click Context Menu */}
      {contextMenu && (
        <div
          onClick={(e) => e.stopPropagation()}
          style={{ left: contextMenu.x, top: contextMenu.y }}
          className="fixed z-50 w-60 bg-white dark:bg-[#151e29] border border-slate-200 dark:border-slate-700 rounded-lg shadow-xl py-1 text-xs"
        >
          <div className="px-3 py-1.5 border-b border-slate-100 dark:border-slate-800 text-[11px] font-bold text-slate-500 uppercase tracking-wider truncate">
            {contextMenu.node.type}: {contextMenu.node.code}
          </div>
          {contextItems.map((it) => (
            <React.Fragment key={it.id}>
              {it.sep && <div className="my-1 border-t border-slate-100 dark:border-slate-800" />}
              <button
                type="button"
                disabled={it.disabled}
                onClick={() => {
                  const target = contextMenu.node;
                  setContextMenu(null);
                  execCommand(it.id, target);
                }}
                className={`w-full px-3 py-1.5 text-left flex items-center gap-2 hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40 cursor-pointer ${
                  it.danger ? 'text-red-600 dark:text-red-400' : 'text-slate-700 dark:text-slate-200'
                }`}
              >
                {it.icon}
                <span>{it.label}</span>
              </button>
            </React.Fragment>
          ))}
        </div>
      )}

      {/* Modal: Add Element */}
      <ModalDialog
        open={!!addModal}
        onClose={() => setAddModal(null)}
        title={`Add ${addModal?.type ?? 'Element'}`}
        subtitle={
          addModal?.type === 'OBJECTIVE' || addModal?.type === 'KPI'
            ? 'Mandatory Balanced Scorecard perspective classification with real-time duplicate detection'
            : undefined
        }
        maxWidth="max-w-xl"
      >
        <form onSubmit={handleCreateNode} className="space-y-3 text-xs">
          {(addModal?.type === 'OBJECTIVE' || addModal?.type === 'KPI') && (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 p-2.5 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50/70 dark:bg-[#0e151e]">
              <div>
                <label className="block font-semibold mb-1">
                  BSC Perspective <span className="text-red-500">*</span>
                </label>
                <select
                  required
                  value={addForm.perspective}
                  onChange={(e) => {
                    const nextPersp = e.target.value;
                    setAddForm((f) => ({ ...f, perspective: nextPersp }));
                    if (addModal.type === 'OBJECTIVE') {
                      const matchPerspNode = nodes.find(
                        (n) =>
                          n.type === 'PERSPECTIVE' &&
                          normalizePerspective(n.name) === normalizePerspective(nextPersp)
                      );
                      if (matchPerspNode) {
                        setAddModal({ ...addModal, parentId: matchPerspNode.id });
                      }
                    } else if (addModal.type === 'KPI') {
                      const firstObjInPersp = nodes.find(
                        (n) =>
                          n.type === 'OBJECTIVE' &&
                          resolveNodePerspective(n, nodes) === normalizePerspective(nextPersp)
                      );
                      setAddModal({ ...addModal, parentId: firstObjInPersp?.id ?? null });
                    }
                  }}
                  className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#151e29]"
                >
                  <option value="">Select perspective…</option>
                  {CANONICAL_PERSPECTIVES.map((p) => (
                    <option key={p.code} value={p.code}>
                      {p.label}
                    </option>
                  ))}
                </select>
              </div>
              {addModal.type === 'KPI' && (
                <div>
                  <label className="block font-semibold mb-1">
                    Parent Objective (filtered) <span className="text-red-500">*</span>
                  </label>
                  <select
                    required
                    value={addModal.parentId ?? ''}
                    onChange={(e) => setAddModal({ ...addModal, parentId: e.target.value || null })}
                    className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#151e29]"
                  >
                    <option value="">Select objective…</option>
                    {nodes
                      .filter(
                        (n) =>
                          n.type === 'OBJECTIVE' &&
                          (!addForm.perspective ||
                            resolveNodePerspective(n, nodes) === normalizePerspective(addForm.perspective))
                      )
                      .map((o) => (
                        <option key={o.id} value={o.id}>
                          {o.code} — {o.name.slice(0, 38)}
                        </option>
                      ))}
                  </select>
                </div>
              )}
              {addModal.type === 'OBJECTIVE' && (
                <div className="flex items-end text-[11px] text-slate-500 dark:text-slate-400">
                  Only objectives under{' '}
                  <strong className="mx-1 text-slate-700 dark:text-slate-200">
                    {normalizePerspective(addForm.perspective)
                      ? PERSPECTIVE_LABEL_MAP[normalizePerspective(addForm.perspective)!]
                      : 'the selected perspective'}
                  </strong>{' '}
                  are checked &amp; linked.
                </div>
              )}
            </div>
          )}

          {(addModal?.type === 'OBJECTIVE' || addModal?.type === 'KPI') && (
            <DuplicateWarningBanner
              entityLabel={addModal.type === 'OBJECTIVE' ? 'Objective' : 'KPI'}
              result={addDuplicateCheck}
              onReuse={handleReuseMatch}
            />
          )}

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block font-semibold mb-1">Code</label>
              <input
                type="text"
                required
                value={addForm.code}
                onChange={(e) => setAddForm({ ...addForm, code: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              />
            </div>
            <div>
              <label className="block font-semibold mb-1">Weight (%)</label>
              <input
                type="number"
                min={0}
                max={100}
                step={0.1}
                disabled={addModal?.type === 'PLAN'}
                value={addForm.weightPct}
                onChange={(e) => setAddForm({ ...addForm, weightPct: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              />
            </div>
            <div className="col-span-2">
              <label className="block font-semibold mb-1">Name / Title</label>
              <input
                type="text"
                required
                placeholder={
                  addModal?.type === 'OBJECTIVE'
                    ? 'e.g., Ensure uninterrupted availability of vital medicines'
                    : addModal?.type === 'KPI'
                    ? 'e.g., Essential Medicines Line-Item Availability Rate'
                    : ''
                }
                value={addForm.name}
                onChange={(e) => setAddForm({ ...addForm, name: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              />
            </div>
            <div>
              <label className="block font-semibold mb-1">Start Date</label>
              <input
                type="date"
                required
                value={addForm.startDate}
                onChange={(e) => setAddForm({ ...addForm, startDate: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              />
            </div>
            <div>
              <label className="block font-semibold mb-1">End Date</label>
              <input
                type="date"
                required
                value={addForm.endDate}
                onChange={(e) => setAddForm({ ...addForm, endDate: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              />
            </div>
            <div>
              <label className="block font-semibold mb-1">Owner Unit</label>
              <select
                value={addForm.ownerUnit}
                onChange={(e) => setAddForm({ ...addForm, ownerUnit: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              >
                {ORG_UNITS.map((u) => (
                  <option key={u.id} value={u.name}>{u.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block font-semibold mb-1">Owner</label>
              <select
                value={addForm.ownerPerson}
                onChange={(e) => setAddForm({ ...addForm, ownerPerson: e.target.value })}
                className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
              >
                {PEOPLE_POOL.map((p) => (
                  <option key={p} value={p}>{p}</option>
                ))}
              </select>
            </div>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setAddModal(null)} className="px-3 py-1.5 rounded border border-slate-200 dark:border-slate-700 cursor-pointer">
              Cancel
            </button>
            <button
              type="submit"
              disabled={
                (addModal?.type === 'OBJECTIVE' || addModal?.type === 'KPI') &&
                (!addForm.perspective ||
                  addDuplicateCheck.hasExactDuplicate ||
                  (addModal.type === 'KPI' && !addModal.parentId))
              }
              className="px-4 py-1.5 rounded bg-[#16a34a] text-white font-semibold disabled:opacity-45 cursor-pointer"
            >
              Create
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Save As New Plan */}
      <ModalDialog open={saveAsOpen} onClose={() => setSaveAsOpen(false)} title="Save Strategic Plan As">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!saveAsForm.code.trim() || !saveAsForm.label.trim()) return;
            const nextCycleId = `cyc-${Date.now()}`;
            const copiedNodes = nodes.map((n) => ({
              ...n,
              id: `${nextCycleId}-${n.id}`,
              parentId: n.parentId ? `${nextCycleId}-${n.parentId}` : null,
              code: n.type === 'PLAN' ? saveAsForm.code.trim() : n.code,
              name: n.type === 'PLAN' ? saveAsForm.label.trim() : n.name,
              status: 'DRAFT' as const,
            }));
            setPlans((p) => ({
              ...p,
              [nextCycleId]: {
                ...activePlan,
                cycleId: nextCycleId,
                code: saveAsForm.code.trim(),
                label: saveAsForm.label.trim(),
                status: 'DRAFT',
                nodes: copiedNodes,
              },
            }));
            setActiveCycleId(nextCycleId);
            setSelectedId(copiedNodes[0].id);
            setSaveAsOpen(false);
            notify(`Saved plan snapshot as ${saveAsForm.code.trim()}.`);
          }}
          className="space-y-3 text-xs"
        >
          <div>
            <label className="block font-semibold mb-1">New Plan Code</label>
            <input
              type="text"
              required
              value={saveAsForm.code}
              onChange={(e) => setSaveAsForm({ ...saveAsForm, code: e.target.value })}
              className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
            />
          </div>
          <div>
            <label className="block font-semibold mb-1">New Plan Name</label>
            <input
              type="text"
              required
              value={saveAsForm.label}
              onChange={(e) => setSaveAsForm({ ...saveAsForm, label: e.target.value })}
              className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]"
            />
          </div>
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setSaveAsOpen(false)} className="px-3 py-1.5 rounded border border-slate-200 dark:border-slate-700 cursor-pointer">
              Cancel
            </button>
            <button type="submit" className="px-4 py-1.5 rounded bg-[#16a34a] text-white font-semibold cursor-pointer">
              Save As Plan
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Configure Weight */}
      <ModalDialog open={!!weightNode} onClose={() => setWeightModalNodeId(null)} title={`Configure Weight — ${weightNode?.code ?? ''}`}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!weightNode) return;
            const val = Math.max(0, Math.min(100, Number(weightInput) || 0));
            commitNodesMutation(
              (prev) => prev.map((n) => (n.id === weightNode.id ? { ...n, weightPct: val } : n)),
              'WEIGHT_UPDATED',
              weightNode,
              `Updated weight of ${weightNode.code} to ${val}%.`
            );
            setWeightModalNodeId(null);
            notify(`Updated ${weightNode.code} weight to ${val}%.`);
          }}
          className="space-y-3 text-xs"
        >
          <div>
            <label className="block font-semibold mb-1">Weight (%)</label>
            <input
              type="number"
              min={0}
              max={100}
              step={0.1}
              required
              value={weightInput}
              onChange={(e) => setWeightInput(e.target.value)}
              className="w-full px-2.5 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums"
            />
          </div>
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setWeightModalNodeId(null)} className="px-3 py-1.5 rounded border border-slate-200 dark:border-slate-700 cursor-pointer">
              Cancel
            </button>
            <button type="submit" className="px-4 py-1.5 rounded bg-[#16a34a] text-white font-semibold cursor-pointer">
              Apply Weight
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Modal: Annual & Quarterly KPI Targets */}
      <ModalDialog open={!!quarterlyNode} onClose={() => setQuarterlyTargetNodeId(null)} title={`Targets — ${quarterlyNode?.code ?? ''}`}>
        {quarterlyNode && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              const fd = new FormData(e.currentTarget);
              commitNodesMutation(
                (prev) =>
                  prev.map((n) =>
                    n.id === quarterlyNode.id
                      ? {
                          ...n,
                          baseline: Number(fd.get('baseline')),
                          annualTarget: Number(fd.get('annualTarget')),
                          q1Target: Number(fd.get('q1')),
                          q2Target: Number(fd.get('q2')),
                          q3Target: Number(fd.get('q3')),
                          q4Target: Number(fd.get('q4')),
                        }
                      : n
                  ),
                'TARGETS_UPDATED',
                quarterlyNode,
                `Updated annual and quarterly targets for ${quarterlyNode.code}.`
              );
              setQuarterlyTargetNodeId(null);
              notify(`Saved targets for ${quarterlyNode.code}.`);
            }}
            className="space-y-3 text-xs"
          >
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block font-semibold mb-1">Baseline</label>
                <input name="baseline" type="number" step="0.1" defaultValue={quarterlyNode.baseline ?? 0} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Annual Target</label>
                <input name="annualTarget" type="number" step="0.1" defaultValue={quarterlyNode.annualTarget ?? 100} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Q1 Target</label>
                <input name="q1" type="number" step="0.1" defaultValue={quarterlyNode.q1Target ?? 25} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Q2 Target</label>
                <input name="q2" type="number" step="0.1" defaultValue={quarterlyNode.q2Target ?? 50} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Q3 Target</label>
                <input name="q3" type="number" step="0.1" defaultValue={quarterlyNode.q3Target ?? 75} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Q4 Target</label>
                <input name="q4" type="number" step="0.1" defaultValue={quarterlyNode.q4Target ?? 100} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
            </div>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setQuarterlyTargetNodeId(null)} className="px-3 py-1.5 rounded border border-slate-200 dark:border-slate-700 cursor-pointer">
                Cancel
              </button>
              <button type="submit" className="px-4 py-1.5 rounded bg-[#16a34a] text-white font-semibold cursor-pointer">
                Save Targets
              </button>
            </div>
          </form>
        )}
      </ModalDialog>

      {/* Modal: KPI Measurement, Formula, Data Source & Evidence */}
      <ModalDialog open={!!formulaNode} onClose={() => setFormulaModalNodeId(null)} title={`KPI Governance — ${formulaNode?.code ?? ''}`}>
        {formulaNode && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              const fd = new FormData(e.currentTarget);
              commitNodesMutation(
                (prev) =>
                  prev.map((n) =>
                    n.id === formulaNode.id
                      ? {
                          ...n,
                          frequency: String(fd.get('frequency')) as DesignerNode['frequency'],
                          kpiType: String(fd.get('kpiType')) as DesignerNode['kpiType'],
                          floorPct: Number(fd.get('floorPct')),
                          capPct: Number(fd.get('capPct')),
                          dataSource: String(fd.get('dataSource')),
                          evidenceRequired: String(fd.get('evidenceRequired')) as DesignerNode['evidenceRequired'],
                          formulaExpression: String(fd.get('formulaExpression')),
                        }
                      : n
                  ),
                'KPI_GOVERNANCE_UPDATED',
                formulaNode,
                `Updated scoring formula, data source, and evidence policy for ${formulaNode.code}.`
              );
              setFormulaModalNodeId(null);
              notify(`Updated KPI governance for ${formulaNode.code}.`);
            }}
            className="space-y-3 text-xs"
          >
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block font-semibold mb-1">Scoring Type</label>
                <select name="kpiType" defaultValue={formulaNode.kpiType ?? 'HIGHER_IS_BETTER'} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]">
                  <option value="HIGHER_IS_BETTER">HIGHER_IS_BETTER</option>
                  <option value="LOWER_IS_BETTER">LOWER_IS_BETTER</option>
                  <option value="EXACT_TARGET">EXACT_TARGET</option>
                  <option value="MILESTONE_BASED">MILESTONE_BASED</option>
                  <option value="BINARY_COMPLETION">BINARY_COMPLETION</option>
                </select>
              </div>
              <div>
                <label className="block font-semibold mb-1">Measurement Frequency</label>
                <select name="frequency" defaultValue={formulaNode.frequency ?? 'QUARTERLY'} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]">
                  <option value="DAILY">DAILY</option>
                  <option value="WEEKLY">WEEKLY</option>
                  <option value="MONTHLY">MONTHLY</option>
                  <option value="QUARTERLY">QUARTERLY</option>
                  <option value="ANNUAL">ANNUAL</option>
                </select>
              </div>
              <div>
                <label className="block font-semibold mb-1">Floor (%)</label>
                <input name="floorPct" type="number" defaultValue={formulaNode.floorPct ?? 0} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Cap (%)</label>
                <input name="capPct" type="number" defaultValue={formulaNode.capPct ?? 120} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] tabular-nums" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Data Source</label>
                <input name="dataSource" type="text" defaultValue={formulaNode.dataSource ?? 'HCMIS / IFMIS'} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]" />
              </div>
              <div>
                <label className="block font-semibold mb-1">Evidence Policy</label>
                <select name="evidenceRequired" defaultValue={formulaNode.evidenceRequired ?? 'MANDATORY'} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e]">
                  <option value="MANDATORY">MANDATORY</option>
                  <option value="OPTIONAL">OPTIONAL</option>
                </select>
              </div>
              <div className="col-span-2">
                <label className="block font-semibold mb-1">Scoring Formula</label>
                <input name="formulaExpression" type="text" defaultValue={formulaNode.formulaExpression ?? '(Actual / Target) * 100'} className="w-full px-2 py-1.5 rounded border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0e151e] font-mono" />
              </div>
            </div>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setFormulaModalNodeId(null)} className="px-3 py-1.5 rounded border border-slate-200 dark:border-slate-700 cursor-pointer">
                Cancel
              </button>
              <button type="submit" className="px-4 py-1.5 rounded bg-[#16a34a] text-white font-semibold cursor-pointer">
                Save Configuration
              </button>
            </div>
          </form>
        )}
      </ModalDialog>
    </div>
  );
}
