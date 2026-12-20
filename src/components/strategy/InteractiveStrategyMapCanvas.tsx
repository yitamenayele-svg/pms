import React, { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import {
  ArrowDownUp,
  ArrowUpRight,
  Cpu,
  DollarSign,
  Eye,
  EyeOff,
  GitBranch,
  Link2,
  Plus,
  RotateCcw,
  Settings2,
  Trash2,
  Users,
} from 'lucide-react';
import type { PerspectivePerformance } from '../../types/epms';
import type { KpiCatalogueRecord, StrategicObjectiveRecord } from '../../data/epmsViewsData';
import { normalizePerspective } from '../../utils/perspectiveValidation';
import { DataTable, ModalDialog, ScoreValue, StatusText } from '../ui/WorkspacePrimitives';

export interface CausalVectorLink {
  id: string;
  fromCode: string; // Lower-tier / enabling objective code
  toCode: string;   // Higher-tier / outcome objective code
  strength: 'DIRECT' | 'ENABLING';
  rationale: string;
}

export const DEFAULT_CAUSAL_LINKS: CausalVectorLink[] = [
  {
    id: 'clink-1',
    fromCode: 'SO-L1',
    toCode: 'SO-P3',
    strength: 'DIRECT',
    rationale: 'Real-time HCMIS replenishment across 19 hubs directly enforces FEFO batch accuracy and eliminates bin-card variances.',
  },
  {
    id: 'clink-2',
    fromCode: 'SO-L1',
    toCode: 'SO-P2',
    strength: 'ENABLING',
    rationale: 'Digital ERP/telemetry automation enables continuous cold-chain sensor monitoring and rapid excursion alerts.',
  },
  {
    id: 'clink-3',
    fromCode: 'SO-L2',
    toCode: 'SO-P1',
    strength: 'DIRECT',
    rationale: 'Certified supply chain specialists and succession depth accelerate international tender evaluation cycles.',
  },
  {
    id: 'clink-4',
    fromCode: 'SO-L2',
    toCode: 'SO-P2',
    strength: 'ENABLING',
    rationale: 'Trained cold-chain engineers sustain fleet readiness and last-mile delivery SLA compliance.',
  },
  {
    id: 'clink-5',
    fromCode: 'SO-P1',
    toCode: 'SO-C1',
    strength: 'DIRECT',
    rationale: 'Shorter port-to-warehouse tender cycles prevent stock-outs of vital and essential tracer pharmaceuticals.',
  },
  {
    id: 'clink-6',
    fromCode: 'SO-P2',
    toCode: 'SO-C1',
    strength: 'DIRECT',
    rationale: 'Uninterrupted cold-chain logistics safeguard vaccine and insulin potency through regional distribution.',
  },
  {
    id: 'clink-7',
    fromCode: 'SO-P3',
    toCode: 'SO-C2',
    strength: 'DIRECT',
    rationale: 'Accurate FEFO warehouse inventory lifts public health facility order fill-rates and fulfillment reliability.',
  },
  {
    id: 'clink-8',
    fromCode: 'SO-P3',
    toCode: 'SO-F2',
    strength: 'DIRECT',
    rationale: 'Strict FEFO stock rotation directly minimizes near-expiry write-offs and procurement waste.',
  },
  {
    id: 'clink-9',
    fromCode: 'SO-C1',
    toCode: 'SO-F1',
    strength: 'DIRECT',
    rationale: 'Consistent availability of essential medicines drives Revolving Drug Fund (RDF) turnover and timely collections.',
  },
  {
    id: 'clink-10',
    fromCode: 'SO-C2',
    toCode: 'SO-F1',
    strength: 'ENABLING',
    rationale: 'High hospital satisfaction and order fill-rates strengthen credit receivable collection discipline.',
  },
  {
    id: 'clink-11',
    fromCode: 'SO-C1',
    toCode: 'SO-F2',
    strength: 'ENABLING',
    rationale: 'Predictable demand fulfillment optimizes bulk tender lot sizing and lowers unit procurement costs.',
  },
];

interface Point {
  x: number;
  y: number;
}

interface ComputedPath {
  link: CausalVectorLink;
  d: string;
  mid: Point;
  inActiveChain: boolean;
  isHovered: boolean;
}

interface TierMeta {
  key: string;
  matchName: string;
  shortLabel: string;
  tierNumber: string;
  accentHex: string;
  badgeClass: string;
  cardRingClass: string;
  icon: React.ReactNode;
}

const PERSPECTIVE_TIERS: TierMeta[] = [
  {
    key: 'FIN',
    matchName: 'Financial Stewardship',
    shortLabel: 'Outcome Tier · Financial',
    tierNumber: 'Tier 4',
    accentHex: '#d97706',
    badgeClass: 'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/40 dark:text-amber-300 dark:border-amber-800/70',
    cardRingClass: 'border-amber-200/90 dark:border-amber-800/60',
    icon: <DollarSign className="w-3.5 h-3.5" />,
  },
  {
    key: 'CUS',
    matchName: 'Customer & Health Impact',
    shortLabel: 'Value Tier · Customer & Health',
    tierNumber: 'Tier 3',
    accentHex: '#16a34a',
    badgeClass: 'bg-emerald-50 text-emerald-800 border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-300 dark:border-emerald-800/70',
    cardRingClass: 'border-emerald-200/90 dark:border-emerald-800/60',
    icon: <Users className="w-3.5 h-3.5" />,
  },
  {
    key: 'INT',
    matchName: 'Internal Supply Process',
    shortLabel: 'Execution Tier · Internal Process',
    tierNumber: 'Tier 2',
    accentHex: '#0284c7',
    badgeClass: 'bg-sky-50 text-sky-800 border-sky-200 dark:bg-sky-950/40 dark:text-sky-300 dark:border-sky-800/70',
    cardRingClass: 'border-sky-200/90 dark:border-sky-800/60',
    icon: <Settings2 className="w-3.5 h-3.5" />,
  },
  {
    key: 'LRN',
    matchName: 'Learning, Digital & Growth',
    shortLabel: 'Foundation Tier · Learning & Growth',
    tierNumber: 'Tier 1',
    accentHex: '#7c3aed',
    badgeClass: 'bg-violet-50 text-violet-800 border-violet-200 dark:bg-violet-950/40 dark:text-violet-300 dark:border-violet-800/70',
    cardRingClass: 'border-violet-200/90 dark:border-violet-800/60',
    icon: <Cpu className="w-3.5 h-3.5" />,
  },
];

function getTierMeta(perspectiveName: string): TierMeta {
  const canonical = normalizePerspective(perspectiveName);
  if (canonical === 'FINANCIAL') return PERSPECTIVE_TIERS[0];
  if (canonical === 'CUSTOMER') return PERSPECTIVE_TIERS[1];
  if (canonical === 'INTERNAL_PROCESS') return PERSPECTIVE_TIERS[2];
  return PERSPECTIVE_TIERS[3];
}

function getScoreBadgeClasses(score: number): string {
  if (score >= 90) return 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/45 dark:text-emerald-300 dark:border-emerald-800/70';
  if (score >= 80) return 'bg-teal-50 text-teal-700 border-teal-200 dark:bg-teal-950/45 dark:text-teal-300 dark:border-teal-800/70';
  if (score >= 70) return 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/45 dark:text-amber-300 dark:border-amber-800/70';
  return 'bg-red-50 text-red-700 border-red-200 dark:bg-red-950/45 dark:text-red-300 dark:border-red-800/70';
}

export function InteractiveStrategyMapCanvas({
  perspectives,
  objectives,
  kpis,
}: {
  perspectives: PerspectivePerformance[];
  objectives: StrategicObjectiveRecord[];
  kpis: KpiCatalogueRecord[];
}) {
  const [causalLinks, setCausalLinks] = useState<CausalVectorLink[]>(DEFAULT_CAUSAL_LINKS);
  const [selectedCode, setSelectedCode] = useState<string | null>('SO-C1');
  const [hoveredLinkId, setHoveredLinkId] = useState<string | null>(null);
  const [showVectorLabels, setShowVectorLabels] = useState<boolean>(true);
  const [statusFilter, setStatusFilter] = useState<'ALL' | 'ON_TRACK' | 'AT_RISK'>('ALL');
  const [flowDirection, setFlowDirection] = useState<'OUTCOME_TOP' | 'FOUNDATION_TOP'>('OUTCOME_TOP');
  const [drillObjective, setDrillObjective] = useState<StrategicObjectiveRecord | null>(null);
  const [linkModalOpen, setLinkModalOpen] = useState(false);
  const [newLinkForm, setNewLinkForm] = useState<{
    fromCode: string;
    toCode: string;
    strength: 'DIRECT' | 'ENABLING';
    rationale: string;
  }>({
    fromCode: 'SO-L1',
    toCode: 'SO-C2',
    strength: 'ENABLING',
    rationale: '',
  });

  const canvasRef = useRef<HTMLDivElement | null>(null);
  const nodeRefs = useRef<Record<string, HTMLButtonElement | null>>({});
  const [canvasSize, setCanvasSize] = useState({ width: 0, height: 0 });
  const [computedPaths, setComputedPaths] = useState<ComputedPath[]>([]);

  // Order perspectives cleanly according to BSC hierarchy
  const orderedTiers = useMemo(() => {
    const baseOrder = flowDirection === 'OUTCOME_TOP'
      ? ['FIN', 'CUS', 'INT', 'LRN']
      : ['LRN', 'INT', 'CUS', 'FIN'];

    return baseOrder.map((tierKey) => {
      const meta = PERSPECTIVE_TIERS.find((t) => t.key === tierKey)!;
      const persp = perspectives.find(
        (p) => getTierMeta(p.name).key === tierKey
      );
      const tierObjectives = objectives.filter((o) => {
        const matchesTier = getTierMeta(o.perspective).key === tierKey;
        const matchesStatus = statusFilter === 'ALL' || o.status === statusFilter;
        return matchesTier && matchesStatus;
      });
      return {
        meta,
        perspective: persp,
        objectives: tierObjectives,
      };
    });
  }, [perspectives, objectives, statusFilter, flowDirection]);

  // Compute transitive upstream & downstream chain for selected objective
  const { activeNodeCodes, activeLinkIds, upstreamLinks, downstreamLinks } = useMemo(() => {
    if (!selectedCode) {
      return {
        activeNodeCodes: new Set<string>(),
        activeLinkIds: new Set<string>(),
        upstreamLinks: [] as CausalVectorLink[],
        downstreamLinks: [] as CausalVectorLink[],
      };
    }

    const nodes = new Set<string>([selectedCode]);
    const linkIds = new Set<string>();

    // Walk upstream (enablers -> selected)
    const upQueue = [selectedCode];
    const visitedUp = new Set<string>([selectedCode]);
    while (upQueue.length > 0) {
      const curr = upQueue.shift()!;
      for (const l of causalLinks) {
        if (l.toCode === curr) {
          linkIds.add(l.id);
          nodes.add(l.fromCode);
          if (!visitedUp.has(l.fromCode)) {
            visitedUp.add(l.fromCode);
            upQueue.push(l.fromCode);
          }
        }
      }
    }

    // Walk downstream (selected -> outcomes)
    const downQueue = [selectedCode];
    const visitedDown = new Set<string>([selectedCode]);
    while (downQueue.length > 0) {
      const curr = downQueue.shift()!;
      for (const l of causalLinks) {
        if (l.fromCode === curr) {
          linkIds.add(l.id);
          nodes.add(l.toCode);
          if (!visitedDown.has(l.toCode)) {
            visitedDown.add(l.toCode);
            downQueue.push(l.toCode);
          }
        }
      }
    }

    return {
      activeNodeCodes: nodes,
      activeLinkIds: linkIds,
      upstreamLinks: causalLinks.filter((l) => l.toCode === selectedCode),
      downstreamLinks: causalLinks.filter((l) => l.fromCode === selectedCode),
    };
  }, [selectedCode, causalLinks]);

  // Measure DOM coordinates and calculate SVG cascading Bezier vectors
  const recomputeVectors = useCallback(() => {
    const container = canvasRef.current;
    if (!container) return;

    const cRect = container.getBoundingClientRect();
    if (cRect.width === 0 || cRect.height === 0) return;

    const paths: ComputedPath[] = [];
    const tierOrder = flowDirection === 'OUTCOME_TOP'
      ? { FIN: 0, CUS: 1, INT: 2, LRN: 3 }
      : { LRN: 0, INT: 1, CUS: 2, FIN: 3 };

    const objMap = new Map(objectives.map((o) => [o.code, o]));

    causalLinks.forEach((link, idx) => {
      const fromEl = nodeRefs.current[link.fromCode];
      const toEl = nodeRefs.current[link.toCode];
      if (!fromEl || !toEl) return;

      const fRect = fromEl.getBoundingClientRect();
      const tRect = toEl.getBoundingClientRect();

      const fromObj = objMap.get(link.fromCode);
      const toObj = objMap.get(link.toCode);
      const fromTier = fromObj ? tierOrder[getTierMeta(fromObj.perspective).key as keyof typeof tierOrder] : 3;
      const toTier = toObj ? tierOrder[getTierMeta(toObj.perspective).key as keyof typeof tierOrder] : 0;

      // Slight horizontal offset fan-out so parallel vectors between shared hubs don't overlap on one point
      const fanOffset = ((idx % 3) - 1) * 14;

      let startX = fRect.left - cRect.left + fRect.width / 2 + fanOffset;
      let endX = tRect.left - cRect.left + tRect.width / 2 - fanOffset * 0.5;
      let startY: number;
      let endY: number;
      let cp1y: number;
      let cp2y: number;

      if (fromTier > toTier) {
        // Causality flows upward from lower tier to higher tier
        startY = fRect.top - cRect.top;
        endY = tRect.bottom - cRect.top + 3;
        const dy = Math.max(36, Math.abs(startY - endY) * 0.52);
        cp1y = startY - dy;
        cp2y = endY + dy;
      } else if (fromTier < toTier) {
        // Causality flows downward when Foundation Top layout is toggled
        startY = fRect.bottom - cRect.top;
        endY = tRect.top - cRect.top - 3;
        const dy = Math.max(36, Math.abs(endY - startY) * 0.52);
        cp1y = startY + dy;
        cp2y = endY - dy;
      } else {
        // Same-tier lateral link
        const goingRight = fRect.left < tRect.left;
        startX = goingRight ? fRect.right - cRect.left : fRect.left - cRect.left;
        endX = goingRight ? tRect.left - cRect.left - 3 : tRect.right - cRect.left + 3;
        startY = fRect.top - cRect.top + fRect.height / 2;
        endY = tRect.top - cRect.top + tRect.height / 2;
        cp1y = startY - 24;
        cp2y = endY - 24;
      }

      const d = `M ${startX.toFixed(1)} ${startY.toFixed(1)} C ${startX.toFixed(1)} ${cp1y.toFixed(1)}, ${endX.toFixed(1)} ${cp2y.toFixed(1)}, ${endX.toFixed(1)} ${endY.toFixed(1)}`;
      // Evaluate cubic Bezier midpoint at t = 0.5
      const midX = 0.125 * startX + 0.375 * startX + 0.375 * endX + 0.125 * endX;
      const midY = 0.125 * startY + 0.375 * cp1y + 0.375 * cp2y + 0.125 * endY;

      paths.push({
        link,
        d,
        mid: { x: midX, y: midY },
        inActiveChain: !selectedCode || activeLinkIds.has(link.id),
        isHovered: hoveredLinkId === link.id,
      });
    });

    setCanvasSize({ width: container.scrollWidth, height: container.scrollHeight });
    setComputedPaths(paths);
  }, [causalLinks, objectives, flowDirection, selectedCode, activeLinkIds, hoveredLinkId]);

  useLayoutEffect(() => {
    recomputeVectors();
  }, [recomputeVectors, statusFilter]);

  useEffect(() => {
    const container = canvasRef.current;
    if (!container) return;

    const ro = new ResizeObserver(() => {
      requestAnimationFrame(recomputeVectors);
    });
    ro.observe(container);
    window.addEventListener('resize', recomputeVectors);
    return () => {
      ro.disconnect();
      window.removeEventListener('resize', recomputeVectors);
    };
  }, [recomputeVectors]);

  const selectedObj = useMemo(
    () => objectives.find((o) => o.code === selectedCode) ?? null,
    [objectives, selectedCode]
  );

  const selectedObjKpis = useMemo(
    () => (selectedObj ? kpis.filter((k) => k.objectiveCode === selectedObj.code) : []),
    [kpis, selectedObj]
  );

  const hoveredLink = useMemo(
    () => causalLinks.find((l) => l.id === hoveredLinkId) ?? null,
    [causalLinks, hoveredLinkId]
  );

  function handleAddCausalLink(e: React.FormEvent) {
    e.preventDefault();
    if (!newLinkForm.fromCode || !newLinkForm.toCode || newLinkForm.fromCode === newLinkForm.toCode) {
      return;
    }
    const exists = causalLinks.some(
      (l) => l.fromCode === newLinkForm.fromCode && l.toCode === newLinkForm.toCode
    );
    if (exists) {
      setLinkModalOpen(false);
      return;
    }
    const created: CausalVectorLink = {
      id: `clink-${Date.now()}`,
      fromCode: newLinkForm.fromCode,
      toCode: newLinkForm.toCode,
      strength: newLinkForm.strength,
      rationale:
        newLinkForm.rationale.trim() ||
        `${newLinkForm.fromCode} drives strategic execution outcomes on ${newLinkForm.toCode}.`,
    };
    setCausalLinks((prev) => [...prev, created]);
    setSelectedCode(newLinkForm.toCode);
    setLinkModalOpen(false);
    setNewLinkForm((f) => ({ ...f, rationale: '' }));
  }

  function handleDeleteLink(linkId: string) {
    setCausalLinks((prev) => prev.filter((l) => l.id !== linkId));
    if (hoveredLinkId === linkId) setHoveredLinkId(null);
  }

  return (
    <div className="space-y-4">
      {/* Interactive Strategy Map Control Toolbar */}
      <div className="bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl px-4 py-3 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-xs font-semibold text-slate-700 dark:text-slate-200 inline-flex items-center gap-1.5 mr-1">
            <GitBranch className="w-3.5 h-3.5 text-[#16a34a]" />
            Vector Flow:
          </span>
          <button
            type="button"
            onClick={() =>
              setFlowDirection((d) => (d === 'OUTCOME_TOP' ? 'FOUNDATION_TOP' : 'OUTCOME_TOP'))
            }
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-[#0d141c] text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            <ArrowDownUp className="w-3.5 h-3.5 text-[#16a34a]" />
            <span>
              {flowDirection === 'OUTCOME_TOP'
                ? 'Financial Top → Learning Base'
                : 'Learning Top → Financial Outcome'}
            </span>
          </button>

          <div className="inline-flex rounded-lg border border-slate-200 dark:border-slate-700 p-0.5 bg-slate-50 dark:bg-[#0d141c]">
            {(['ALL', 'ON_TRACK', 'AT_RISK'] as const).map((st) => (
              <button
                key={st}
                type="button"
                onClick={() => setStatusFilter(st)}
                className={`px-2.5 py-1 rounded-md text-xs font-medium transition-colors cursor-pointer whitespace-nowrap ${
                  statusFilter === st
                    ? 'bg-[#16a34a] text-white'
                    : 'text-slate-600 dark:text-slate-300 hover:text-slate-900 dark:hover:text-white'
                }`}
              >
                {st === 'ALL' ? 'All Objectives' : st === 'ON_TRACK' ? 'On Track' : 'At Risk'}
              </button>
            ))}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setShowVectorLabels((v) => !v)}
            className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
          >
            {showVectorLabels ? <Eye className="w-3.5 h-3.5 text-[#16a34a]" /> : <EyeOff className="w-3.5 h-3.5" />}
            <span>Vector Badges</span>
          </button>

          {selectedCode && (
            <button
              type="button"
              onClick={() => setSelectedCode(null)}
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 text-xs font-medium text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
            >
              <RotateCcw className="w-3.5 h-3.5" />
              <span>Show All Vectors</span>
            </button>
          )}

          <button
            type="button"
            onClick={() => setLinkModalOpen(true)}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-[#16a34a] hover:bg-[#15803d] text-white text-xs font-semibold cursor-pointer whitespace-nowrap"
          >
            <Plus className="w-3.5 h-3.5" />
            <span>Add Causal Link</span>
          </button>
        </div>
      </div>

      {/* Legend & Live Causal Link Hover Readout */}
      <div className="flex flex-wrap items-center justify-between gap-2 px-1 text-xs">
        <div className="flex flex-wrap items-center gap-4 text-slate-600 dark:text-slate-300">
          <span className="inline-flex items-center gap-1.5">
            <span className="w-5 h-0.5 bg-[#16a34a] inline-block" />
            <span>Direct Cause-Effect Vector ({causalLinks.filter((l) => l.strength === 'DIRECT').length})</span>
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="w-5 h-0.5 border-t-2 border-dashed border-[#0284c7] inline-block" />
            <span>Enabling Vector ({causalLinks.filter((l) => l.strength === 'ENABLING').length})</span>
          </span>
          <span className="text-slate-500 dark:text-slate-400">
            Click any objective card to trace upstream enablers and downstream strategic outcomes.
          </span>
        </div>
        {hoveredLink && (
          <div className="px-2.5 py-1 rounded-md bg-emerald-50 dark:bg-emerald-950/50 border border-emerald-200 dark:border-emerald-800 text-emerald-800 dark:text-emerald-200 font-medium">
            {hoveredLink.fromCode} → {hoveredLink.toCode}: {hoveredLink.rationale}
          </div>
        )}
      </div>

      {/* Interactive Strategy Map Canvas + Inspector Layout */}
      <div className="grid grid-cols-1 xl:grid-cols-12 gap-4 items-start">
        {/* Vector Canvas (9/12 on xl when inspector visible) */}
        <div className={selectedObj ? 'xl:col-span-8' : 'xl:col-span-12'}>
          <div
            ref={canvasRef}
            className="relative rounded-xl border border-[#eaeef2] dark:border-[#22303e] bg-[#fbfcfd] dark:bg-[#0d141c] p-4 sm:p-5 overflow-x-auto"
          >
            {/* Dynamic SVG Cascading Vector Overlay */}
            <svg
              width={canvasSize.width || '100%'}
              height={canvasSize.height || '100%'}
              className="absolute inset-0 pointer-events-none z-10"
              aria-hidden="true"
            >
              <defs>
                <marker id="smap-arrow-direct" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="6.5" markerHeight="6.5" orient="auto-start-reverse">
                  <path d="M 0 1.5 L 9 5 L 0 8.5 z" fill="#16a34a" />
                </marker>
                <marker id="smap-arrow-enabling" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="6.5" markerHeight="6.5" orient="auto-start-reverse">
                  <path d="M 0 1.5 L 9 5 L 0 8.5 z" fill="#0284c7" />
                </marker>
                <marker id="smap-arrow-muted" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="5.5" markerHeight="5.5" orient="auto-start-reverse">
                  <path d="M 0 1.5 L 9 5 L 0 8.5 z" fill="#cbd5e1" />
                </marker>
              </defs>

              {computedPaths.map(({ link, d, mid, inActiveChain, isHovered }) => {
                const isDirect = link.strength === 'DIRECT';
                const strokeColor = !inActiveChain
                  ? '#cbd5e1'
                  : isDirect
                  ? '#16a34a'
                  : '#0284c7';
                const markerEnd = !inActiveChain
                  ? 'url(#smap-arrow-muted)'
                  : isDirect
                  ? 'url(#smap-arrow-direct)'
                  : 'url(#smap-arrow-enabling)';

                return (
                  <g
                    key={link.id}
                    className="pointer-events-auto cursor-pointer"
                    onMouseEnter={() => setHoveredLinkId(link.id)}
                    onMouseLeave={() => setHoveredLinkId((cur) => (cur === link.id ? null : cur))}
                    onClick={() => setSelectedCode(link.toCode)}
                  >
                    {/* Wide invisible hit target for easy hover */}
                    <path d={d} fill="none" stroke="transparent" strokeWidth={14} />
                    <path
                      d={d}
                      fill="none"
                      stroke={strokeColor}
                      strokeWidth={isHovered ? 3 : inActiveChain ? 2.2 : 1.3}
                      strokeOpacity={!inActiveChain ? 0.28 : isHovered ? 1 : 0.85}
                      strokeDasharray={isDirect ? undefined : '6 4'}
                      markerEnd={markerEnd}
                    />
                    {showVectorLabels && (inActiveChain || isHovered) && (
                      <g transform={`translate(${mid.x}, ${mid.y})`}>
                        <rect
                          x={-28}
                          y={-9}
                          width={56}
                          height={18}
                          rx={4}
                          fill={isDirect ? '#ecfdf5' : '#f0f9ff'}
                          stroke={strokeColor}
                          strokeWidth={1}
                        />
                        <text
                          textAnchor="middle"
                          dominantBaseline="central"
                          fontSize="9"
                          fontWeight="700"
                          fontFamily="monospace"
                          fill={isDirect ? '#15803d' : '#0369a1'}
                        >
                          {isDirect ? 'DIRECT' : 'ENABLE'}
                        </text>
                      </g>
                    )}
                  </g>
                );
              })}
            </svg>

            {/* Four Perspective Swimlanes */}
            <div className="relative z-20 space-y-10 min-w-[680px]">
              {orderedTiers.map(({ meta, perspective, objectives: tierObjs }) => {
                const avgScore = perspective?.avgScore ?? (
                  tierObjs.length
                    ? tierObjs.reduce((s, o) => s + o.scorePct, 0) / tierObjs.length
                    : 0
                );
                const weightPct = perspective?.weightPct ?? 25;

                return (
                  <div
                    key={meta.key}
                    className={`rounded-xl border ${meta.cardRingClass} bg-white/90 dark:bg-[#131b24]/95 p-3.5 sm:p-4`}
                  >
                    {/* Perspective Header Strip */}
                    <div className="flex flex-wrap items-center justify-between gap-2 pb-3 mb-3 border-b border-slate-100 dark:border-slate-800">
                      <div className="flex items-center gap-2.5">
                        <span
                          className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md border text-[11.5px] font-semibold ${meta.badgeClass}`}
                        >
                          {meta.icon}
                          <span>{meta.tierNumber}</span>
                        </span>
                        <div>
                          <h3 className="text-sm font-bold text-slate-900 dark:text-slate-100 leading-tight">
                            {perspective?.name ?? meta.matchName}
                          </h3>
                          <span className="text-[11px] text-slate-500 dark:text-slate-400">
                            {meta.shortLabel} · {weightPct}% BSC Weight · {tierObjs.length} Objectives
                          </span>
                        </div>
                      </div>

                      <div className="flex items-center gap-3">
                        <div className="hidden sm:flex items-center gap-2">
                          <div className="w-24 h-2 rounded-full bg-slate-100 dark:bg-slate-800 overflow-hidden">
                            <div
                              className="h-full rounded-full transition-all duration-500"
                              style={{
                                width: `${Math.min(100, avgScore)}%`,
                                backgroundColor: meta.accentHex,
                              }}
                            />
                          </div>
                          <span className="font-mono text-xs font-bold text-slate-900 dark:text-slate-100 tabular-nums">
                            {avgScore.toFixed(1)}%
                          </span>
                        </div>
                      </div>
                    </div>

                    {/* Objective Cards Grid inside Perspective */}
                    {tierObjs.length === 0 ? (
                      <div className="text-xs text-slate-400 dark:text-slate-500 py-4 text-center">
                        No strategic objectives match the selected filter in this perspective.
                      </div>
                    ) : (
                      <div
                        className={`grid gap-3.5 ${
                          tierObjs.length === 1
                            ? 'grid-cols-1 max-w-md mx-auto'
                            : tierObjs.length === 2
                            ? 'grid-cols-1 sm:grid-cols-2'
                            : 'grid-cols-1 sm:grid-cols-2 lg:grid-cols-3'
                        }`}
                      >
                        {tierObjs.map((obj) => {
                          const isSelected = selectedCode === obj.code;
                          const isDimmed = !!selectedCode && !activeNodeCodes.has(obj.code);
                          const inboundCount = causalLinks.filter((l) => l.toCode === obj.code).length;
                          const outboundCount = causalLinks.filter((l) => l.fromCode === obj.code).length;

                          return (
                            <button
                              key={obj.id}
                              ref={(el) => {
                                nodeRefs.current[obj.code] = el;
                              }}
                              type="button"
                              onClick={() =>
                                setSelectedCode((prev) => (prev === obj.code ? null : obj.code))
                              }
                              className={`text-left rounded-lg border p-3 transition-all cursor-pointer bg-white dark:bg-[#0e151e] ${
                                isSelected
                                  ? 'border-[#16a34a] ring-2 ring-[#16a34a]/25 shadow-sm'
                                  : isDimmed
                                  ? 'border-slate-200 dark:border-slate-800 opacity-40 hover:opacity-85'
                                  : 'border-slate-200 dark:border-slate-700 hover:border-[#16a34a] dark:hover:border-emerald-400'
                              }`}
                            >
                              <div className="flex items-center justify-between gap-2">
                                <span
                                  className="font-mono text-[11px] font-bold px-1.5 py-0.5 rounded bg-slate-100 dark:bg-slate-800 text-slate-800 dark:text-slate-200"
                                >
                                  {obj.code} · {obj.weightPct}%
                                </span>
                                <span
                                  className={`px-2 py-0.5 rounded border text-[11px] font-mono font-bold tabular-nums ${getScoreBadgeClasses(
                                    obj.scorePct
                                  )}`}
                                >
                                  {obj.scorePct.toFixed(1)}%
                                </span>
                              </div>

                              <div className="mt-2 text-xs font-semibold text-slate-900 dark:text-slate-100 leading-snug line-clamp-2">
                                {obj.title}
                              </div>

                              <div className="mt-2.5 pt-2 border-t border-slate-100 dark:border-slate-800 flex items-center justify-between text-[11px] text-slate-500 dark:text-slate-400">
                                <span className="truncate max-w-[140px]">{obj.ownerUnit}</span>
                                <span className="inline-flex items-center gap-2 font-mono shrink-0">
                                  <span>{obj.kpisCount} KPIs</span>
                                  <span title="Inbound / Outbound causal links">
                                    ({inboundCount}↓/{outboundCount}↑)
                                  </span>
                                </span>
                              </div>
                            </button>
                          );
                        })}
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          </div>
        </div>

        {/* Selected Objective Causal Lineage & KPI Inspector Drawer */}
        {selectedObj && (
          <aside className="xl:col-span-4 bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#22303e] rounded-xl p-4 space-y-4">
            <div className="flex items-start justify-between gap-2 pb-3 border-b border-slate-100 dark:border-slate-800">
              <div>
                <div className="flex items-center gap-2">
                  <span className="font-mono text-xs font-bold text-[#16a34a] dark:text-emerald-400">
                    {selectedObj.code}
                  </span>
                  <StatusText status={selectedObj.status} />
                </div>
                <h4 className="text-sm font-bold text-slate-900 dark:text-slate-100 mt-1 leading-snug">
                  {selectedObj.title}
                </h4>
                <div className="text-[11.5px] text-slate-500 dark:text-slate-400 mt-1">
                  {selectedObj.perspective} · Owner: {selectedObj.ownerUnit}
                </div>
              </div>
              <ScoreValue value={selectedObj.scorePct} />
            </div>

            {/* Upstream Drivers */}
            <div className="space-y-1.5">
              <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400 flex items-center justify-between">
                <span>Upstream Enablers ({upstreamLinks.length})</span>
              </div>
              {upstreamLinks.length === 0 ? (
                <div className="text-xs text-slate-400 dark:text-slate-500 py-1.5">
                  Foundation objective — no upstream feeder links.
                </div>
              ) : (
                <div className="space-y-1.5">
                  {upstreamLinks.map((l) => {
                    const src = objectives.find((o) => o.code === l.fromCode);
                    return (
                      <div
                        key={l.id}
                        className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] flex items-start justify-between gap-2"
                      >
                        <button
                          type="button"
                          onClick={() => setSelectedCode(l.fromCode)}
                          className="text-left flex-1 cursor-pointer"
                        >
                          <div className="flex items-center gap-1.5 text-xs font-semibold text-slate-800 dark:text-slate-100">
                            <span className="font-mono text-[#0284c7]">{l.fromCode}</span>
                            <span>→ {l.strength}</span>
                          </div>
                          {src && (
                            <div className="text-[11px] text-slate-600 dark:text-slate-300 mt-0.5 line-clamp-1">
                              {src.title}
                            </div>
                          )}
                          <div className="text-[10.5px] text-slate-500 dark:text-slate-400 mt-1">
                            {l.rationale}
                          </div>
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDeleteLink(l.id)}
                          aria-label={`Remove link from ${l.fromCode}`}
                          className="p-1 text-slate-400 hover:text-red-600 cursor-pointer"
                        >
                          <Trash2 className="w-3.5 h-3.5" />
                        </button>
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            {/* Downstream Strategic Impact */}
            <div className="space-y-1.5">
              <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
                Downstream Impact ({downstreamLinks.length})
              </div>
              {downstreamLinks.length === 0 ? (
                <div className="text-xs text-slate-400 dark:text-slate-500 py-1.5">
                  Top-tier strategic outcome objective.
                </div>
              ) : (
                <div className="space-y-1.5">
                  {downstreamLinks.map((l) => {
                    const dst = objectives.find((o) => o.code === l.toCode);
                    return (
                      <div
                        key={l.id}
                        className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-[#0e151e] flex items-start justify-between gap-2"
                      >
                        <button
                          type="button"
                          onClick={() => setSelectedCode(l.toCode)}
                          className="text-left flex-1 cursor-pointer"
                        >
                          <div className="flex items-center gap-1.5 text-xs font-semibold text-slate-800 dark:text-slate-100">
                            <span className="font-mono text-[#16a34a]">→ {l.toCode}</span>
                            <span>· {l.strength}</span>
                          </div>
                          {dst && (
                            <div className="text-[11px] text-slate-600 dark:text-slate-300 mt-0.5 line-clamp-1">
                              {dst.title}
                            </div>
                          )}
                          <div className="text-[10.5px] text-slate-500 dark:text-slate-400 mt-1">
                            {l.rationale}
                          </div>
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDeleteLink(l.id)}
                          aria-label={`Remove link to ${l.toCode}`}
                          className="p-1 text-slate-400 hover:text-red-600 cursor-pointer"
                        >
                          <Trash2 className="w-3.5 h-3.5" />
                        </button>
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            {/* Aligned KPIs Preview */}
            <div className="space-y-2 pt-2 border-t border-slate-100 dark:border-slate-800">
              <div className="flex items-center justify-between">
                <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
                  Aligned KPIs ({selectedObjKpis.length})
                </span>
                <button
                  type="button"
                  onClick={() => setDrillObjective(selectedObj)}
                  className="inline-flex items-center gap-1 text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
                >
                  <span>Full KPI Matrix</span>
                  <ArrowUpRight className="w-3.5 h-3.5" />
                </button>
              </div>
              {selectedObjKpis.map((k) => (
                <div
                  key={k.id}
                  className="p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 flex items-center justify-between gap-2"
                >
                  <div className="min-w-0">
                    <div className="font-mono text-[11px] font-semibold text-slate-500 dark:text-slate-400">
                      {k.code} · Target {k.target}
                      {k.unitMeasure}
                    </div>
                    <div className="text-xs font-medium text-slate-900 dark:text-slate-100 truncate">
                      {k.name}
                    </div>
                  </div>
                  <div className="text-right shrink-0">
                    <ScoreValue value={k.scorePct} />
                    <div className="text-[10.5px] font-mono text-slate-500 dark:text-slate-400 tabular-nums">
                      Act: {k.actual}
                      {k.unitMeasure}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </aside>
        )}
      </div>

      {/* Add Causal Link Modal */}
      <ModalDialog
        open={linkModalOpen}
        title="Add Strategy Map Cause-Effect Vector"
        subtitle="Connect an enabling objective to a downstream strategic outcome across BSC perspectives"
        onClose={() => setLinkModalOpen(false)}
      >
        <form onSubmit={handleAddCausalLink} className="space-y-3 text-xs">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Source (Enabling Objective)
              </span>
              <select
                value={newLinkForm.fromCode}
                onChange={(e) => setNewLinkForm((f) => ({ ...f, fromCode: e.target.value }))}
                className="mt-1 w-full px-3 py-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
              >
                {objectives.map((o) => (
                  <option key={o.id} value={o.code}>
                    {o.code} — {o.title}
                  </option>
                ))}
              </select>
            </label>

            <label className="block">
              <span className="font-semibold text-slate-700 dark:text-slate-200">
                Target (Supported Outcome)
              </span>
              <select
                value={newLinkForm.toCode}
                onChange={(e) => setNewLinkForm((f) => ({ ...f, toCode: e.target.value }))}
                className="mt-1 w-full px-3 py-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
              >
                {objectives.map((o) => (
                  <option key={o.id} value={o.code}>
                    {o.code} — {o.title}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <label className="block">
            <span className="font-semibold text-slate-700 dark:text-slate-200">Link Strength</span>
            <select
              value={newLinkForm.strength}
              onChange={(e) =>
                setNewLinkForm((f) => ({
                  ...f,
                  strength: e.target.value as 'DIRECT' | 'ENABLING',
                }))
              }
              className="mt-1 w-full px-3 py-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
            >
              <option value="DIRECT">DIRECT — Primary cause-and-effect driver</option>
              <option value="ENABLING">ENABLING — Supporting infrastructure or capability link</option>
            </select>
          </label>

          <label className="block">
            <span className="font-semibold text-slate-700 dark:text-slate-200">
              Causal Hypothesis Rationale
            </span>
            <textarea
              rows={2}
              value={newLinkForm.rationale}
              onChange={(e) => setNewLinkForm((f) => ({ ...f, rationale: e.target.value }))}
              placeholder="Explain how the source objective drives measurable gains on the target objective..."
              className="mt-1 w-full px-3 py-2 rounded-lg border border-slate-200 dark:border-slate-700 bg-white dark:bg-[#0d141c] text-slate-800 dark:text-slate-100"
            />
          </label>

          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={() => setLinkModalOpen(false)}
              className="px-3.5 py-2 rounded-lg border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 font-medium cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={newLinkForm.fromCode === newLinkForm.toCode}
              className="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg bg-[#16a34a] hover:bg-[#15803d] disabled:opacity-50 text-white font-semibold cursor-pointer"
            >
              <Link2 className="w-3.5 h-3.5" />
              <span>Create Vector Link</span>
            </button>
          </div>
        </form>
      </ModalDialog>

      {/* Objective Full KPI Drill-Down Modal */}
      <ModalDialog
        open={!!drillObjective}
        title={drillObjective ? `${drillObjective.code} — ${drillObjective.title}` : ''}
        subtitle={
          drillObjective
            ? `${drillObjective.perspective} · Owner: ${drillObjective.ownerUnit}`
            : ''
        }
        onClose={() => setDrillObjective(null)}
      >
        {drillObjective && (
          <DataTable
            rows={kpis.filter((k) => k.objectiveCode === drillObjective.code)}
            exportFilename={`StrategyMap_${drillObjective.code}_KPIs`}
            columns={[
              { key: 'code', label: 'KPI Code', width: '95px' },
              { key: 'name', label: 'KPI Measure' },
              { key: 'target', label: 'Target', align: 'right' },
              { key: 'actual', label: 'Actual', align: 'right' },
              {
                key: 'scorePct',
                label: 'Score',
                align: 'right',
                render: (k) => <ScoreValue value={k.scorePct} />,
              },
              {
                key: 'status',
                label: 'Status',
                render: (k) => <StatusText status={k.status} />,
              },
            ]}
          />
        )}
      </ModalDialog>
    </div>
  );
}
