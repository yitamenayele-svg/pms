/**
 * Dedicated Balanced Scorecard (BSC) Perspective Classification & Duplicate Prevention Module.
 *
 * Enforces mandatory association of every Strategic Objective and KPI with one of the
 * four canonical Balanced Scorecard perspectives:
 *  - Financial
 *  - Customer
 *  - Internal Business Processes
 *  - Learning and Growth
 *
 * Provides perspective normalization across legacy naming variants, strict perspective
 * filtering, cross-perspective integrity checks, and real-time duplicate / near-duplicate
 * detection with reuse recommendations.
 */

export type CanonicalPerspectiveCode =
  | 'FINANCIAL'
  | 'CUSTOMER'
  | 'INTERNAL_PROCESS'
  | 'LEARNING_GROWTH';

export interface CanonicalPerspectiveMeta {
  code: CanonicalPerspectiveCode;
  shortCode: 'FIN' | 'CUS' | 'INT' | 'LRN';
  label: string;
  description: string;
  badgeCls: string;
  dotColor: string;
  aliases: string[];
}

export const CANONICAL_PERSPECTIVES: readonly CanonicalPerspectiveMeta[] = [
  {
    code: 'FINANCIAL',
    shortCode: 'FIN',
    label: 'Financial',
    description: 'Stewardship, RDF collection efficiency, cost optimization, and sustainability.',
    badgeCls:
      'bg-emerald-50 text-emerald-800 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800/70',
    dotColor: '#16a34a',
    aliases: [
      'financial',
      'finance',
      'fin',
      'f',
      'financial stewardship',
      'financial sustainability',
      'fiscal',
      'bsc-fin',
      'p-fin',
    ],
  },
  {
    code: 'CUSTOMER',
    shortCode: 'CUS',
    label: 'Customer',
    description: 'Beneficiary impact, essential medicine availability, and facility satisfaction.',
    badgeCls:
      'bg-sky-50 text-sky-800 border-sky-200 dark:bg-sky-950/50 dark:text-sky-300 dark:border-sky-800/70',
    dotColor: '#0284c7',
    aliases: [
      'customer',
      'cus',
      'cust',
      'c',
      'customer & health impact',
      'customer and health impact',
      'customer & stakeholder',
      'stakeholder',
      'bsc-cus',
      'p-cust',
    ],
  },
  {
    code: 'INTERNAL_PROCESS',
    shortCode: 'INT',
    label: 'Internal Business Processes',
    description: 'Procurement velocity, cold-chain integrity, warehousing, and last-mile delivery.',
    badgeCls:
      'bg-violet-50 text-violet-800 border-violet-200 dark:bg-violet-950/50 dark:text-violet-300 dark:border-violet-800/70',
    dotColor: '#7c3aed',
    aliases: [
      'internal business processes',
      'internal business process',
      'internal process',
      'internal processes',
      'internal supply process',
      'supply process & cold-chain',
      'int',
      'proc',
      'process',
      'internal',
      'bsc-int',
      'p-proc',
    ],
  },
  {
    code: 'LEARNING_GROWTH',
    shortCode: 'LRN',
    label: 'Learning and Growth',
    description: 'Digital automation, HCMIS readiness, workforce capability, and leadership bench.',
    badgeCls:
      'bg-amber-50 text-amber-800 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800/70',
    dotColor: '#d97706',
    aliases: [
      'learning and growth',
      'learning & growth',
      'learning, digital & growth',
      'learning digital and growth',
      'learning',
      'growth',
      'lrn',
      'learn',
      'lg',
      'l&g',
      'bsc-lrn',
      'p-learn',
    ],
  },
] as const;

export const PERSPECTIVE_LABEL_MAP: Record<CanonicalPerspectiveCode, string> = {
  FINANCIAL: 'Financial',
  CUSTOMER: 'Customer',
  INTERNAL_PROCESS: 'Internal Business Processes',
  LEARNING_GROWTH: 'Learning and Growth',
};

/** Normalize any perspective name, short code, or legacy alias to a canonical code. */
export function normalizePerspective(
  input?: string | null
): CanonicalPerspectiveCode | null {
  if (!input) return null;
  const raw = input.trim().toLowerCase().replace(/\s+/g, ' ');
  if (!raw) return null;

  for (const meta of CANONICAL_PERSPECTIVES) {
    if (
      raw === meta.code.toLowerCase() ||
      raw === meta.shortCode.toLowerCase() ||
      raw === meta.label.toLowerCase() ||
      meta.aliases.includes(raw)
    ) {
      return meta.code;
    }
  }

  // Fuzzy keyword fallback for descriptive labels like "Internal Supply & Logistics"
  if (raw.includes('financ') || raw.includes('stewardship') || raw.includes('budget')) {
    return 'FINANCIAL';
  }
  if (raw.includes('customer') || raw.includes('stakeholder') || raw.includes('health impact')) {
    return 'CUSTOMER';
  }
  if (raw.includes('internal') || raw.includes('process') || raw.includes('supply chain') || raw.includes('cold-chain')) {
    return 'INTERNAL_PROCESS';
  }
  if (raw.includes('learning') || raw.includes('growth') || raw.includes('talent') || raw.includes('digital')) {
    return 'LEARNING_GROWTH';
  }
  return null;
}

export function getPerspectiveMeta(
  input?: string | null
): CanonicalPerspectiveMeta | null {
  const code = normalizePerspective(input);
  if (!code) return null;
  return CANONICAL_PERSPECTIVES.find((p) => p.code === code) ?? null;
}

export function getCanonicalPerspectiveLabel(input?: string | null): string {
  const code = normalizePerspective(input);
  return code ? PERSPECTIVE_LABEL_MAP[code] : '';
}

export function isSamePerspective(
  a?: string | null,
  b?: string | null
): boolean {
  const na = normalizePerspective(a);
  const nb = normalizePerspective(b);
  return na !== null && nb !== null && na === nb;
}

export function normalizeCode(code?: string | null): string {
  return (code ?? '').trim().toUpperCase().replace(/\s+/g, '');
}

const STOP_WORDS = new Set([
  'the',
  'and',
  'for',
  'of',
  'to',
  'in',
  'a',
  'an',
  'by',
  'with',
  'on',
  'at',
  'across',
  'rate',
  'pct',
  'percentage',
]);

export function normalizeText(text?: string | null): string {
  return (text ?? '')
    .toLowerCase()
    .replace(/\[[^\]]+\]/g, ' ') // strip tier prefixes like [IT Dept]
    .replace(/[^a-z0-9\s]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

function tokenizeSignificant(text: string): string[] {
  return normalizeText(text)
    .split(' ')
    .filter((w) => w.length > 2 && !STOP_WORDS.has(w));
}

/** Returns token-overlap similarity score between 0 and 1. */
export function computeTitleSimilarity(a: string, b: string): number {
  const na = normalizeText(a);
  const nb = normalizeText(b);
  if (!na || !nb) return 0;
  if (na === nb) return 1;
  if (na.length >= 10 && nb.length >= 10 && (na.includes(nb) || nb.includes(na))) {
    return 0.85;
  }
  const ta = new Set(tokenizeSignificant(a));
  const tb = new Set(tokenizeSignificant(b));
  if (ta.size === 0 || tb.size === 0) return 0;
  let shared = 0;
  ta.forEach((tok) => {
    if (tb.has(tok)) shared++;
  });
  const union = new Set([...ta, ...tb]).size;
  const jaccard = union > 0 ? shared / union : 0;
  const containment = shared / Math.min(ta.size, tb.size);
  return Math.max(jaccard, shared >= 2 ? containment * 0.85 : 0);
}

export type DuplicateMatchReason = 'EXACT_CODE' | 'EXACT_TITLE' | 'SIMILAR_TITLE';

export interface DuplicateMatchItem {
  id: string;
  code: string;
  title: string;
  perspective: CanonicalPerspectiveCode;
  perspectiveLabel: string;
  matchReason: DuplicateMatchReason;
  similarity: number;
  ownerUnit?: string;
  objectiveCode?: string;
  source?: string;
}

export interface DuplicateCheckResult {
  perspectiveCode: CanonicalPerspectiveCode | null;
  hasExactDuplicate: boolean;
  hasSimilarMatch: boolean;
  matches: DuplicateMatchItem[];
}

export interface ObjectiveCandidate {
  id: string;
  code: string;
  title: string;
  perspective?: string | null;
  ownerUnit?: string;
  source?: string;
}

export interface KpiCandidate {
  id: string;
  code: string;
  name: string;
  perspective?: string | null;
  objectiveCode?: string;
  source?: string;
}

export interface PerspectiveValidationOutcome {
  valid: boolean;
  canonicalPerspective: CanonicalPerspectiveCode | null;
  canonicalLabel: string;
  error: string | null;
}

/**
 * Validate mandatory Balanced Scorecard perspective association for an Objective or KPI.
 * Also enforces that a KPI's assigned perspective matches its linked Strategic Objective.
 */
export function validatePerspectiveAssociation(
  entityType: 'OBJECTIVE' | 'KPI',
  input: {
    perspective?: string | null;
    objectivePerspective?: string | null;
    objectiveCode?: string | null;
  }
): PerspectiveValidationOutcome {
  const canonical = normalizePerspective(input.perspective);
  if (!canonical) {
    return {
      valid: false,
      canonicalPerspective: null,
      canonicalLabel: '',
      error: `Mandatory Balanced Scorecard Perspective required. Assign this ${entityType === 'OBJECTIVE' ? 'Strategic Objective' : 'KPI'} to Financial, Customer, Internal Business Processes, or Learning and Growth.`,
    };
  }
  const canonicalLabel = PERSPECTIVE_LABEL_MAP[canonical];

  if (entityType === 'KPI' && input.objectivePerspective) {
    const objCanonical = normalizePerspective(input.objectivePerspective);
    if (!objCanonical) {
      return {
        valid: false,
        canonicalPerspective: canonical,
        canonicalLabel,
        error: `Parent objective ${input.objectiveCode ?? ''} is missing a valid Balanced Scorecard perspective classification.`,
      };
    }
    if (objCanonical !== canonical) {
      return {
        valid: false,
        canonicalPerspective: canonical,
        canonicalLabel,
        error: `Perspective mismatch: KPI is classified under "${canonicalLabel}", but objective ${input.objectiveCode ?? ''} belongs to "${PERSPECTIVE_LABEL_MAP[objCanonical]}". Select an objective under "${canonicalLabel}" instead.`,
      };
    }
  }

  return {
    valid: true,
    canonicalPerspective: canonical,
    canonicalLabel,
    error: null,
  };
}

/** Filter any list of perspective-tagged records strictly to one canonical BSC perspective. */
export function filterByPerspective<T extends { perspective?: string | null }>(
  items: readonly T[],
  perspective?: string | null
): T[] {
  const target = normalizePerspective(perspective);
  if (!target) return [];
  return items.filter((item) => normalizePerspective(item.perspective) === target);
}

/**
 * Detect exact and near-duplicate Strategic Objectives within the same canonical BSC perspective.
 * Also catches globally duplicate Objective codes across perspectives.
 */
export function findDuplicateObjectives(
  draft: { code?: string; title?: string; perspective?: string | null },
  existing: readonly ObjectiveCandidate[],
  excludeId?: string | null
): DuplicateCheckResult {
  const pCode = normalizePerspective(draft.perspective);
  const normCode = normalizeCode(draft.code);
  const normTitle = normalizeText(draft.title);
  const matches: DuplicateMatchItem[] = [];
  const seenIds = new Set<string>();

  if (!normCode && !normTitle) {
    return {
      perspectiveCode: pCode,
      hasExactDuplicate: false,
      hasSimilarMatch: false,
      matches: [],
    };
  }

  for (const item of existing) {
    if (excludeId && item.id === excludeId) continue;
    if (seenIds.has(item.id)) continue;

    const itemPersp = normalizePerspective(item.perspective);
    const samePersp = pCode !== null && itemPersp === pCode;
    const itemCode = normalizeCode(item.code);
    const itemNormTitle = normalizeText(item.title);

    // Exact code duplicate check (checked globally and within perspective)
    if (normCode && itemCode && normCode === itemCode && normCode.length >= 3) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.title,
        perspective: itemPersp ?? pCode ?? 'CUSTOMER',
        perspectiveLabel: itemPersp ? PERSPECTIVE_LABEL_MAP[itemPersp] : item.perspective ?? 'Unclassified',
        matchReason: 'EXACT_CODE',
        similarity: 1,
        ownerUnit: item.ownerUnit,
        source: item.source,
      });
      continue;
    }

    // Only enforce title duplication/reuse suggestions within the same BSC perspective
    if (!samePersp || !normTitle || !itemNormTitle) continue;

    if (normTitle === itemNormTitle) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.title,
        perspective: itemPersp!,
        perspectiveLabel: PERSPECTIVE_LABEL_MAP[itemPersp!],
        matchReason: 'EXACT_TITLE',
        similarity: 1,
        ownerUnit: item.ownerUnit,
        source: item.source,
      });
      continue;
    }

    const sim = computeTitleSimilarity(draft.title ?? '', item.title);
    if (normTitle.length >= 6 && sim >= 0.48) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.title,
        perspective: itemPersp!,
        perspectiveLabel: PERSPECTIVE_LABEL_MAP[itemPersp!],
        matchReason: 'SIMILAR_TITLE',
        similarity: sim,
        ownerUnit: item.ownerUnit,
        source: item.source,
      });
    }
  }

  matches.sort((a, b) => {
    const rank = (r: DuplicateMatchReason) => (r === 'EXACT_CODE' ? 0 : r === 'EXACT_TITLE' ? 1 : 2);
    return rank(a.matchReason) - rank(b.matchReason) || b.similarity - a.similarity;
  });

  const hasExactDuplicate = matches.some(
    (m) => m.matchReason === 'EXACT_CODE' || m.matchReason === 'EXACT_TITLE'
  );
  const hasSimilarMatch = matches.some((m) => m.matchReason === 'SIMILAR_TITLE');

  return {
    perspectiveCode: pCode,
    hasExactDuplicate,
    hasSimilarMatch,
    matches: matches.slice(0, 5),
  };
}

/**
 * Detect exact and near-duplicate KPIs within the same canonical BSC perspective.
 * Also catches duplicate KPI codes globally.
 */
export function findDuplicateKpis(
  draft: { code?: string; name?: string; perspective?: string | null },
  existing: readonly KpiCandidate[],
  excludeId?: string | null
): DuplicateCheckResult {
  const pCode = normalizePerspective(draft.perspective);
  const normCode = normalizeCode(draft.code);
  const normName = normalizeText(draft.name);
  const matches: DuplicateMatchItem[] = [];
  const seenIds = new Set<string>();

  if (!normCode && !normName) {
    return {
      perspectiveCode: pCode,
      hasExactDuplicate: false,
      hasSimilarMatch: false,
      matches: [],
    };
  }

  for (const item of existing) {
    if (excludeId && item.id === excludeId) continue;
    if (seenIds.has(item.id)) continue;

    const itemPersp = normalizePerspective(item.perspective);
    const samePersp = pCode !== null && itemPersp === pCode;
    const itemCode = normalizeCode(item.code);
    const itemNormName = normalizeText(item.name);

    if (normCode && itemCode && normCode === itemCode && normCode.length >= 3) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.name,
        perspective: itemPersp ?? pCode ?? 'CUSTOMER',
        perspectiveLabel: itemPersp ? PERSPECTIVE_LABEL_MAP[itemPersp] : item.perspective ?? 'Unclassified',
        matchReason: 'EXACT_CODE',
        similarity: 1,
        objectiveCode: item.objectiveCode,
        source: item.source,
      });
      continue;
    }

    if (!samePersp || !normName || !itemNormName) continue;

    if (normName === itemNormName) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.name,
        perspective: itemPersp!,
        perspectiveLabel: PERSPECTIVE_LABEL_MAP[itemPersp!],
        matchReason: 'EXACT_TITLE',
        similarity: 1,
        objectiveCode: item.objectiveCode,
        source: item.source,
      });
      continue;
    }

    const sim = computeTitleSimilarity(draft.name ?? '', item.name);
    if (normName.length >= 6 && sim >= 0.48) {
      seenIds.add(item.id);
      matches.push({
        id: item.id,
        code: item.code,
        title: item.name,
        perspective: itemPersp!,
        perspectiveLabel: PERSPECTIVE_LABEL_MAP[itemPersp!],
        matchReason: 'SIMILAR_TITLE',
        similarity: sim,
        objectiveCode: item.objectiveCode,
        source: item.source,
      });
    }
  }

  matches.sort((a, b) => {
    const rank = (r: DuplicateMatchReason) => (r === 'EXACT_CODE' ? 0 : r === 'EXACT_TITLE' ? 1 : 2);
    return rank(a.matchReason) - rank(b.matchReason) || b.similarity - a.similarity;
  });

  const hasExactDuplicate = matches.some(
    (m) => m.matchReason === 'EXACT_CODE' || m.matchReason === 'EXACT_TITLE'
  );
  const hasSimilarMatch = matches.some((m) => m.matchReason === 'SIMILAR_TITLE');

  return {
    perspectiveCode: pCode,
    hasExactDuplicate,
    hasSimilarMatch,
    matches: matches.slice(0, 5),
  };
}

/**
 * Validate that a child objective/KPI preserves its parent's Balanced Scorecard
 * perspective when cascading across organizational, departmental, team, or individual tiers.
 * When no parent perspective is supplied (top-level objective), validates that the
 * item itself has a mandatory canonical BSC perspective.
 */
export function validateCascadePerspectiveMatch(
  parentPerspective?: string | null,
  childPerspective?: string | null,
  contextLabel?: string
): PerspectiveValidationOutcome {
  const target = contextLabel ? ` "${contextLabel}"` : '';
  const childCode = normalizePerspective(childPerspective);
  if (!childCode) {
    return {
      valid: false,
      canonicalPerspective: null,
      canonicalLabel: '',
      error: `Mandatory Balanced Scorecard Perspective required for${target || ' this cascaded item'}. Assign it to Financial, Customer, Internal Business Processes, or Learning and Growth.`,
    };
  }
  const childLabel = PERSPECTIVE_LABEL_MAP[childCode];

  if (parentPerspective) {
    const parentCode = normalizePerspective(parentPerspective);
    if (!parentCode) {
      return {
        valid: false,
        canonicalPerspective: childCode,
        canonicalLabel: childLabel,
        error: `Parent item is missing a valid Balanced Scorecard perspective classification; cannot cascade${target}.`,
      };
    }
    if (parentCode !== childCode) {
      return {
        valid: false,
        canonicalPerspective: childCode,
        canonicalLabel: childLabel,
        error: `Cross-perspective cascade blocked: parent belongs to "${PERSPECTIVE_LABEL_MAP[parentCode]}", but${target || ' the child item'} is classified under "${childLabel}". Preserve the original perspective when cascading.`,
      };
    }
  }

  return {
    valid: true,
    canonicalPerspective: childCode,
    canonicalLabel: childLabel,
    error: null,
  };
}

export interface PerspectiveTreeNode {
  id: string;
  code: string;
  name: string;
  type: 'OBJECTIVE' | 'KPI';
  perspective?: string | null;
  parentId?: string | null;
  parentCode?: string | null;
  parentPerspective?: string | null;
}

export interface PerspectiveTreeIssue {
  id: string;
  code: string;
  name: string;
  type: 'OBJECTIVE' | 'KPI';
  kind: 'UNCLASSIFIED' | 'PERSPECTIVE_MISMATCH' | 'DUPLICATE_CODE' | 'DUPLICATE_TITLE';
  perspective: CanonicalPerspectiveCode | null;
  message: string;
}

export interface PerspectiveTreeAudit {
  valid: boolean;
  totalChecked: number;
  unclassifiedCount: number;
  mismatchCount: number;
  duplicateCount: number;
  issues: PerspectiveTreeIssue[];
}

/**
 * Audit an entire strategy plan tree of Objectives and KPIs for:
 *  1. Mandatory canonical BSC perspective classification
 *  2. Parent-child perspective consistency (preserving perspective through cascading)
 *  3. Duplicate codes (globally) and duplicate titles/names within the same perspective
 */
export function validatePerspectiveTree(
  items: readonly PerspectiveTreeNode[]
): PerspectiveTreeAudit {
  const issues: PerspectiveTreeIssue[] = [];
  let unclassifiedCount = 0;
  let mismatchCount = 0;
  let duplicateCount = 0;

  const seenObjCodes = new Map<string, string>();
  const seenKpiCodes = new Map<string, string>();
  const seenObjTitles = new Map<string, string>();
  const seenKpiTitles = new Map<string, string>();

  for (const item of items) {
    const pCode = normalizePerspective(item.perspective);
    const label = item.type === 'OBJECTIVE' ? 'Objective' : 'KPI';

    if (!pCode) {
      unclassifiedCount++;
      issues.push({
        id: item.id,
        code: item.code,
        name: item.name,
        type: item.type,
        kind: 'UNCLASSIFIED',
        perspective: null,
        message: `${label} ${item.code} ("${item.name}") is missing a canonical Balanced Scorecard perspective.`,
      });
    } else if (item.parentPerspective) {
      const parentP = normalizePerspective(item.parentPerspective);
      if (parentP && parentP !== pCode) {
        mismatchCount++;
        issues.push({
          id: item.id,
          code: item.code,
          name: item.name,
          type: item.type,
          kind: 'PERSPECTIVE_MISMATCH',
          perspective: pCode,
          message: `${label} ${item.code} is under "${PERSPECTIVE_LABEL_MAP[pCode]}" while parent ${item.parentCode ?? ''} is under "${PERSPECTIVE_LABEL_MAP[parentP]}".`,
        });
      }
    }

    const normCode = normalizeCode(item.code);
    if (normCode.length >= 3) {
      const codeMap = item.type === 'OBJECTIVE' ? seenObjCodes : seenKpiCodes;
      const existingCodeRef = codeMap.get(normCode);
      if (existingCodeRef) {
        duplicateCount++;
        issues.push({
          id: item.id,
          code: item.code,
          name: item.name,
          type: item.type,
          kind: 'DUPLICATE_CODE',
          perspective: pCode,
          message: `Duplicate ${label.toLowerCase()} code "${item.code}" conflicts with existing ${existingCodeRef}.`,
        });
      } else {
        codeMap.set(normCode, `${label} "${item.name}"`);
      }
    }

    const normTitle = normalizeText(item.name);
    if (pCode && normTitle.length >= 4) {
      const titleKey = `${pCode}::${normTitle}`;
      const titleMap = item.type === 'OBJECTIVE' ? seenObjTitles : seenKpiTitles;
      const existingTitleRef = titleMap.get(titleKey);
      if (existingTitleRef) {
        duplicateCount++;
        issues.push({
          id: item.id,
          code: item.code,
          name: item.name,
          type: item.type,
          kind: 'DUPLICATE_TITLE',
          perspective: pCode,
          message: `Duplicate ${label.toLowerCase()} title "${item.name}" under ${PERSPECTIVE_LABEL_MAP[pCode]} matches ${existingTitleRef}.`,
        });
      } else {
        titleMap.set(titleKey, `${item.code}`);
      }
    }
  }

  return {
    valid: issues.length === 0,
    totalChecked: items.length,
    unclassifiedCount,
    mismatchCount,
    duplicateCount,
    issues,
  };
}

