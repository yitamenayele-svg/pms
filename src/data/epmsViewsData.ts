export interface KpiCatalogueRecord {
  id: string;
  code: string;
  name: string;
  perspective: string;
  objectiveCode: string;
  unitMeasure: string;
  polarity: 'HIGHER_BETTER' | 'LOWER_BETTER';
  weightPct: number;
  baseline: number;
  target: number;
  actual: number;
  scorePct: number;
  frequency: 'QUARTERLY' | 'MONTHLY' | 'ANNUAL';
  status: 'ACTIVE' | 'AT_RISK' | 'ON_TRACK' | 'DRAFT' | 'SUBMITTED' | 'UNDER_REVIEW' | 'APPROVED' | 'REJECTED' | 'RETURNED';
}

export interface StrategicObjectiveRecord {
  id: string;
  code: string;
  title: string;
  perspective: string;
  ownerUnit: string;
  weightPct: number;
  kpisCount: number;
  scorePct: number;
  status: 'ON_TRACK' | 'AT_RISK' | 'ACTIVE' | 'DRAFT' | 'SUBMITTED' | 'UNDER_REVIEW' | 'APPROVED' | 'REJECTED' | 'RETURNED';
}

export interface CascadeLinkRecord {
  id: string;
  parentPlan: string;
  childUnit: string;
  objectiveCode: string;
  cascadeMode: 'SHARED' | 'DIRECT_SPLIT' | 'CONTRIBUTION';
  sharedWeightPct: number;
  completenessPct: number;
  targetValue?: number | null;
  notes?: string;
  approvalStatus: 'DRAFT' | 'SUBMITTED' | 'UNDER_REVIEW' | 'APPROVED' | 'REJECTED' | 'RETURNED' | 'PENDING';
}

export interface OperationalTaskRecord {
  id: string;
  code: string;
  title: string;
  kpiCode: string;
  owner: string;
  unit: string;
  priority: 'CRITICAL' | 'HIGH' | 'MODERATE';
  dueDate: string;
  progressPct: number;
  status: 'IN_PROGRESS' | 'COMPLETED' | 'OVERDUE' | 'PENDING';
}

export interface EvidenceItemRecord {
  id: string;
  refCode: string;
  kpiName: string;
  unit: string;
  submittedBy: string;
  submittedAt: string;
  artifactName: string;
  reportedActual: string;
  status: 'PENDING' | 'VERIFIED' | 'RETURNED';
}

export interface ApprovalInboxRecord {
  id: string;
  requestCode: string;
  entityType: 'UNIT_ACTUALS' | 'PLAN_CASCADE' | 'EVIDENCE_PACK' | 'RESTATEMENT';
  subject: string;
  requester: string;
  unit: string;
  submittedAt: string;
  slaHoursLeft: number;
  status: 'PENDING' | 'APPROVED' | 'RETURNED';
}

export interface TalentNineBoxRecord {
  id: string;
  employeeCode: string;
  name: string;
  roleTitle: string;
  unit: string;
  performanceScore: number;
  potentialScore: number;
  boxLabel: string;
  readiness: 'READY_NOW' | 'ONE_TO_TWO_YRS' | 'EMERGING';
}

export interface OrgUnitRecord {
  id: string;
  code: string;
  name: string;
  parentUnit: string;
  unitType: 'HEADQUARTERS' | 'DIRECTORATE' | 'REGIONAL_HUB';
  headName: string;
  headcount: number;
  scorePct: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface EmployeeRecord {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  unitName: string;
  positionTitle: string;
  grade: string;
  supervisorName: string;
  scorePct: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface AssignmentRecord {
  id: string;
  employeeName: string;
  unitName: string;
  roleType: 'PRIMARY' | 'ACTING' | 'SCORECARD_OWNER';
  supervisorName: string;
  effectiveFrom: string;
  allocationPct: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface JobPositionRecord {
  id: string;
  code: string;
  title: string;
  jobFamily: string;
  gradeBand: string;
  kpiWeightPct: number;
  compWeightPct: number;
  incumbents: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface DelegationRecord {
  id: string;
  delegator: string;
  delegatee: string;
  scope: string;
  startDate: string;
  endDate: string;
  status: 'ACTIVE' | 'REVOKED';
}

export interface PipRecord {
  id: string;
  code: string;
  employeeName: string;
  unit: string;
  triggerScore: number;
  mentor: string;
  targetEndDate: string;
  milestonesCompleted: string;
  status: 'IN_PROGRESS' | 'COMPLETED' | 'AT_RISK';
}

export interface OkrRecord {
  id: string;
  code: string;
  objective: string;
  keyResult: string;
  alignedKpi: string;
  owner: string;
  progressPct: number;
  status: 'ON_TRACK' | 'AT_RISK' | 'COMPLETED';
}

export interface SystemPolicyRecord {
  id: string;
  key: string;
  category: string;
  value: string;
  description: string;
  status: 'ENABLED' | 'INACTIVE';
}

export interface IntegrationConnectorRecord {
  id: string;
  code: string;
  name: string;
  protocol: 'REST_OAUTH2' | 'SFTP_CSV' | 'OIDC_SCIM' | 'INTERNAL_EVENT';
  cadence: string;
  lastSync: string;
  status: 'HEALTHY' | 'ACTIVE' | 'AT_RISK';
}

export interface BackgroundJobRecord {
  id: string;
  code: string;
  name: string;
  cron: string;
  lastRun: string;
  durationSec: number;
  status: 'SUCCEEDED' | 'IN_PROGRESS' | 'FAILED';
}

export interface WorkflowDefRecord {
  id: string;
  code: string;
  name: string;
  entityType: string;
  stages: string;
  slaHours: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface CompBandRecord {
  id: string;
  grade: string;
  title: string;
  minEtb: number;
  midEtb: number;
  maxEtb: number;
  meritMultiplier: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface ComplianceHoldRecord {
  id: string;
  code: string;
  requestType: 'LEGAL_HOLD' | 'DSAR_EXPORT' | 'RETENTION_LOCK';
  subjectRef: string;
  custodian: string;
  expiresAt: string;
  status: 'ACTIVE' | 'CLOSED';
}

export interface RestatementRecord {
  id: string;
  code: string;
  kpiCode: string;
  unit: string;
  period: string;
  previousScore: number;
  proposedScore: number;
  reason: string;
  status: 'PENDING' | 'APPROVED' | 'REJECTED';
}

export interface ReportDefRecord {
  id: string;
  code: string;
  name: string;
  dataset: string;
  format: 'PDF' | 'XLSX' | 'CSV';
  schedule: string;
  lastGenerated: string;
  status: 'ACTIVE' | 'DRAFT';
}

export interface AuditTrailRecord {
  id: string;
  seq: number;
  entityType: 'SNAPSHOT' | 'KPI_ACTUAL' | 'RESTATEMENT' | 'PERIOD_LOCK';
  entityRef: string;
  eventType: string;
  actor: string;
  scoreDelta: string;
  timestamp: string;
  sha256: string;
}

export const STRATEGIC_OBJECTIVES: StrategicObjectiveRecord[] = [
  { id: 'obj-1', code: 'SO-C1', title: 'Ensure uninterrupted availability of vital & essential pharmaceuticals', perspective: 'Customer & Health Impact', ownerUnit: 'Procurement & Tender', weightPct: 18, kpisCount: 5, scorePct: 93.2, status: 'ON_TRACK' },
  { id: 'obj-2', code: 'SO-C2', title: 'Elevate public health facility satisfaction & fulfillment fill-rate', perspective: 'Customer & Health Impact', ownerUnit: 'Addis Ababa Central Hub', weightPct: 12, kpisCount: 4, scorePct: 89.4, status: 'ON_TRACK' },
  { id: 'obj-3', code: 'SO-F1', title: 'Strengthen Revolving Drug Fund (RDF) collection & working capital', perspective: 'Financial Stewardship', ownerUnit: 'Finance & Accounts', weightPct: 12, kpisCount: 4, scorePct: 86.1, status: 'ON_TRACK' },
  { id: 'obj-4', code: 'SO-F2', title: 'Optimize procurement unit cost & reduce expiry write-offs', perspective: 'Financial Stewardship', ownerUnit: 'Procurement & Tender', weightPct: 8, kpisCount: 3, scorePct: 84.3, status: 'AT_RISK' },
  { id: 'obj-5', code: 'SO-P1', title: 'Compress international tender & port-to-warehouse cycle times', perspective: 'Internal Supply Process', ownerUnit: 'Procurement & Tender', weightPct: 14, kpisCount: 5, scorePct: 85.0, status: 'AT_RISK' },
  { id: 'obj-6', code: 'SO-P2', title: 'Maintain uninterrupted cold-chain telemetry & fleet last-mile SLA', perspective: 'Internal Supply Process', ownerUnit: 'Fleet & Cold-Chain Dist.', weightPct: 13, kpisCount: 4, scorePct: 88.6, status: 'ON_TRACK' },
  { id: 'obj-7', code: 'SO-P3', title: 'Enforce FEFO warehouse accuracy & inventory variance control', perspective: 'Internal Supply Process', ownerUnit: 'Adama Regional Hub', weightPct: 8, kpisCount: 4, scorePct: 90.4, status: 'ON_TRACK' },
  { id: 'obj-8', code: 'SO-L1', title: 'Scale end-to-end HCMIS/ERP automation across 19 hubs', perspective: 'Learning, Digital & Growth', ownerUnit: 'HCMIS & Digital Ops', weightPct: 9, kpisCount: 3, scorePct: 86.7, status: 'ON_TRACK' },
  { id: 'obj-9', code: 'SO-L2', title: 'Build high-performing supply chain workforce & leadership bench', perspective: 'Learning, Digital & Growth', ownerUnit: 'HR & Talent Dev', weightPct: 6, kpisCount: 3, scorePct: 79.5, status: 'AT_RISK' },
];

export const KPI_CATALOGUE: KpiCatalogueRecord[] = [
  { id: 'kpi-1', code: 'KPI-101', name: 'Essential Medicines Line-Item Availability Rate', perspective: 'Customer & Health Impact', objectiveCode: 'SO-C1', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 10, baseline: 88.5, target: 95.0, actual: 96.4, scorePct: 101.5, frequency: 'QUARTERLY', status: 'ON_TRACK' },
  { id: 'kpi-2', code: 'KPI-102', name: 'Public Hospital Order Fill Rate (Vital Tracer List)', perspective: 'Customer & Health Impact', objectiveCode: 'SO-C2', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 8, baseline: 84.0, target: 92.0, actual: 90.8, scorePct: 98.7, frequency: 'QUARTERLY', status: 'ON_TRACK' },
  { id: 'kpi-3', code: 'KPI-201', name: 'RDF Credit Receivable Collection Efficiency', perspective: 'Financial Stewardship', objectiveCode: 'SO-F1', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 8, baseline: 79.0, target: 90.0, actual: 86.2, scorePct: 95.8, frequency: 'QUARTERLY', status: 'ON_TRACK' },
  { id: 'kpi-4', code: 'KPI-204', name: 'Pharmaceutical Expiry & Wastage Ratio', perspective: 'Financial Stewardship', objectiveCode: 'SO-F2', unitMeasure: '%', polarity: 'LOWER_BETTER', weightPct: 6, baseline: 2.8, target: 1.5, actual: 1.9, scorePct: 78.9, frequency: 'QUARTERLY', status: 'AT_RISK' },
  { id: 'kpi-5', code: 'KPI-301', name: 'International Tender Evaluation Cycle Time', perspective: 'Internal Supply Process', objectiveCode: 'SO-P1', unitMeasure: 'Days', polarity: 'LOWER_BETTER', weightPct: 8, baseline: 68, target: 45, actual: 49, scorePct: 91.8, frequency: 'QUARTERLY', status: 'ON_TRACK' },
  { id: 'kpi-6', code: 'KPI-305', name: 'Cold-Chain Temperature Excursion-Free Compliance', perspective: 'Internal Supply Process', objectiveCode: 'SO-P2', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 9, baseline: 94.2, target: 99.0, actual: 97.6, scorePct: 98.6, frequency: 'MONTHLY', status: 'ON_TRACK' },
  { id: 'kpi-7', code: 'KPI-309', name: 'Hub Inventory Cycle-Count Accuracy', perspective: 'Internal Supply Process', objectiveCode: 'SO-P3', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 6, baseline: 95.0, target: 98.5, actual: 98.2, scorePct: 99.7, frequency: 'MONTHLY', status: 'ON_TRACK' },
  { id: 'kpi-8', code: 'KPI-402', name: 'Hubs Operating Real-Time HCMIS Replenishment', perspective: 'Learning, Digital & Growth', objectiveCode: 'SO-L1', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 7, baseline: 74.0, target: 95.0, actual: 89.5, scorePct: 94.2, frequency: 'QUARTERLY', status: 'ON_TRACK' },
  { id: 'kpi-9', code: 'KPI-405', name: 'Critical Supply Roles with Certified Successors', perspective: 'Learning, Digital & Growth', objectiveCode: 'SO-L2', unitMeasure: '%', polarity: 'HIGHER_BETTER', weightPct: 6, baseline: 62.0, target: 85.0, actual: 67.5, scorePct: 79.4, frequency: 'QUARTERLY', status: 'AT_RISK' },
];

export interface KpiHistoricalLog {
  id: string;
  period: string;
  target: number;
  actual: number;
  scorePct: number;
  status: 'ON_TRACK' | 'AT_RISK' | 'ACTIVE' | 'DRAFT' | 'SUBMITTED' | 'UNDER_REVIEW' | 'APPROVED' | 'REJECTED' | 'RETURNED';
  loggedBy: string;
  loggedAt: string;
}

export interface KpiVarianceNote {
  id: string;
  date: string;
  author: string;
  role: string;
  tag: 'VARIANCE' | 'ROOT_CAUSE' | 'ACTION_PLAN' | 'VERIFIED';
  note: string;
  correctiveAction?: string;
}

export interface KpiOwnerAccountability {
  primaryOwner: string;
  ownerRole: string;
  ownerEmail: string;
  directorate: string;
  executiveSponsor: string;
  dataSteward: string;
  verificationLevel: string;
  slaCadence: string;
}

export interface KpiInspectionDetail {
  ownerAccountability: KpiOwnerAccountability;
  historicalLogs: KpiHistoricalLog[];
  varianceNotes: KpiVarianceNote[];
}

export const KPI_INSPECTION_DETAILS: Record<string, KpiInspectionDetail> = {
  'KPI-101': {
    ownerAccountability: {
      primaryOwner: 'Selamawit Tadesse',
      ownerRole: 'Director, Procurement & Tender',
      ownerEmail: 'selamawit.t@epss.gov.et',
      directorate: 'Procurement & Tender Directorate',
      executiveSponsor: 'Yitamen Ayele (Director General)',
      dataSteward: 'Tigist Hailu (Central Hub Lead)',
      verificationLevel: 'Tier-2 Verified · HCMIS Automated Snapshot',
      slaCadence: 'Quarterly Close · Cutoff Day +5',
    },
    historicalLogs: [
      { id: 'hl-101-1', period: 'Q1 FY25', target: 92.0, actual: 89.4, scorePct: 97.2, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2024-10-12 16:20' },
      { id: 'hl-101-2', period: 'Q2 FY25', target: 93.0, actual: 91.6, scorePct: 98.5, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-01-14 11:05' },
      { id: 'hl-101-3', period: 'Q3 FY25', target: 94.0, actual: 93.1, scorePct: 99.0, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-04-11 14:40' },
      { id: 'hl-101-4', period: 'Q4 FY25', target: 94.5, actual: 94.8, scorePct: 100.3, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-07-09 17:15' },
      { id: 'hl-101-5', period: 'Q1 FY26', target: 95.0, actual: 95.5, scorePct: 100.5, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-10-14 10:30' },
      { id: 'hl-101-6', period: 'Q2 FY26', target: 95.0, actual: 96.4, scorePct: 101.5, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-12-14 14:15' },
    ],
    varianceNotes: [
      {
        id: 'vn-101-1',
        date: '2025-12-14',
        author: 'Selamawit Tadesse',
        role: 'Procurement Director',
        tag: 'VERIFIED',
        note: 'Outperformed 95.0% target (+1.4 pts positive variance) following multi-year framework contracts for vital antibiotics and insulin.',
        correctiveAction: 'Maintain safety-stock buffer of 45 days at Addis & Adama hubs ahead of Q3 seasonal demand.',
      },
      {
        id: 'vn-101-2',
        date: '2025-10-15',
        author: 'Girma Tesema',
        role: 'Internal Auditor',
        tag: 'VERIFIED',
        note: 'Sample audit of 142 vital tracer SKUs confirmed 99.2% match between HCMIS bin cards and physical hub counts.',
      },
    ],
  },
  'KPI-102': {
    ownerAccountability: {
      primaryOwner: 'Tigist Hailu',
      ownerRole: 'Central Hub Manager',
      ownerEmail: 'tigist.h@epss.gov.et',
      directorate: 'Addis Ababa Central Hub',
      executiveSponsor: 'Meron Tsegaye (Deputy DG Ops)',
      dataSteward: 'Abebe Bikila (Adama Hub Manager)',
      verificationLevel: 'Tier-2 Verified · Facility Dispatch Receipts',
      slaCadence: 'Quarterly Close · Cutoff Day +4',
    },
    historicalLogs: [
      { id: 'hl-102-1', period: 'Q1 FY25', target: 88.0, actual: 84.5, scorePct: 96.0, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2024-10-11 15:10' },
      { id: 'hl-102-2', period: 'Q2 FY25', target: 89.0, actual: 86.4, scorePct: 97.1, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-01-12 09:45' },
      { id: 'hl-102-3', period: 'Q3 FY25', target: 90.0, actual: 88.2, scorePct: 98.0, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-04-10 13:20' },
      { id: 'hl-102-4', period: 'Q4 FY25', target: 91.0, actual: 89.7, scorePct: 98.6, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-07-08 16:00' },
      { id: 'hl-102-5', period: 'Q1 FY26', target: 92.0, actual: 90.1, scorePct: 97.9, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-10-13 11:25' },
      { id: 'hl-102-6', period: 'Q2 FY26', target: 92.0, actual: 90.8, scorePct: 98.7, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-12-13 16:05' },
    ],
    varianceNotes: [
      {
        id: 'vn-102-1',
        date: '2025-12-13',
        author: 'Tigist Hailu',
        role: 'Central Hub Manager',
        tag: 'VARIANCE',
        note: 'Tiny -1.2 pt gap vs 92.0% stretch target caused by 4-day customs release lag on two oncology consignments.',
        correctiveAction: 'Pre-clearance digital manifest submission activated for all Q3 air-freight lots.',
      },
    ],
  },
  'KPI-201': {
    ownerAccountability: {
      primaryOwner: 'Biniyam Tesfaye',
      ownerRole: 'Director, Finance & RDF Accounts',
      ownerEmail: 'biniyam.t@epss.gov.et',
      directorate: 'Finance & Accounts Directorate',
      executiveSponsor: 'Yitamen Ayele (Director General)',
      dataSteward: 'Rahel Desta (Treasury Accountant)',
      verificationLevel: 'Tier-3 Audited · IFMIS Ledger Reconciliation',
      slaCadence: 'Quarterly Close · Cutoff Day +7',
    },
    historicalLogs: [
      { id: 'hl-201-1', period: 'Q1 FY25', target: 85.0, actual: 79.8, scorePct: 93.9, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2024-10-15 17:00' },
      { id: 'hl-201-2', period: 'Q2 FY25', target: 86.0, actual: 81.5, scorePct: 94.8, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2025-01-16 14:30' },
      { id: 'hl-201-3', period: 'Q3 FY25', target: 88.0, actual: 83.2, scorePct: 94.5, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2025-04-14 15:50' },
      { id: 'hl-201-4', period: 'Q4 FY25', target: 89.0, actual: 84.9, scorePct: 95.4, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2025-07-11 11:15' },
      { id: 'hl-201-5', period: 'Q1 FY26', target: 90.0, actual: 85.4, scorePct: 94.9, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2025-10-16 10:05' },
      { id: 'hl-201-6', period: 'Q2 FY26', target: 90.0, actual: 86.2, scorePct: 95.8, status: 'ON_TRACK', loggedBy: 'Biniyam Tesfaye', loggedAt: '2025-12-12 09:20' },
    ],
    varianceNotes: [
      {
        id: 'vn-201-1',
        date: '2025-12-12',
        author: 'Biniyam Tesfaye',
        role: 'Finance Lead',
        tag: 'ACTION_PLAN',
        note: 'Receivable collection sits 3.8 pts below target due to delayed regional health bureau treasury settlements in Hawassa cluster.',
        correctiveAction: 'Bi-weekly automated IFMIS dunning statements and MoH fiscal clearinghouse follow-up scheduled.',
      },
    ],
  },
  'KPI-204': {
    ownerAccountability: {
      primaryOwner: 'Abebe Bikila',
      ownerRole: 'Regional Hub Operations Lead',
      ownerEmail: 'abebe.b@epss.gov.et',
      directorate: 'Procurement & Warehouse Quality',
      executiveSponsor: 'Selamawit Tadesse (Procurement Director)',
      dataSteward: 'Girma Tesema (Internal Audit)',
      verificationLevel: 'Tier-3 Audited · FEFO Write-Off Register',
      slaCadence: 'Quarterly Close · Cutoff Day +5',
    },
    historicalLogs: [
      { id: 'hl-204-1', period: 'Q1 FY25', target: 2.0, actual: 2.6, scorePct: 76.9, status: 'AT_RISK', loggedBy: 'Abebe Bikila', loggedAt: '2024-10-14 14:00' },
      { id: 'hl-204-2', period: 'Q2 FY25', target: 1.8, actual: 2.3, scorePct: 78.3, status: 'AT_RISK', loggedBy: 'Abebe Bikila', loggedAt: '2025-01-13 15:40' },
      { id: 'hl-204-3', period: 'Q3 FY25', target: 1.7, actual: 2.1, scorePct: 81.0, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2025-04-12 11:20' },
      { id: 'hl-204-4', period: 'Q4 FY25', target: 1.6, actual: 1.95, scorePct: 82.1, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-07-10 16:35' },
      { id: 'hl-204-5', period: 'Q1 FY26', target: 1.5, actual: 1.85, scorePct: 81.1, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-10-14 17:45' },
      { id: 'hl-204-6', period: 'Q2 FY26', target: 1.5, actual: 1.9, scorePct: 78.9, status: 'AT_RISK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-12-13 17:45' },
    ],
    varianceNotes: [
      {
        id: 'vn-204-1',
        date: '2025-12-13',
        author: 'Selamawit Tadesse',
        role: 'Procurement Director',
        tag: 'ROOT_CAUSE',
        note: 'Expiry wastage crept up +0.4% above the 1.5% ceiling following late customs batch reconciliation of short-dated donor kits.',
        correctiveAction: 'Enforce 18-month minimum remaining shelf-life gate at port clearance and cross-hub FEFO redistribution alerts.',
      },
      {
        id: 'vn-204-2',
        date: '2025-12-14',
        author: 'Girma Tesema',
        role: 'Internal Auditor',
        tag: 'VARIANCE',
        note: 'Restatement request RST-2026-01 logged for Q1 customs batch adjustment (-2.3 pts score impact).',
      },
    ],
  },
  'KPI-301': {
    ownerAccountability: {
      primaryOwner: 'Selamawit Tadesse',
      ownerRole: 'Director, Procurement & Tender',
      ownerEmail: 'selamawit.t@epss.gov.et',
      directorate: 'Procurement & Tender Directorate',
      executiveSponsor: 'Yitamen Ayele (Director General)',
      dataSteward: 'Dawit Bekele (Tender Analytics)',
      verificationLevel: 'Tier-2 Verified · e-GP Tender Timestamp Log',
      slaCadence: 'Quarterly Close · Cutoff Day +5',
    },
    historicalLogs: [
      { id: 'hl-301-1', period: 'Q1 FY25', target: 55, actual: 64, scorePct: 85.9, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2024-10-12 10:15' },
      { id: 'hl-301-2', period: 'Q2 FY25', target: 52, actual: 59, scorePct: 88.1, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-01-11 12:30' },
      { id: 'hl-301-3', period: 'Q3 FY25', target: 50, actual: 55, scorePct: 90.9, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-04-10 14:45' },
      { id: 'hl-301-4', period: 'Q4 FY25', target: 48, actual: 52, scorePct: 92.3, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-07-08 15:20' },
      { id: 'hl-301-5', period: 'Q1 FY26', target: 45, actual: 50, scorePct: 90.0, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-10-12 10:40' },
      { id: 'hl-301-6', period: 'Q2 FY26', target: 45, actual: 49, scorePct: 91.8, status: 'ON_TRACK', loggedBy: 'Selamawit Tadesse', loggedAt: '2025-12-14 10:40' },
    ],
    varianceNotes: [
      {
        id: 'vn-301-1',
        date: '2025-12-14',
        author: 'Selamawit Tadesse',
        role: 'Procurement Director',
        tag: 'ACTION_PLAN',
        note: 'Cycle time compressed by 19 days vs baseline (68d -> 49d), though Lot 4 technical dossier clarifications added 4 days over target.',
        correctiveAction: 'Parallelize supplier technical pre-qualification reviews inside e-GP portal to reach <= 45 days in Q3.',
      },
    ],
  },
  'KPI-305': {
    ownerAccountability: {
      primaryOwner: 'Dawit Bekele',
      ownerRole: 'Cold-Chain Operations Lead',
      ownerEmail: 'dawit.b@epss.gov.et',
      directorate: 'Fleet & Cold-Chain Distribution',
      executiveSponsor: 'Meron Tsegaye (Deputy DG Ops)',
      dataSteward: 'Yohannes Kebede (IoT Gateway Admin)',
      verificationLevel: 'Tier-1 Automated · 2–8°C IoT Telemetry Stream',
      slaCadence: 'Monthly Close · Cutoff Day +3',
    },
    historicalLogs: [
      { id: 'hl-305-1', period: 'Q1 FY25', target: 97.0, actual: 94.6, scorePct: 97.5, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2024-10-10 09:00' },
      { id: 'hl-305-2', period: 'Q2 FY25', target: 97.5, actual: 95.8, scorePct: 98.3, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2025-01-10 09:30' },
      { id: 'hl-305-3', period: 'Q3 FY25', target: 98.0, actual: 96.4, scorePct: 98.4, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2025-04-09 11:15' },
      { id: 'hl-305-4', period: 'Q4 FY25', target: 98.5, actual: 97.1, scorePct: 98.6, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2025-07-08 10:50' },
      { id: 'hl-305-5', period: 'Q1 FY26', target: 99.0, actual: 97.2, scorePct: 98.2, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2025-10-11 12:10' },
      { id: 'hl-305-6', period: 'Q2 FY26', target: 99.0, actual: 97.6, scorePct: 98.6, status: 'ON_TRACK', loggedBy: 'Dawit Bekele', loggedAt: '2025-12-13 16:05' },
    ],
    varianceNotes: [
      {
        id: 'vn-305-1',
        date: '2025-12-13',
        author: 'Dawit Bekele',
        role: 'Cold-Chain Lead',
        tag: 'ROOT_CAUSE',
        note: 'Addis Central Hub achieved 98.9%, while Hawassa depot recorded 2 brief generator switchover excursions (-1.4 pts overall gap).',
        correctiveAction: 'Hawassa backup generator commissioning log (TSK-422) escalated for completion by Dec 18.',
      },
    ],
  },
  'KPI-309': {
    ownerAccountability: {
      primaryOwner: 'Abebe Bikila',
      ownerRole: 'Adama Regional Hub Manager',
      ownerEmail: 'abebe.b@epss.gov.et',
      directorate: 'Regional Warehouse Operations',
      executiveSponsor: 'Tigist Hailu (Central Hub Lead)',
      dataSteward: 'Sara Mekonnen (Inventory Analyst)',
      verificationLevel: 'Tier-2 Verified · Physical Cycle-Count Sheets',
      slaCadence: 'Monthly Close · Cutoff Day +4',
    },
    historicalLogs: [
      { id: 'hl-309-1', period: 'Q1 FY25', target: 97.0, actual: 95.4, scorePct: 98.4, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2024-10-11 16:00' },
      { id: 'hl-309-2', period: 'Q2 FY25', target: 97.5, actual: 96.2, scorePct: 98.7, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2025-01-11 15:10' },
      { id: 'hl-309-3', period: 'Q3 FY25', target: 98.0, actual: 97.1, scorePct: 99.1, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2025-04-10 17:00' },
      { id: 'hl-309-4', period: 'Q4 FY25', target: 98.0, actual: 97.6, scorePct: 99.6, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2025-07-08 14:30' },
      { id: 'hl-309-5', period: 'Q1 FY26', target: 98.5, actual: 97.9, scorePct: 99.4, status: 'ON_TRACK', loggedBy: 'Abebe Bikila', loggedAt: '2025-10-12 15:40' },
      { id: 'hl-309-6', period: 'Q2 FY26', target: 98.5, actual: 98.2, scorePct: 99.7, status: 'ON_TRACK', loggedBy: 'Tigist Hailu', loggedAt: '2025-12-16 11:10' },
    ],
    varianceNotes: [
      {
        id: 'vn-309-1',
        date: '2025-12-16',
        author: 'Tigist Hailu',
        role: 'Central Hub Manager',
        tag: 'VERIFIED',
        note: 'ARV bin-card reconciliation (TSK-415) closed with 99.7% normalized accuracy across primary hubs.',
      },
    ],
  },
  'KPI-402': {
    ownerAccountability: {
      primaryOwner: 'Yohannes Kebede',
      ownerRole: 'HCMIS Lead Architect',
      ownerEmail: 'yohannes.k@epss.gov.et',
      directorate: 'HCMIS & Digital Operations',
      executiveSponsor: 'Meron Tsegaye (Deputy DG Ops)',
      dataSteward: 'Bereket Alemu (Network Telemetry Eng)',
      verificationLevel: 'Tier-1 Automated · ERP Heartbeat Gateway',
      slaCadence: 'Quarterly Close · Cutoff Day +2',
    },
    historicalLogs: [
      { id: 'hl-402-1', period: 'Q1 FY25', target: 85.0, actual: 74.0, scorePct: 87.1, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2024-10-10 08:30' },
      { id: 'hl-402-2', period: 'Q2 FY25', target: 88.0, actual: 78.9, scorePct: 89.7, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2025-01-10 08:45' },
      { id: 'hl-402-3', period: 'Q3 FY25', target: 90.0, actual: 82.5, scorePct: 91.7, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2025-04-09 09:15' },
      { id: 'hl-402-4', period: 'Q4 FY25', target: 92.0, actual: 84.2, scorePct: 91.5, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2025-07-08 09:00' },
      { id: 'hl-402-5', period: 'Q1 FY26', target: 95.0, actual: 86.8, scorePct: 91.4, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2025-10-11 08:50' },
      { id: 'hl-402-6', period: 'Q2 FY26', target: 95.0, actual: 89.5, scorePct: 94.2, status: 'ON_TRACK', loggedBy: 'Yohannes Kebede', loggedAt: '2025-12-14 10:20' },
    ],
    varianceNotes: [
      {
        id: 'vn-402-1',
        date: '2025-12-14',
        author: 'Yohannes Kebede',
        role: 'HCMIS Lead Architect',
        tag: 'ACTION_PLAN',
        note: '17 of 19 regional hubs now sync real-time (<15m); Mekelle offline queue migration (TSK-426) at 85% completion.',
        correctiveAction: 'Cutover Mekelle and Gambella gateways to HCMIS v4.2 sync engine on Dec 22.',
      },
    ],
  },
  'KPI-405': {
    ownerAccountability: {
      primaryOwner: 'Rahel Desta',
      ownerRole: 'Director, HR & Talent Development',
      ownerEmail: 'rahel.d@epss.gov.et',
      directorate: 'HR & Talent Development Directorate',
      executiveSponsor: 'Yitamen Ayele (Director General)',
      dataSteward: 'Mulugeta Assefa (Succession Partner)',
      verificationLevel: 'Tier-2 Verified · Competency & Certification Registry',
      slaCadence: 'Quarterly Close · Cutoff Day +5',
    },
    historicalLogs: [
      { id: 'hl-405-1', period: 'Q1 FY25', target: 75.0, actual: 62.0, scorePct: 82.7, status: 'ON_TRACK', loggedBy: 'Rahel Desta', loggedAt: '2024-10-14 11:00' },
      { id: 'hl-405-2', period: 'Q2 FY25', target: 78.0, actual: 63.5, scorePct: 81.4, status: 'ON_TRACK', loggedBy: 'Rahel Desta', loggedAt: '2025-01-13 10:20' },
      { id: 'hl-405-3', period: 'Q3 FY25', target: 80.0, actual: 64.2, scorePct: 80.3, status: 'ON_TRACK', loggedBy: 'Rahel Desta', loggedAt: '2025-04-11 15:00' },
      { id: 'hl-405-4', period: 'Q4 FY25', target: 82.0, actual: 65.1, scorePct: 79.4, status: 'AT_RISK', loggedBy: 'Rahel Desta', loggedAt: '2025-07-09 12:30' },
      { id: 'hl-405-5', period: 'Q1 FY26', target: 85.0, actual: 66.2, scorePct: 77.9, status: 'AT_RISK', loggedBy: 'Rahel Desta', loggedAt: '2025-10-14 14:10' },
      { id: 'hl-405-6', period: 'Q2 FY26', target: 85.0, actual: 67.5, scorePct: 79.4, status: 'AT_RISK', loggedBy: 'Rahel Desta', loggedAt: '2025-12-14 13:00' },
    ],
    varianceNotes: [
      {
        id: 'vn-405-1',
        date: '2025-12-14',
        author: 'Rahel Desta',
        role: 'HR & Talent Lead',
        tag: 'ROOT_CAUSE',
        note: 'Certification backlog in Cold-Chain Engineering & Regional Hub Manager roles keeps succession readiness 17.5 pts below 85% target.',
        correctiveAction: 'Fast-track 14 high-potential candidates through WHO GDP & IoT predictive maintenance cohorts by Q3 close.',
      },
    ],
  },
};

export function getKpiInspectionDetail(kpi: KpiCatalogueRecord): KpiInspectionDetail {
  if (KPI_INSPECTION_DETAILS[kpi.code]) {
    return KPI_INSPECTION_DETAILS[kpi.code];
  }
  return {
    ownerAccountability: {
      primaryOwner: 'Yitamen Ayele',
      ownerRole: 'Executive Plan Owner',
      ownerEmail: 'yitamen.ayele@epss.gov.et',
      directorate: 'EPSS Enterprise HQ',
      executiveSponsor: 'Yitamen Ayele (Director General)',
      dataSteward: 'Planning & M&E Directorate',
      verificationLevel: 'Tier-2 Verified Evidence Pack',
      slaCadence: `${kpi.frequency} Close`,
    },
    historicalLogs: [
      {
        id: `hl-def-${kpi.code}-1`,
        period: 'Q1 FY26',
        target: kpi.target,
        actual: kpi.baseline,
        scorePct: Math.max(70, Number((kpi.scorePct - 2.4).toFixed(1))),
        status: kpi.status,
        loggedBy: 'Planning & M&E Directorate',
        loggedAt: '2025-10-14 12:00',
      },
      {
        id: `hl-def-${kpi.code}-2`,
        period: 'Q2 FY26',
        target: kpi.target,
        actual: kpi.actual,
        scorePct: kpi.scorePct,
        status: kpi.status,
        loggedBy: 'Planning & M&E Directorate',
        loggedAt: '2025-12-14 14:00',
      },
    ],
    varianceNotes: [
      {
        id: `vn-def-${kpi.code}-1`,
        date: '2025-12-14',
        author: 'Planning & M&E Directorate',
        role: 'Governance Review',
        tag: kpi.scorePct >= 80 ? 'VERIFIED' : 'VARIANCE',
        note: `Current score ${kpi.scorePct.toFixed(1)}% (${kpi.actual}${kpi.unitMeasure} vs target ${kpi.target}${kpi.unitMeasure}).`,
      },
    ],
  };
}

export const CASCADE_LINKS: CascadeLinkRecord[] = [
  { id: 'cl-1', parentPlan: 'FY2025-26-BSC', childUnit: 'Addis Ababa Central Hub', objectiveCode: 'SO-C2', cascadeMode: 'SHARED', sharedWeightPct: 25, completenessPct: 100, approvalStatus: 'APPROVED' },
  { id: 'cl-2', parentPlan: 'FY2025-26-BSC', childUnit: 'Adama Regional Hub', objectiveCode: 'SO-P3', cascadeMode: 'SHARED', sharedWeightPct: 20, completenessPct: 100, approvalStatus: 'APPROVED' },
  { id: 'cl-3', parentPlan: 'FY2025-26-BSC', childUnit: 'Bahir Dar Regional Hub', objectiveCode: 'SO-C1', cascadeMode: 'CONTRIBUTION', sharedWeightPct: 18, completenessPct: 92, approvalStatus: 'PENDING' },
  { id: 'cl-4', parentPlan: 'FY2025-26-BSC', childUnit: 'Hawassa Regional Hub', objectiveCode: 'SO-P2', cascadeMode: 'DIRECT_SPLIT', sharedWeightPct: 15, completenessPct: 90, approvalStatus: 'RETURNED' },
  { id: 'cl-5', parentPlan: 'FY2025-26-BSC', childUnit: 'Procurement & Tender', objectiveCode: 'SO-P1', cascadeMode: 'DIRECT_SPLIT', sharedWeightPct: 22, completenessPct: 100, approvalStatus: 'APPROVED' },
];

export const OPERATIONAL_TASKS: OperationalTaskRecord[] = [
  { id: 'tsk-1', code: 'TSK-412', title: 'Complete Q2 cold-room thermal mapping verification', kpiCode: 'KPI-305', owner: 'Dawit Bekele', unit: 'Fleet & Cold-Chain Dist.', priority: 'CRITICAL', dueDate: '2025-12-18', progressPct: 75, status: 'IN_PROGRESS' },
  { id: 'tsk-2', code: 'TSK-415', title: 'Reconcile Addis Hub bin-card variances for ARV lots', kpiCode: 'KPI-309', owner: 'Tigist Hailu', unit: 'Addis Ababa Central Hub', priority: 'HIGH', dueDate: '2025-12-16', progressPct: 100, status: 'COMPLETED' },
  { id: 'tsk-3', code: 'TSK-419', title: 'Publish framework tender evaluation shortlist (Lot 4)', kpiCode: 'KPI-301', owner: 'Selamawit Tadesse', unit: 'Procurement & Tender', priority: 'HIGH', dueDate: '2025-12-20', progressPct: 60, status: 'IN_PROGRESS' },
  { id: 'tsk-4', code: 'TSK-422', title: 'Submit Hawassa backup generator commissioning log', kpiCode: 'KPI-305', owner: 'Dawit Bekele', unit: 'Hawassa Regional Hub', priority: 'CRITICAL', dueDate: '2025-12-02', progressPct: 45, status: 'OVERDUE' },
  { id: 'tsk-5', code: 'TSK-426', title: 'Migrate Mekelle Hub offline sync queue to v4.2', kpiCode: 'KPI-402', owner: 'Yohannes Kebede', unit: 'HCMIS & Digital Ops', priority: 'MODERATE', dueDate: '2025-12-22', progressPct: 85, status: 'IN_PROGRESS' },
];

export const EVIDENCE_QUEUE: EvidenceItemRecord[] = [
  { id: 'ev-1', refCode: 'EVD-9021', kpiName: 'Essential Medicines Availability Rate', unit: 'Adama Regional Hub', submittedBy: 'Abebe Bikila', submittedAt: '2025-12-14 14:15', artifactName: 'Q2_Adama_Stock_Audit_Signed.pdf', reportedActual: '95.8%', status: 'PENDING' },
  { id: 'ev-2', refCode: 'EVD-9024', kpiName: 'International Tender Cycle Time', unit: 'Procurement & Tender', submittedBy: 'Selamawit Tadesse', submittedAt: '2025-12-14 10:40', artifactName: 'Tender_Log_FY26_Q2_Export.xlsx', reportedActual: '49 days', status: 'PENDING' },
  { id: 'ev-3', refCode: 'EVD-9018', kpiName: 'Cold-Chain Excursion Compliance', unit: 'Addis Ababa Central Hub', submittedBy: 'Tigist Hailu', submittedAt: '2025-12-13 16:05', artifactName: 'IoT_Thermal_Telemetry_Q2.csv', reportedActual: '98.9%', status: 'VERIFIED' },
  { id: 'ev-4', refCode: 'EVD-9015', kpiName: 'RDF Credit Collection Efficiency', unit: 'Hawassa Regional Hub', submittedBy: 'Biniyam Tesfaye', submittedAt: '2025-12-12 09:20', artifactName: 'IFMIS_Receipt_Recon_Draft.pdf', reportedActual: '81.4%', status: 'RETURNED' },
];

export const APPROVAL_INBOX: ApprovalInboxRecord[] = [
  { id: 'ap-1', requestCode: 'WF-2084', entityType: 'UNIT_ACTUALS', subject: 'Adama Hub Q2 Actuals Submission (91.4%)', requester: 'Abebe Bikila', unit: 'Adama Regional Hub', submittedAt: '2025-12-14 15:10', slaHoursLeft: 18, status: 'PENDING' },
  { id: 'ap-2', requestCode: 'WF-2081', entityType: 'PLAN_CASCADE', subject: 'Bahir Dar Hub SO-C1 Weight Rebalance (18%)', requester: 'Mulugeta Assefa', unit: 'Bahir Dar Regional Hub', submittedAt: '2025-12-14 11:30', slaHoursLeft: 26, status: 'PENDING' },
  { id: 'ap-3', requestCode: 'WF-2079', entityType: 'RESTATEMENT', subject: 'KPI-204 Q1 Expired Stock Adjustment Request', requester: 'Selamawit Tadesse', unit: 'Procurement & Tender', submittedAt: '2025-12-13 17:45', slaHoursLeft: 6, status: 'PENDING' },
  { id: 'ap-4', requestCode: 'WF-2074', entityType: 'EVIDENCE_PACK', subject: 'Addis Central Hub Q2 Consolidated Evidence', requester: 'Tigist Hailu', unit: 'Addis Ababa Central Hub', submittedAt: '2025-12-12 16:12', slaHoursLeft: 48, status: 'APPROVED' },
];

export const NINE_BOX_TALENT: TalentNineBoxRecord[] = [
  { id: 'nb-1', employeeCode: 'EPSS-00412', name: 'Yitamen Ayele', roleTitle: 'Director General', unit: 'EPSS HQ', performanceScore: 4.6, potentialScore: 4.8, boxLabel: 'Top Talent / Star', readiness: 'READY_NOW' },
  { id: 'nb-2', employeeCode: 'EPSS-01104', name: 'Selamawit Tadesse', roleTitle: 'Procurement Director', unit: 'Procurement & Tender', performanceScore: 4.4, potentialScore: 4.5, boxLabel: 'Top Talent / Star', readiness: 'READY_NOW' },
  { id: 'nb-3', employeeCode: 'EPSS-01322', name: 'Tigist Hailu', roleTitle: 'Central Hub Manager', unit: 'Addis Ababa Central Hub', performanceScore: 4.5, potentialScore: 3.9, boxLabel: 'High Performer', readiness: 'READY_NOW' },
  { id: 'nb-4', employeeCode: 'EPSS-01580', name: 'Yohannes Kebede', roleTitle: 'HCMIS Lead Architect', unit: 'HCMIS & Digital Ops', performanceScore: 4.1, potentialScore: 4.6, boxLabel: 'High Potential Leader', readiness: 'ONE_TO_TWO_YRS' },
  { id: 'nb-5', employeeCode: 'EPSS-01745', name: 'Abebe Bikila', roleTitle: 'Adama Branch Manager', unit: 'Adama Regional Hub', performanceScore: 4.2, potentialScore: 3.8, boxLabel: 'Core Backbone', readiness: 'READY_NOW' },
  { id: 'nb-6', employeeCode: 'EPSS-01902', name: 'Dawit Bekele', roleTitle: 'Cold-Chain Ops Lead', unit: 'Fleet & Cold-Chain Dist.', performanceScore: 3.4, potentialScore: 4.1, boxLabel: 'Emerging Potential', readiness: 'ONE_TO_TWO_YRS' },
  { id: 'nb-7', employeeCode: 'EPSS-02114', name: 'Hagos Gebre', roleTitle: 'Regional Logistics Officer', unit: 'Mekelle Regional Hub', performanceScore: 2.8, potentialScore: 3.2, boxLabel: 'Targeted Coaching', readiness: 'EMERGING' },
];

export const ORG_UNITS: OrgUnitRecord[] = [
  { id: 'ou-1', code: 'EPSS-HQ', name: 'EPSS Headquarters', parentUnit: 'Federal Ministry of Health', unitType: 'HEADQUARTERS', headName: 'Yitamen Ayele', headcount: 340, scorePct: 87.4, status: 'ACTIVE' },
  { id: 'ou-2', code: 'DIR-PROC', name: 'Procurement & Tender Directorate', parentUnit: 'EPSS HQ', unitType: 'DIRECTORATE', headName: 'Selamawit Tadesse', headcount: 118, scorePct: 88.7, status: 'ACTIVE' },
  { id: 'ou-3', code: 'DIR-DIST', name: 'Fleet & Cold-Chain Distribution', parentUnit: 'EPSS HQ', unitType: 'DIRECTORATE', headName: 'Dawit Bekele', headcount: 194, scorePct: 84.9, status: 'ACTIVE' },
  { id: 'ou-4', code: 'DIR-MIS', name: 'HCMIS & Digital Operations', parentUnit: 'EPSS HQ', unitType: 'DIRECTORATE', headName: 'Yohannes Kebede', headcount: 68, scorePct: 89.5, status: 'ACTIVE' },
  { id: 'ou-5', code: 'HUB-AA', name: 'Addis Ababa Central Hub', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: 'Tigist Hailu', headcount: 285, scorePct: 93.4, status: 'ACTIVE' },
  { id: 'ou-6', code: 'HUB-AD', name: 'Adama Regional Hub', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: 'Abebe Bikila', headcount: 142, scorePct: 91.4, status: 'ACTIVE' },
  { id: 'ou-7', code: 'HUB-BD', name: 'Bahir Dar Regional Hub', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: 'Mulugeta Assefa', headcount: 126, scorePct: 86.2, status: 'ACTIVE' },
  { id: 'ou-8', code: 'HUB-HW', name: 'Hawassa Regional Hub', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: 'Biniyam Tesfaye', headcount: 131, scorePct: 82.1, status: 'ACTIVE' },
  { id: 'ou-9', code: 'HUB-MK', name: 'Mekelle Regional Hub', parentUnit: 'EPSS HQ', unitType: 'REGIONAL_HUB', headName: 'Hagos Gebre', headcount: 112, scorePct: 79.3, status: 'ACTIVE' },
];

export const INITIAL_EMPLOYEES: EmployeeRecord[] = [
  { id: 'emp-1', employeeCode: 'EPSS-00412', fullName: 'Yitamen Ayele', email: 'yitamen.ayele@epss.gov.et', unitName: 'EPSS Headquarters', positionTitle: 'Director General', grade: 'E-12', supervisorName: 'Minister of Health', scorePct: 94.2, status: 'ACTIVE' },
  { id: 'emp-2', employeeCode: 'EPSS-01104', fullName: 'Selamawit Tadesse', email: 'selamawit.t@epss.gov.et', unitName: 'Procurement & Tender Directorate', positionTitle: 'Procurement Director', grade: 'D-10', supervisorName: 'Yitamen Ayele', scorePct: 91.5, status: 'ACTIVE' },
  { id: 'emp-3', employeeCode: 'EPSS-01322', fullName: 'Tigist Hailu', email: 'tigist.h@epss.gov.et', unitName: 'Addis Ababa Central Hub', positionTitle: 'Central Hub Manager', grade: 'M-09', supervisorName: 'Yitamen Ayele', scorePct: 93.4, status: 'ACTIVE' },
  { id: 'emp-4', employeeCode: 'EPSS-01745', fullName: 'Abebe Bikila', email: 'abebe.b@epss.gov.et', unitName: 'Adama Regional Hub', positionTitle: 'Regional Hub Manager', grade: 'M-09', supervisorName: 'Yitamen Ayele', scorePct: 91.4, status: 'ACTIVE' },
  { id: 'emp-5', employeeCode: 'EPSS-01580', fullName: 'Yohannes Kebede', email: 'yohannes.k@epss.gov.et', unitName: 'HCMIS & Digital Operations', positionTitle: 'HCMIS Lead Architect', grade: 'S-08', supervisorName: 'Meron Tsegaye', scorePct: 89.5, status: 'ACTIVE' },
  { id: 'emp-6', employeeCode: 'EPSS-02114', fullName: 'Hagos Gebre', email: 'hagos.g@epss.gov.et', unitName: 'Mekelle Regional Hub', positionTitle: 'Regional Logistics Officer', grade: 'P-06', supervisorName: 'Tigist Hailu', scorePct: 58.2, status: 'ACTIVE' },
];

export const INITIAL_ASSIGNMENTS: AssignmentRecord[] = [
  { id: 'asg-1', employeeName: 'Tigist Hailu', unitName: 'Addis Ababa Central Hub', roleType: 'PRIMARY', supervisorName: 'Yitamen Ayele', effectiveFrom: '2025-07-08', allocationPct: 100, status: 'ACTIVE' },
  { id: 'asg-2', employeeName: 'Selamawit Tadesse', unitName: 'Procurement & Tender Directorate', roleType: 'SCORECARD_OWNER', supervisorName: 'Yitamen Ayele', effectiveFrom: '2025-07-08', allocationPct: 100, status: 'ACTIVE' },
  { id: 'asg-3', employeeName: 'Abebe Bikila', unitName: 'Hawassa Regional Hub', roleType: 'ACTING', supervisorName: 'Yitamen Ayele', effectiveFrom: '2025-11-01', allocationPct: 25, status: 'ACTIVE' },
];

export const INITIAL_JOB_POSITIONS: JobPositionRecord[] = [
  { id: 'pos-1', code: 'POS-DG-01', title: 'Director General', jobFamily: 'Executive Leadership', gradeBand: 'E-12', kpiWeightPct: 75, compWeightPct: 25, incumbents: 1, status: 'ACTIVE' },
  { id: 'pos-2', code: 'POS-HM-02', title: 'Regional Hub Manager', jobFamily: 'Supply Hub Operations', gradeBand: 'M-09', kpiWeightPct: 70, compWeightPct: 30, incumbents: 19, status: 'ACTIVE' },
  { id: 'pos-3', code: 'POS-PO-03', title: 'Senior Procurement Specialist', jobFamily: 'Procurement & Tender', gradeBand: 'S-08', kpiWeightPct: 70, compWeightPct: 30, incumbents: 34, status: 'ACTIVE' },
  { id: 'pos-4', code: 'POS-CC-04', title: 'Cold-Chain Telemetry Engineer', jobFamily: 'Fleet & Cold-Chain', gradeBand: 'P-07', kpiWeightPct: 65, compWeightPct: 35, incumbents: 28, status: 'ACTIVE' },
];

export const INITIAL_DELEGATIONS: DelegationRecord[] = [
  { id: 'del-1', delegator: 'Yitamen Ayele', delegatee: 'Meron Tsegaye', scope: 'Q2 Unit Actuals & Cascade Approvals', startDate: '2025-12-10', endDate: '2025-12-20', status: 'ACTIVE' },
  { id: 'del-2', delegator: 'Selamawit Tadesse', delegatee: 'Dawit Bekele', scope: 'Evidence Verification Queue', startDate: '2025-12-01', endDate: '2025-12-07', status: 'REVOKED' },
];

export const INITIAL_PIPS: PipRecord[] = [
  { id: 'pip-1', code: 'PIP-2026-01', employeeName: 'Hagos Gebre', unit: 'Mekelle Regional Hub', triggerScore: 58.2, mentor: 'Tigist Hailu', targetEndDate: '2026-02-15', milestonesCompleted: '2 / 4', status: 'IN_PROGRESS' },
  { id: 'pip-2', code: 'PIP-2026-02', employeeName: 'Biniyam Tesfaye', unit: 'Hawassa Regional Hub', triggerScore: 59.4, mentor: 'Abebe Bikila', targetEndDate: '2026-01-30', milestonesCompleted: '3 / 4', status: 'AT_RISK' },
];

export const INITIAL_OKRS: OkrRecord[] = [
  { id: 'okr-1', code: 'OKR-Q2-01', objective: 'Zero cold-chain vaccine excursions across Southern hubs', keyResult: '100% IoT sensors streaming < 5m latency across 19 depots', alignedKpi: 'KPI-305', owner: 'Dawit Bekele', progressPct: 86, status: 'ON_TRACK' },
  { id: 'okr-2', code: 'OKR-Q2-02', objective: 'Eliminate ARV & tracer stock-outs in primary hospitals', keyResult: 'Achieve >= 96% line-item fill rate in Addis & Adama hubs', alignedKpi: 'KPI-101', owner: 'Tigist Hailu', progressPct: 94, status: 'ON_TRACK' },
  { id: 'okr-3', code: 'OKR-Q2-03', objective: 'Accelerate international framework tender turnarounds', keyResult: 'Cut tender bid evaluation duration from 68 to 45 days', alignedKpi: 'KPI-301', owner: 'Selamawit Tadesse', progressPct: 72, status: 'AT_RISK' },
];

export const INITIAL_SYSTEM_POLICIES: SystemPolicyRecord[] = [
  { id: 'pol-1', key: 'Scoring.StretchCapPct', category: 'Scoring Engine', value: '120', description: 'Maximum normalized KPI score cap (%)', status: 'ENABLED' },
  { id: 'pol-2', key: 'Scoring.FloorCutoffPct', category: 'Scoring Engine', value: '50', description: 'Minimum achievement threshold before zero-floor', status: 'ENABLED' },
  { id: 'pol-3', key: 'HR.AutoPipThresholdPct', category: 'Talent Governance', value: '60', description: 'Auto-trigger 60-day PIP when final score < threshold', status: 'ENABLED' },
  { id: 'pol-4', key: 'Cascade.EnforceWeightSum100', category: 'Cascading Gate', value: 'true', description: 'Require 100.0% weight reconciliation prior to plan activation', status: 'ENABLED' },
];

export const INITIAL_INTEGRATIONS: IntegrationConnectorRecord[] = [
  { id: 'int-1', code: 'CON-HCMIS', name: 'HCMIS Warehouse ERP Telemetry Sync', protocol: 'REST_OAUTH2', cadence: 'Every 15 mins', lastSync: '2025-12-14 10:15 UTC', status: 'HEALTHY' },
  { id: 'int-2', code: 'CON-IFMIS', name: 'IFMIS Federal Payroll & RDF Ledger Bridge', protocol: 'SFTP_CSV', cadence: 'Daily 02:00 EAT', lastSync: '2025-12-14 02:00 UTC', status: 'HEALTHY' },
  { id: 'int-3', code: 'CON-OIDC', name: 'OIDC / Active Directory SSO & SCIM Provider', protocol: 'OIDC_SCIM', cadence: 'Real-time', lastSync: '2025-12-14 10:20 UTC', status: 'ACTIVE' },
  { id: 'int-4', code: 'CON-IOT', name: 'Cold-Chain Thermal Logger Gateway', protocol: 'REST_OAUTH2', cadence: 'Every 5 mins', lastSync: '2025-12-14 10:18 UTC', status: 'AT_RISK' },
];

export const INITIAL_JOBS: BackgroundJobRecord[] = [
  { id: 'job-1', code: 'JOB-01', name: 'Quarterly KPI Rollup & Normalization Engine', cron: '0 */4 * * *', lastRun: '2025-12-14 08:00 UTC', durationSec: 18, status: 'SUCCEEDED' },
  { id: 'job-2', code: 'JOB-02', name: 'Workflow SLA Escalation & Alert Dispatcher', cron: '*/30 * * * *', lastRun: '2025-12-14 10:00 UTC', durationSec: 4, status: 'SUCCEEDED' },
  { id: 'job-3', code: 'JOB-03', name: 'Snapshot SHA-256 Chain Integrity Verifier', cron: '30 23 * * *', lastRun: '2025-12-13 23:30 UTC', durationSec: 42, status: 'SUCCEEDED' },
  { id: 'job-4', code: 'JOB-04', name: 'HCMIS Inventory & Stock-Out Sync Worker', cron: '*/15 * * * *', lastRun: '2025-12-14 10:15 UTC', durationSec: 11, status: 'SUCCEEDED' },
];

export const INITIAL_WORKFLOW_DEFS: WorkflowDefRecord[] = [
  { id: 'wf-1', code: 'WFD-PLAN', name: 'Strategic & Cascaded Plan Approval', entityType: 'StrategicPlan', stages: 'Unit Head → Planning Director → Director General', slaHours: 48, status: 'ACTIVE' },
  { id: 'wf-2', code: 'WFD-ACT', name: 'Periodic KPI Actuals & Evidence Sign-off', entityType: 'KpiActual', stages: 'Submitter → Manager → Branch Verification', slaHours: 36, status: 'ACTIVE' },
  { id: 'wf-3', code: 'WFD-REST', name: 'Post-Finalization Score Restatement', entityType: 'RestatementRequest', stages: 'Planning Director → Internal Auditor → DG', slaHours: 24, status: 'ACTIVE' },
];

export const INITIAL_COMP_BANDS: CompBandRecord[] = [
  { id: 'cb-1', grade: 'E-12', title: 'Executive Directorate', minEtb: 48000, midEtb: 58000, maxEtb: 68000, meritMultiplier: 1.25, status: 'ACTIVE' },
  { id: 'cb-2', grade: 'D-10', title: 'Director / Principal Lead', minEtb: 36000, midEtb: 43000, maxEtb: 51000, meritMultiplier: 1.18, status: 'ACTIVE' },
  { id: 'cb-3', grade: 'M-09', title: 'Regional Hub Manager', minEtb: 28000, midEtb: 34000, maxEtb: 41000, meritMultiplier: 1.15, status: 'ACTIVE' },
  { id: 'cb-4', grade: 'P-07', title: 'Specialist / Logistics Engineer', minEtb: 19000, midEtb: 24000, maxEtb: 29500, meritMultiplier: 1.10, status: 'ACTIVE' },
];

export const INITIAL_COMPLIANCE_ITEMS: ComplianceHoldRecord[] = [
  { id: 'cmp-1', code: 'LH-2026-01', requestType: 'LEGAL_HOLD', subjectRef: 'Procurement Directorate Q1 Tender Audit', custodian: 'Girma Tesema (Auditor)', expiresAt: '2026-09-30', status: 'ACTIVE' },
  { id: 'cmp-2', code: 'DSAR-2026-04', requestType: 'DSAR_EXPORT', subjectRef: 'EPSS-01902 Personal Appraisal Archive', custodian: 'Rahel Desta (HR)', expiresAt: '2026-01-15', status: 'ACTIVE' },
  { id: 'cmp-3', code: 'RET-2025-11', requestType: 'RETENTION_LOCK', subjectRef: 'FY 2024/25 Finalized Snapshots', custodian: 'System Scheduler', expiresAt: '2032-07-07', status: 'ACTIVE' },
];

export const INITIAL_RESTATEMENTS: RestatementRecord[] = [
  { id: 'rst-1', code: 'RST-2026-01', kpiCode: 'KPI-204', unit: 'Procurement & Tender', period: 'Q1-26', previousScore: 81.2, proposedScore: 78.9, reason: 'Late customs batch reconciliation adjusted expired lot count.', status: 'PENDING' },
  { id: 'rst-2', code: 'RST-2026-02', kpiCode: 'KPI-305', unit: 'Addis Ababa Central Hub', period: 'Q1-26', previousScore: 96.1, proposedScore: 98.4, reason: 'Sensor calibration offset verified by QA engineering report.', status: 'APPROVED' },
];

export const INITIAL_REPORT_DEFS: ReportDefRecord[] = [
  { id: 'rpt-1', code: 'RPT-01', name: 'Executive Balanced Scorecard Pack', dataset: 'ScorecardSnapshots', format: 'PDF', schedule: 'Quarterly Close', lastGenerated: '2025-12-14 08:30', status: 'ACTIVE' },
  { id: 'rpt-2', code: 'RPT-04', name: 'Regional Hub Cascading Variance Matrix', dataset: 'CascadeLinks', format: 'XLSX', schedule: 'Monthly', lastGenerated: '2025-12-13 17:00', status: 'ACTIVE' },
  { id: 'rpt-3', code: 'RPT-09', name: 'Pay Equity & Merit Distribution Audit', dataset: 'CompensationReviews', format: 'CSV', schedule: 'Annual Calibration', lastGenerated: '2025-12-10 14:20', status: 'ACTIVE' },
];

export const AUDIT_TRAIL_ENTRIES: AuditTrailRecord[] = [
  { id: 'aud-1', seq: 1482, entityType: 'SNAPSHOT', entityRef: 'HUB-AA / Q2-26', eventType: 'SNAPSHOT_SEALED', actor: 'system.scheduler@epss.gov.et', scoreDelta: '93.40%', timestamp: '2025-12-14 11:05:12', sha256: '4c1d9e028a74b8c3f1120e88' },
  { id: 'aud-2', seq: 1481, entityType: 'KPI_ACTUAL', entityRef: 'KPI-101 / HUB-AD', eventType: 'ACTUAL_VERIFIED', actor: 'yitamen.ayele@epss.gov.et', scoreDelta: '+1.80%', timestamp: '2025-12-14 09:42:04', sha256: '7b52ae10f93c11d490a2b711' },
  { id: 'aud-3', seq: 1480, entityType: 'RESTATEMENT', entityRef: 'KPI-204 / DIR-PROC', eventType: 'RESTATE_REQUESTED', actor: 'selamawit.t@epss.gov.et', scoreDelta: '-0.40%', timestamp: '2025-12-13 17:45:19', sha256: 'e049a12d78f133b29c456f01' },
  { id: 'aud-4', seq: 1479, entityType: 'PERIOD_LOCK', entityRef: 'Q1-26 / FY2025-26', eventType: 'PERIOD_FINALIZED', actor: 'planning.dir@epss.gov.et', scoreDelta: '85.80%', timestamp: '2025-10-18 14:22:00', sha256: '9a8f31c0e41b66c27890ad34' },
];

export interface CompetencyReviewRecord {
  id: string;
  employeeName: string;
  unit: string;
  competency: string;
  selfRating: number;
  managerRating: number;
  peerRating: number;
  compositeScore: number;
  status: 'COMPLETED' | 'IN_PROGRESS' | 'PENDING';
}

export interface CalibrationPoolRecord {
  id: string;
  band: string;
  targetQuotaPct: number;
  preCalibrationPct: number;
  calibratedPct: number;
  headcount: number;
  varianceNote: string;
  status: 'APPROVED' | 'PENDING';
}

export interface EngagementEventRecord {
  id: string;
  kind: 'CHECK_IN' | 'FEEDBACK' | 'RECOGNITION';
  subject: string;
  participant: string;
  author: string;
  date: string;
  tag: string;
  status: 'COMPLETED' | 'ACTIVE' | 'PENDING';
}

export interface GrowthProgramRecord {
  id: string;
  category: 'IDP' | 'SURVEY' | 'PROBATION';
  title: string;
  ownerOrUnit: string;
  metricLabel: string;
  progressPct: number;
  targetDate: string;
  status: 'ON_TRACK' | 'AT_RISK' | 'COMPLETED';
}

export interface MetricDictionaryRecord {
  id: string;
  code: string;
  metricName: string;
  formula: string;
  dataSource: string;
  baselineVal: number;
  forecastVal: number;
  confidencePct: number;
  status: 'VERIFIED' | 'DRAFT';
}

export const INITIAL_COMPETENCIES: CompetencyReviewRecord[] = [
  { id: 'cmp-1', employeeName: 'Tigist Hailu', unit: 'Addis Ababa Central Hub', competency: 'Cold-Chain Supply Leadership', selfRating: 4.5, managerRating: 4.6, peerRating: 4.4, compositeScore: 90.4, status: 'COMPLETED' },
  { id: 'cmp-2', employeeName: 'Abebe Bikila', unit: 'Adama Regional Hub', competency: 'Inventory & FEFO Execution', selfRating: 4.1, managerRating: 4.2, peerRating: 4.0, compositeScore: 82.6, status: 'COMPLETED' },
  { id: 'cmp-3', employeeName: 'Selamawit Tadesse', unit: 'Procurement & Tender', competency: 'Strategic Vendor Governance', selfRating: 4.4, managerRating: 4.5, peerRating: 4.3, compositeScore: 88.2, status: 'COMPLETED' },
  { id: 'cmp-4', employeeName: 'Dawit Bekele', unit: 'Fleet & Cold-Chain Dist.', competency: 'Telemetry Anomaly Response', selfRating: 3.9, managerRating: 3.7, peerRating: 3.8, compositeScore: 76.0, status: 'IN_PROGRESS' },
  { id: 'cmp-5', employeeName: 'Hagos Gebre', unit: 'Mekelle Regional Hub', competency: 'ERP Cycle-Count Discipline', selfRating: 3.4, managerRating: 2.9, peerRating: 3.1, compositeScore: 61.5, status: 'PENDING' },
];

export const INITIAL_CALIBRATION_BANDS: CalibrationPoolRecord[] = [
  { id: 'cal-1', band: 'Exceeds / Outstanding (95–120%)', targetQuotaPct: 15, preCalibrationPct: 21, calibratedPct: 16, headcount: 239, varianceNote: '+1% variance authorized by DG for Addis Hub surge', status: 'APPROVED' },
  { id: 'cal-2', band: 'Strong Performer (85–94.9%)', targetQuotaPct: 35, preCalibrationPct: 38, calibratedPct: 36, headcount: 538, varianceNote: 'Aligned with distribution target', status: 'APPROVED' },
  { id: 'cal-3', band: 'Meets Expectations (70–84.9%)', targetQuotaPct: 40, preCalibrationPct: 34, calibratedPct: 39, headcount: 583, varianceNote: 'Normalized following peer-group benchmarking', status: 'APPROVED' },
  { id: 'cal-4', band: 'Developing / PIP Watch (< 70%)', targetQuotaPct: 10, preCalibrationPct: 7, calibratedPct: 9, headcount: 135, varianceNote: 'Pending regional board confirmation', status: 'PENDING' },
];

export const INITIAL_ENGAGEMENT_EVENTS: EngagementEventRecord[] = [
  { id: 'eng-1', kind: 'CHECK_IN', subject: 'Q2 Cold-Chain SLA & Fleet Readiness Review', participant: 'Dawit Bekele', author: 'Yitamen Ayele', date: '2025-12-12', tag: 'Monthly 1:1', status: 'COMPLETED' },
  { id: 'eng-2', kind: 'CHECK_IN', subject: 'ARV Stock-Out Escalation & Coaching Plan', participant: 'Hagos Gebre', author: 'Tigist Hailu', date: '2025-12-15', tag: 'PIP Milestone', status: 'PENDING' },
  { id: 'eng-3', kind: 'FEEDBACK', subject: 'Cross-hub coordination during emergency insulin dispatch', participant: 'Tigist Hailu', author: 'Selamawit Tadesse', date: '2025-12-11', tag: 'Peer 360', status: 'ACTIVE' },
  { id: 'eng-4', kind: 'FEEDBACK', subject: 'Rapid custom-clearance dossier turnaround (Lot 4)', participant: 'Selamawit Tadesse', author: 'Meron Tsegaye', date: '2025-12-09', tag: 'Upward', status: 'ACTIVE' },
  { id: 'eng-5', kind: 'RECOGNITION', subject: 'Zero Expiry Write-Off Champion Q1-Q2', participant: 'Abebe Bikila', author: 'Yitamen Ayele', date: '2025-12-10', tag: 'DG Excellence Award', status: 'COMPLETED' },
  { id: 'eng-6', kind: 'RECOGNITION', subject: 'HCMIS v4.2 Offline Telemetry Rollout Lead', participant: 'Yohannes Kebede', author: 'Meron Tsegaye', date: '2025-12-08', tag: 'Digital Innovator', status: 'COMPLETED' },
];

export const INITIAL_GROWTH_PROGRAMS: GrowthProgramRecord[] = [
  { id: 'gp-1', category: 'IDP', title: 'WHO Good Distribution Practice (GDP) Lead Auditor Certification', ownerOrUnit: 'Tigist Hailu (HUB-AA)', metricLabel: '4 / 5 modules', progressPct: 80, targetDate: '2026-02-28', status: 'ON_TRACK' },
  { id: 'gp-2', category: 'IDP', title: 'IoT Cold-Chain Predictive Maintenance Track', ownerOrUnit: 'Dawit Bekele (DIR-DIST)', metricLabel: '2 / 4 labs', progressPct: 50, targetDate: '2026-03-15', status: 'AT_RISK' },
  { id: 'gp-3', category: 'SURVEY', title: 'FY 2025/26 Q2 Workforce Pulse & Tooling Readiness', ownerOrUnit: 'All 19 Regional Hubs (n=1,248)', metricLabel: 'eNPS +42 · 84% response', progressPct: 84, targetDate: '2025-12-20', status: 'ON_TRACK' },
  { id: 'gp-4', category: 'SURVEY', title: 'HCMIS Mobile Offline Capture Usability Survey', ownerOrUnit: 'Warehouse Operators (n=312)', metricLabel: 'CSAT 4.3 / 5.0', progressPct: 92, targetDate: '2025-12-10', status: 'COMPLETED' },
  { id: 'gp-5', category: 'PROBATION', title: '90-Day Cold-Room Logistics Engineer Confirmation', ownerOrUnit: 'Bereket Alemu (HUB-HW)', metricLabel: 'Gate 2 / 3', progressPct: 67, targetDate: '2026-01-25', status: 'ON_TRACK' },
  { id: 'gp-6', category: 'PROBATION', title: '60-Day ERP Inventory Analyst Gate Review', ownerOrUnit: 'Sara Mekonnen (HUB-BD)', metricLabel: 'Gate 1 / 3', progressPct: 45, targetDate: '2026-01-12', status: 'AT_RISK' },
];

export const INITIAL_METRIC_DICTIONARY: MetricDictionaryRecord[] = [
  { id: 'md-1', code: 'KPI-101', metricName: 'Essential Medicines Line-Item Availability Rate', formula: '(InStockVitalSkus / TotalVitalSkus) * 100', dataSource: 'CON-HCMIS (Daily Snapshot)', baselineVal: 88.5, forecastVal: 96.8, confidencePct: 94, status: 'VERIFIED' },
  { id: 'md-2', code: 'KPI-204', metricName: 'Pharmaceutical Expiry & Wastage Ratio', formula: '(ExpiredStockEtb / TotalInventoryEtb) * 100', dataSource: 'CON-IFMIS + Warehouse FEFO', baselineVal: 2.8, forecastVal: 1.4, confidencePct: 86, status: 'VERIFIED' },
  { id: 'md-3', code: 'KPI-305', metricName: 'Cold-Chain Temperature Excursion-Free Compliance', formula: '(HoursWithin2to8C / TotalMonitoredHours) * 100', dataSource: 'CON-IOT Telemetry Stream', baselineVal: 94.2, forecastVal: 98.9, confidencePct: 91, status: 'VERIFIED' },
  { id: 'md-4', code: 'KPI-402', metricName: 'Hubs Operating Real-Time HCMIS Replenishment', formula: '(LiveAutomatedHubs / 19) * 100', dataSource: 'HCMIS Gateway Heartbeat', baselineVal: 74.0, forecastVal: 94.7, confidencePct: 89, status: 'DRAFT' },
];

