export type GrantScope = 'NONE' | 'GLOBAL' | 'DIRECTORATE' | 'BRANCH' | 'TEAM' | 'SELF';

export type FieldAccessMode = 'DEFAULT' | 'READ' | 'WRITE' | 'MASKED' | 'HIDDEN';

export interface RbacRoleRecord {
  id: string;
  name: string;
  displayName: string;
  description: string;
  defaultScope: 'ALL_ORG' | 'DIRECTORATE' | 'BRANCH' | 'TEAM' | 'SELF';
  isSystem: boolean;
  userCount: number;
  status: 'ACTIVE' | 'INACTIVE';
}

export interface RbacPermissionRecord {
  id: string;
  code: string;
  module:
    | 'Strategy & Planning'
    | 'Cascading'
    | 'Execution'
    | 'Scoring & Snapshots'
    | 'Talent & Growth'
    | 'Organisation'
    | 'Workflow & Approvals'
    | 'Reports & Audit'
    | 'Administration'
    | 'Compensation';
  name: string;
  description: string;
  riskTier: 'STANDARD' | 'ELEVATED' | 'CRITICAL';
}

export interface SodRuleRecord {
  id: string;
  code: string;
  name: string;
  permA: string;
  permB: string;
  severity: 'HIGH' | 'CRITICAL' | 'MODERATE';
  rationale: string;
}

export interface RbacUserRecord {
  id: string;
  fullName: string;
  email: string;
  employeeCode: string;
  unitCode: string;
  unitName: string;
  roles: string[];
  mfaEnabled: boolean;
  lastLogin: string;
  status: 'ACTIVE' | 'LOCKED';
}

export interface RlsOrgAccessRecord {
  id: string;
  userId: string;
  userEmail: string;
  fullName: string;
  orgUnitCode: string;
  orgPathPrefix: string;
  accessLevel: 'READ' | 'WRITE' | 'APPROVE';
  includeDescendants: boolean;
  expiresAt: string;
  status: 'ACTIVE' | 'EXPIRED';
}

export interface FieldAccessPolicyRecord {
  id: string;
  entityName: string;
  fieldName: string;
  protectionMode: 'HIDDEN' | 'MASKED' | 'READ_ONLY';
  exemptRoles: string;
  complianceTag: string;
  status: 'ENABLED' | 'INACTIVE';
}

export interface GovernanceAlertRuleRecord {
  id: string;
  code: string;
  name: string;
  metric: string;
  condition: string;
  channel: 'IN_APP_EMAIL' | 'SIEM_WEBHOOK' | 'EXEC_DIGEST';
  severity: 'HIGH' | 'CRITICAL' | 'MODERATE';
  status: 'ENABLED' | 'INACTIVE';
}

export const INITIAL_RBAC_ROLES: RbacRoleRecord[] = [
  { id: 'role-sa', name: 'SystemAdmin', displayName: 'System Administrator', description: 'Full platform governance, RBAC administration, SSO, field security, and tenant settings.', defaultScope: 'ALL_ORG', isSystem: true, userCount: 2, status: 'ACTIVE' },
  { id: 'role-dg', name: 'DirectorGeneral', displayName: 'Director General / Executive', description: 'Enterprise scorecard oversight, strategic plan approval, snapshot sign-off, and executive audit view.', defaultScope: 'ALL_ORG', isSystem: true, userCount: 2, status: 'ACTIVE' },
  { id: 'role-pd', name: 'PlanningDirector', displayName: 'Planning & M&E Director', description: 'Plan lifecycle governance, cascading completeness gates, fiscal period locking, and restatement moderation.', defaultScope: 'ALL_ORG', isSystem: true, userCount: 4, status: 'ACTIVE' },
  { id: 'role-bm', name: 'BranchManager', displayName: 'Regional Hub / Branch Manager', description: 'Hub-scoped scorecard execution, evidence verification, branch cascading, and regional team appraisals.', defaultScope: 'BRANCH', isSystem: true, userCount: 19, status: 'ACTIVE' },
  { id: 'role-mgr', name: 'Manager', displayName: 'Directorate / Unit Manager', description: 'Approve direct-report actuals, conduct 1:1 check-ins, score competencies, and manage operational deliverables.', defaultScope: 'TEAM', isSystem: true, userCount: 46, status: 'ACTIVE' },
  { id: 'role-hr', name: 'HrOfficer', displayName: 'HR & Talent Officer', description: 'Employee directory lifecycle, calibration boards, PIPs, 9-Box succession, and compensation matrices.', defaultScope: 'ALL_ORG', isSystem: true, userCount: 7, status: 'ACTIVE' },
  { id: 'role-aud', name: 'Auditor', displayName: 'Internal Auditor', description: 'Read-only tamper-evident SHA-256 score ledger verification, legal holds, and SIEM audit export.', defaultScope: 'ALL_ORG', isSystem: true, userCount: 3, status: 'ACTIVE' },
  { id: 'role-emp', name: 'Employee', displayName: 'Standard Employee', description: 'Personal Balanced Scorecard contract, periodic actuals submission, evidence upload, and self-appraisal.', defaultScope: 'SELF', isSystem: true, userCount: 1412, status: 'ACTIVE' },
];

export const INITIAL_PERMISSIONS: RbacPermissionRecord[] = [
  { id: 'perm-1', code: 'Plan.View', module: 'Strategy & Planning', name: 'View Strategic Plans & Tree', description: 'Inspect enterprise plans, perspectives, objectives, and Gantt schedules.', riskTier: 'STANDARD' },
  { id: 'perm-2', code: 'Plan.Design', module: 'Strategy & Planning', name: 'Design & Edit Plan Architecture', description: 'Create, clone, reorder, and balance strategic plans, objectives, and KPIs.', riskTier: 'ELEVATED' },
  { id: 'perm-3', code: 'Cycle.Lock', module: 'Strategy & Planning', name: 'Lock & Close Fiscal Periods', description: 'Freeze measurement periods and close strategic planning cycles.', riskTier: 'CRITICAL' },
  { id: 'perm-4', code: 'Cascade.Manage', module: 'Cascading', name: 'Cascade & Reconcile Weights', description: 'Assign parent-to-child unit allocations and override reconciliation gates.', riskTier: 'ELEVATED' },
  { id: 'perm-5', code: 'Actuals.Submit', module: 'Execution', name: 'Submit Periodic KPI Actuals', description: 'Record KPI actual values and upload supporting documentary evidence.', riskTier: 'STANDARD' },
  { id: 'perm-6', code: 'Evidence.Verify', module: 'Execution', name: 'Verify or Return Evidence', description: 'Approve or reject documentary evidence packs submitted by units.', riskTier: 'ELEVATED' },
  { id: 'perm-7', code: 'Snapshot.Finalize', module: 'Scoring & Snapshots', name: 'Finalize & Seal Snapshots', description: 'Generate immutable SHA-256 scorecard snapshots after completeness pass.', riskTier: 'CRITICAL' },
  { id: 'perm-8', code: 'Restatement.Approve', module: 'Scoring & Snapshots', name: 'Approve Score Restatements', description: 'Authorize post-finalization score restatements with audit reason.', riskTier: 'CRITICAL' },
  { id: 'perm-9', code: 'Talent.Calibrate', module: 'Talent & Growth', name: 'Moderate Calibration & 9-Box', description: 'Adjust calibration curves, succession bench tags, and 360 reviews.', riskTier: 'ELEVATED' },
  { id: 'perm-10', code: 'Org.Manage', module: 'Organisation', name: 'Manage Org Units & Employees', description: 'Create/edit units, employee placements, reporting lines, and positions.', riskTier: 'ELEVATED' },
  { id: 'perm-11', code: 'Workflow.Approve', module: 'Workflow & Approvals', name: 'Approve Workflow Submissions', description: 'Sign off or return workflow inbox requests and manage delegations.', riskTier: 'ELEVATED' },
  { id: 'perm-12', code: 'Reports.Export', module: 'Reports & Audit', name: 'Generate & Export Reports', description: 'Run RPT-01..12 executive packs and multidimensional pivot exports.', riskTier: 'STANDARD' },
  { id: 'perm-13', code: 'Audit.Inspect', module: 'Reports & Audit', name: 'Inspect SHA-256 Audit Ledger', description: 'Read cryptographic score audit trail, verify continuity, and export SIEM.', riskTier: 'ELEVATED' },
  { id: 'perm-14', code: 'Comp.Manage', module: 'Compensation', name: 'Manage Salary Bands & Bonus', description: 'Configure merit bands, pay equity cycles, and IFMIS payroll export.', riskTier: 'CRITICAL' },
  { id: 'perm-15', code: 'Admin.Policies', module: 'Administration', name: 'Configure Scoring Policies & Jobs', description: 'Modify stretch caps, floor cutoffs, connectors, and background jobs.', riskTier: 'CRITICAL' },
  { id: 'perm-16', code: 'Security.Rbac', module: 'Administration', name: 'Administer Roles, RLS & Security', description: 'Full access to roles, permissions, user assignments, RLS paths, and masking.', riskTier: 'CRITICAL' },
];

export const INITIAL_ROLE_GRANTS: Record<string, string[]> = {
  SystemAdmin: INITIAL_PERMISSIONS.map((p) => p.code),
  DirectorGeneral: ['Plan.View', 'Cascade.Manage', 'Evidence.Verify', 'Snapshot.Finalize', 'Restatement.Approve', 'Talent.Calibrate', 'Workflow.Approve', 'Reports.Export', 'Audit.Inspect'],
  PlanningDirector: ['Plan.View', 'Plan.Design', 'Cycle.Lock', 'Cascade.Manage', 'Evidence.Verify', 'Snapshot.Finalize', 'Restatement.Approve', 'Workflow.Approve', 'Reports.Export', 'Admin.Policies'],
  BranchManager: ['Plan.View', 'Cascade.Manage', 'Actuals.Submit', 'Evidence.Verify', 'Talent.Calibrate', 'Workflow.Approve', 'Reports.Export'],
  Manager: ['Plan.View', 'Actuals.Submit', 'Evidence.Verify', 'Talent.Calibrate', 'Workflow.Approve', 'Reports.Export'],
  HrOfficer: ['Plan.View', 'Talent.Calibrate', 'Org.Manage', 'Reports.Export', 'Comp.Manage'],
  Auditor: ['Plan.View', 'Reports.Export', 'Audit.Inspect'],
  Employee: ['Plan.View', 'Actuals.Submit', 'Reports.Export'],
};

function buildInitialScopedGrants(): Record<string, Record<string, GrantScope>> {
  const out: Record<string, Record<string, GrantScope>> = {};
  for (const role of INITIAL_RBAC_ROLES) {
    const scopeMap: Record<string, GrantScope> = {};
    const defaultTier: GrantScope =
      role.defaultScope === 'ALL_ORG' ? 'GLOBAL' : role.defaultScope;
    for (const code of INITIAL_ROLE_GRANTS[role.name] ?? []) {
      scopeMap[code] = code === 'Plan.View' && role.name !== 'Employee' ? 'GLOBAL' : defaultTier;
    }
    out[role.name] = scopeMap;
  }
  return out;
}

export const INITIAL_SCOPED_GRANTS: Record<string, Record<string, GrantScope>> = buildInitialScopedGrants();

export const INITIAL_SOD_RULES: SodRuleRecord[] = [
  {
    id: 'sod-1',
    code: 'SOD-01',
    name: 'Self-Verification of Performance Actuals',
    permA: 'Actuals.Submit',
    permB: 'Evidence.Verify',
    severity: 'HIGH',
    rationale: 'Users entering KPI actuals must not verify their own supporting documentary evidence without independent sign-off.',
  },
  {
    id: 'sod-2',
    code: 'SOD-02',
    name: 'Plan Architecture vs. Snapshot Finalization',
    permA: 'Plan.Design',
    permB: 'Snapshot.Finalize',
    severity: 'HIGH',
    rationale: 'Strategic plan designers altering weights and targets should be segregated from final snapshot sealing.',
  },
  {
    id: 'sod-3',
    code: 'SOD-03',
    name: 'Compensation Authority vs. Score Restatement',
    permA: 'Comp.Manage',
    permB: 'Restatement.Approve',
    severity: 'CRITICAL',
    rationale: 'Separates merit/bonus payout administration from post-close performance score restatement approvals.',
  },
  {
    id: 'sod-4',
    code: 'SOD-04',
    name: 'RBAC Privilege Control vs. Audit Sign-Off',
    permA: 'Security.Rbac',
    permB: 'Audit.Inspect',
    severity: 'CRITICAL',
    rationale: 'Prevents security administrators from holding sole custody of compliance audit ledger inspection.',
  },
  {
    id: 'sod-5',
    code: 'SOD-05',
    name: 'Period Close Lock vs. Actuals Submission',
    permA: 'Cycle.Lock',
    permB: 'Actuals.Submit',
    severity: 'MODERATE',
    rationale: 'Ensures fiscal close controllers cannot submit operational KPI values into the period they lock.',
  },
  {
    id: 'sod-6',
    code: 'SOD-06',
    name: 'Cascade Weight Allocation vs. Snapshot Finalization',
    permA: 'Cascade.Manage',
    permB: 'Snapshot.Finalize',
    severity: 'MODERATE',
    rationale: 'Maintains dual-control between organizational allocation weighting and official snapshot sealing.',
  },
];

export const INITIAL_RBAC_USERS: RbacUserRecord[] = [
  { id: 'usr-1', fullName: 'Yitamen Ayele', email: 'yitamen.ayele@epss.gov.et', employeeCode: 'EPSS-00412', unitCode: 'EPSS-HQ', unitName: 'EPSS Headquarters', roles: ['DirectorGeneral', 'SystemAdmin'], mfaEnabled: true, lastLogin: '2025-12-14 08:42 UTC', status: 'ACTIVE' },
  { id: 'usr-2', fullName: 'Meron Tsegaye', email: 'meron.t@epss.gov.et', employeeCode: 'EPSS-00501', unitCode: 'EPSS-HQ', unitName: 'Planning & M&E Directorate', roles: ['PlanningDirector'], mfaEnabled: true, lastLogin: '2025-12-14 09:15 UTC', status: 'ACTIVE' },
  { id: 'usr-3', fullName: 'Tigist Hailu', email: 'tigist.h@epss.gov.et', employeeCode: 'EPSS-01322', unitCode: 'HUB-AA', unitName: 'Addis Ababa Central Hub', roles: ['BranchManager', 'Manager'], mfaEnabled: true, lastLogin: '2025-12-14 07:50 UTC', status: 'ACTIVE' },
  { id: 'usr-4', fullName: 'Abebe Bikila', email: 'abebe.b@epss.gov.et', employeeCode: 'EPSS-01745', unitCode: 'HUB-AD', unitName: 'Adama Regional Hub', roles: ['BranchManager'], mfaEnabled: true, lastLogin: '2025-12-13 17:10 UTC', status: 'ACTIVE' },
  { id: 'usr-5', fullName: 'Selamawit Tadesse', email: 'selamawit.t@epss.gov.et', employeeCode: 'EPSS-01104', unitCode: 'DIR-PROC', unitName: 'Procurement & Tender Directorate', roles: ['Manager'], mfaEnabled: true, lastLogin: '2025-12-14 10:02 UTC', status: 'ACTIVE' },
  { id: 'usr-6', fullName: 'Rahel Desta', email: 'rahel.d@epss.gov.et', employeeCode: 'EPSS-00877', unitCode: 'EPSS-HQ', unitName: 'HR & Talent Development', roles: ['HrOfficer'], mfaEnabled: true, lastLogin: '2025-12-14 08:11 UTC', status: 'ACTIVE' },
  { id: 'usr-7', fullName: 'Girma Tesema', email: 'girma.t@epss.gov.et', employeeCode: 'EPSS-00619', unitCode: 'EPSS-HQ', unitName: 'Internal Audit Office', roles: ['Auditor'], mfaEnabled: true, lastLogin: '2025-12-13 16:40 UTC', status: 'ACTIVE' },
  { id: 'usr-8', fullName: 'Hagos Gebre', email: 'hagos.g@epss.gov.et', employeeCode: 'EPSS-02114', unitCode: 'HUB-MK', unitName: 'Mekelle Regional Hub', roles: ['Employee'], mfaEnabled: false, lastLogin: '2025-12-10 11:20 UTC', status: 'LOCKED' },
];

export const INITIAL_RLS_ACCESS: RlsOrgAccessRecord[] = [
  { id: 'rls-1', userId: 'usr-1', userEmail: 'yitamen.ayele@epss.gov.et', fullName: 'Yitamen Ayele', orgUnitCode: 'EPSS-HQ', orgPathPrefix: '/EPSS-HQ', accessLevel: 'APPROVE', includeDescendants: true, expiresAt: '2027-07-07', status: 'ACTIVE' },
  { id: 'rls-2', userId: 'usr-3', userEmail: 'tigist.h@epss.gov.et', fullName: 'Tigist Hailu', orgUnitCode: 'HUB-AA', orgPathPrefix: '/EPSS-HQ/HUB-AA', accessLevel: 'APPROVE', includeDescendants: true, expiresAt: '2026-07-07', status: 'ACTIVE' },
  { id: 'rls-3', userId: 'usr-4', userEmail: 'abebe.b@epss.gov.et', fullName: 'Abebe Bikila', orgUnitCode: 'HUB-AD', orgPathPrefix: '/EPSS-HQ/HUB-AD', accessLevel: 'WRITE', includeDescendants: true, expiresAt: '2026-07-07', status: 'ACTIVE' },
  { id: 'rls-4', userId: 'usr-5', userEmail: 'selamawit.t@epss.gov.et', fullName: 'Selamawit Tadesse', orgUnitCode: 'DIR-PROC', orgPathPrefix: '/EPSS-HQ/DIR-PROC', accessLevel: 'APPROVE', includeDescendants: true, expiresAt: '2026-07-07', status: 'ACTIVE' },
  { id: 'rls-5', userId: 'usr-7', userEmail: 'girma.t@epss.gov.et', fullName: 'Girma Tesema', orgUnitCode: 'EPSS-HQ', orgPathPrefix: '/EPSS-HQ', accessLevel: 'READ', includeDescendants: true, expiresAt: '2027-07-07', status: 'ACTIVE' },
];

export const INITIAL_FIELD_POLICIES: FieldAccessPolicyRecord[] = [
  { id: 'fp-1', entityName: 'CompensationReview', fieldName: 'ProposedBonusAmount', protectionMode: 'MASKED', exemptRoles: 'SystemAdmin,HrOfficer,DirectorGeneral', complianceTag: 'PAYROLL_CONFIDENTIAL', status: 'ENABLED' },
  { id: 'fp-2', entityName: 'Employee', fieldName: 'NationalIdNumber', protectionMode: 'HIDDEN', exemptRoles: 'SystemAdmin,HrOfficer', complianceTag: 'PII_STRICT', status: 'ENABLED' },
  { id: 'fp-3', entityName: 'ScorecardSnapshot', fieldName: 'AuditVerificationHash', protectionMode: 'READ_ONLY', exemptRoles: 'SystemAdmin', complianceTag: 'IMMUTABLE_LEDGER', status: 'ENABLED' },
  { id: 'fp-4', entityName: 'PerformanceImprovementPlan', fieldName: 'HrConfidentialNotes', protectionMode: 'MASKED', exemptRoles: 'SystemAdmin,HrOfficer,Manager', complianceTag: 'HR_PRIVACY', status: 'ENABLED' },
];

export const INITIAL_FIELD_MATRIX: Record<string, Record<string, FieldAccessMode>> = {
  'CompensationReview.ProposedBonusAmount': {
    SystemAdmin: 'WRITE', DirectorGeneral: 'READ', PlanningDirector: 'MASKED', BranchManager: 'MASKED', Manager: 'HIDDEN', HrOfficer: 'WRITE', Auditor: 'READ', Employee: 'HIDDEN',
  },
  'Employee.NationalIdNumber': {
    SystemAdmin: 'WRITE', DirectorGeneral: 'MASKED', PlanningDirector: 'HIDDEN', BranchManager: 'HIDDEN', Manager: 'HIDDEN', HrOfficer: 'WRITE', Auditor: 'MASKED', Employee: 'READ',
  },
  'ScorecardSnapshot.AuditVerificationHash': {
    SystemAdmin: 'READ', DirectorGeneral: 'READ', PlanningDirector: 'READ', BranchManager: 'READ', Manager: 'READ', HrOfficer: 'READ', Auditor: 'READ', Employee: 'HIDDEN',
  },
  'PerformanceImprovementPlan.HrConfidentialNotes': {
    SystemAdmin: 'WRITE', DirectorGeneral: 'READ', PlanningDirector: 'MASKED', BranchManager: 'READ', Manager: 'WRITE', HrOfficer: 'WRITE', Auditor: 'READ', Employee: 'HIDDEN',
  },
};

export const INITIAL_ALERT_RULES: GovernanceAlertRuleRecord[] = [
  { id: 'alr-1', code: 'ALR-SEC-01', name: 'Privilege Escalation / Role Change', metric: 'RoleAssignmentMutation', condition: 'Any SystemAdmin role grant', channel: 'SIEM_WEBHOOK', severity: 'CRITICAL', status: 'ENABLED' },
  { id: 'alr-2', code: 'ALR-GOV-02', name: 'Post-Finalization Restatement Request', metric: 'RestatementSubmitted', condition: 'Score delta > +/- 2.0%', channel: 'IN_APP_EMAIL', severity: 'HIGH', status: 'ENABLED' },
  { id: 'alr-3', code: 'ALR-SLA-03', name: 'Workflow Approval SLA Breach', metric: 'PendingApprovalAge', condition: 'Age > 48 hours', channel: 'EXEC_DIGEST', severity: 'MODERATE', status: 'ENABLED' },
];
