export type UserRole =
  | 'DirectorGeneral'
  | 'PlanningDirector'
  | 'BranchManager'
  | 'Manager'
  | 'Auditor'
  | 'HrOfficer'
  | 'SystemAdmin';

export type LocaleCode = 'en' | 'am' | 'ar';

export type NavGroupId =
  | 'dashboards'
  | 'strategy'
  | 'cascading'
  | 'portfolio'
  | 'execution'
  | 'scoring'
  | 'people'
  | 'governance'
  | 'org'
  | 'workflow'
  | 'admin';

export interface NavItemConfig {
  id: string;
  path: string;
  label: string;
  labelAm?: string;
  labelAr?: string;
  iconName: string;
  groupId: NavGroupId;
  allowedRoles?: UserRole[];
  summary: string;
}

export interface NavGroupConfig {
  id: NavGroupId;
  label: string;
  labelAm?: string;
  labelAr?: string;
  iconName: string;
  allowedRoles?: UserRole[];
  items: NavItemConfig[];
}

export interface EpmsNotification {
  id: string;
  title: string;
  body: string;
  category: 'APPROVAL' | 'EVIDENCE' | 'RISK' | 'GOVERNANCE' | 'CHECKIN';
  timestamp: string;
  targetViewId: string;
  unread: boolean;
}

export interface PlanningCycle {
  id: string;
  code: string;
  label: string;
  type: 'STRATEGIC_PLAN' | 'ANNUAL_PLAN' | 'SUBORDINATE_PLAN' | 'DEPARTMENT_PLAN';
  status: 'ACTIVE' | 'DRAFT' | 'CLOSED';
  calendar: 'GC' | 'ET';
  ownerUnit: string;
  startDate: string;
  endDate: string;
  perspectivesCount: number;
  objectivesCount: number;
  kpisCount: number;
}

export interface FiscalPeriod {
  id: string;
  cycleId: string;
  seq: number;
  code: string;
  label: string;
  granularity: 'QUARTER' | 'SEMESTER' | 'ANNUAL';
  startDate: string;
  endDate: string;
  isLocked: boolean;
}

export interface PerspectivePerformance {
  id: string;
  code: string;
  name: string;
  weightPct: number;
  avgScore: number;
  targetScore: number;
  kpiLines: number;
  trendDelta: number;
}

export interface DepartmentPerformance {
  unitId: string;
  unitCode: string;
  department: string;
  avgScore: number;
  completenessPct: number;
  kpisAchieved: number;
  kpisTotal: number;
  rating: number;
}

export interface TrendPoint {
  label: string;
  avgScore: number;
  targetScore: number;
  executionPct?: number;
}

export interface PerspectiveQuarterPoint {
  quarter: string;
  financial: number;
  customer: number;
  internalProcess: number;
  learningGrowth: number;
  target: number;
  composite: number;
}

export interface StrategicRisk {
  id: string;
  code: string;
  title: string;
  perspective: string;
  ownerUnit: string;
  likelihood: 1 | 2 | 3 | 4 | 5;
  impact: 1 | 2 | 3 | 4 | 5;
  exposureScore: number;
  severity: 'LOW' | 'MODERATE' | 'HIGH' | 'CRITICAL';
  status: 'MITIGATING' | 'OPEN' | 'MONITORED' | 'CLOSED';
  mitigationPlan: string;
}

export interface OverdueDeliverable {
  id: string;
  kind: 'ACTION_PLAN' | 'KPI_ACTUAL' | 'MILESTONE' | 'EVIDENCE';
  title: string;
  owner: string;
  unit: string;
  dueDate: string;
  daysOverdue: number;
}

export interface ScorecardSnapshot {
  id: string;
  subjectType: 'ENTERPRISE' | 'UNIT' | 'EMPLOYEE';
  subjectCode: string;
  subjectName: string;
  cycleLabel: string;
  periodLabel: string;
  version: number;
  finalScore: number;
  rating: number;
  completenessPct: number;
  finalizedAt: string;
  sha256Prefix: string;
}

export interface ExecutiveDataset {
  cycleId: string;
  periodId: string | null;
  overallScore: number;
  scoreDelta: number;
  snapshotMeanScore: number;
  planExecutionPct: number;
  totalObjectives: number;
  achievedCount: number;
  partialCount: number;
  unachievedCount: number;
  totalKpis: number;
  distribution: { band: string; count: number; color: string }[];
  perspectives: PerspectivePerformance[];
  departments: DepartmentPerformance[];
  quarterlyTrend: TrendPoint[];
  perspectiveQuarterlyHistory: PerspectiveQuarterPoint[];
  annualTrend: TrendPoint[];
  approvals: { approved: number; pending: number; returned: number; rejected: number };
  insights: string[];
}
