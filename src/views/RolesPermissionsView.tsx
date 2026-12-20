import React, { useMemo, useState } from 'react';
import {
  AlertTriangle,
  BellRing,
  CheckSquare,
  CopyPlus,
  EyeOff,
  FolderTree,
  GitCompare,
  KeyRound,
  Lock,
  Plus,
  Save,
  SearchCheck,
  Shield,
  ShieldAlert,
  ShieldCheck,
  Unlock,
  UserPlus,
  Users,
} from 'lucide-react';
import {
  INITIAL_ALERT_RULES,
  INITIAL_FIELD_MATRIX,
  INITIAL_FIELD_POLICIES,
  INITIAL_PERMISSIONS,
  INITIAL_RBAC_ROLES,
  INITIAL_RBAC_USERS,
  INITIAL_RLS_ACCESS,
  INITIAL_SCOPED_GRANTS,
  INITIAL_SOD_RULES,
  type FieldAccessMode,
  type FieldAccessPolicyRecord,
  type GovernanceAlertRuleRecord,
  type GrantScope,
  type RbacPermissionRecord,
  type RbacRoleRecord,
  type RbacUserRecord,
  type RlsOrgAccessRecord,
} from '../data/rbacData';
import { ORG_UNITS } from '../data/epmsViewsData';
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
  SecondaryButton,
  StatusText,
  TabBar,
  ToastBanner,
} from '../components/ui/WorkspacePrimitives';

const MODULES: RbacPermissionRecord['module'][] = [
  'Strategy & Planning',
  'Cascading',
  'Execution',
  'Scoring & Snapshots',
  'Talent & Growth',
  'Organisation',
  'Workflow & Approvals',
  'Reports & Audit',
  'Compensation',
  'Administration',
];

const SCOPE_TIERS: GrantScope[] = ['GLOBAL', 'DIRECTORATE', 'BRANCH', 'TEAM', 'SELF'];
const FIELD_MODES: FieldAccessMode[] = ['READ', 'WRITE', 'MASKED', 'HIDDEN', 'DEFAULT'];

const ROLE_PRESETS: Record<string, { label: string; scope: GrantScope; codes: string[] | null }> = {
  READ_ONLY: {
    label: 'Read-Only Observer',
    scope: 'GLOBAL',
    codes: ['Plan.View', 'Reports.Export'],
  },
  BRANCH_LEAD: {
    label: 'Regional Branch Lead',
    scope: 'BRANCH',
    codes: ['Plan.View', 'Cascade.Manage', 'Actuals.Submit', 'Evidence.Verify', 'Talent.Calibrate', 'Workflow.Approve', 'Reports.Export'],
  },
  AUDITOR: {
    label: 'Independent Auditor',
    scope: 'GLOBAL',
    codes: ['Plan.View', 'Reports.Export', 'Audit.Inspect'],
  },
  FULL_GOVERNANCE: {
    label: 'Full Administrative Grant',
    scope: 'GLOBAL',
    codes: null,
  },
};

interface SodConflictHit {
  id: string;
  ruleCode: string;
  ruleName: string;
  targetType: 'Role' | 'Multi-Role User';
  targetKey: string;
  targetLabel: string;
  pair: string;
  permB: string;
  severity: 'HIGH' | 'CRITICAL' | 'MODERATE';
  rationale: string;
}

export function RolesPermissionsView() {
  const [activeTab, setActiveTab] = useState<'roles' | 'matrix' | 'sod' | 'users' | 'rls' | 'security'>('roles');
  const [toast, setToast] = useState<{ msg: string; tone: 'success' | 'warning' | 'error' } | null>(null);

  // Core RBAC state (scope-tiered grants)
  const [roles, setRoles] = useState<RbacRoleRecord[]>(INITIAL_RBAC_ROLES);
  const [permissions, setPermissions] = useState<RbacPermissionRecord[]>(INITIAL_PERMISSIONS);
  const [scopedGrants, setScopedGrants] = useState<Record<string, Record<string, GrantScope>>>(INITIAL_SCOPED_GRANTS);
  const [savedScopedGrants, setSavedScopedGrants] = useState<Record<string, Record<string, GrantScope>>>(INITIAL_SCOPED_GRANTS);
  const [users, setUsers] = useState<RbacUserRecord[]>(INITIAL_RBAC_USERS);
  const [rlsEntries, setRlsEntries] = useState<RlsOrgAccessRecord[]>(INITIAL_RLS_ACCESS);
  const [fieldPolicies, setFieldPolicies] = useState<FieldAccessPolicyRecord[]>(INITIAL_FIELD_POLICIES);
  const [fieldMatrix, setFieldMatrix] = useState<Record<string, Record<string, FieldAccessMode>>>(INITIAL_FIELD_MATRIX);
  const [alertRules, setAlertRules] = useState<GovernanceAlertRuleRecord[]>(INITIAL_ALERT_RULES);

  // Selection, Comparator, Preset & Simulator state
  const [selectedRole, setSelectedRole] = useState<RbacRoleRecord>(INITIAL_RBAC_ROLES[0]);
  const [compareRoleA, setCompareRoleA] = useState<string>('BranchManager');
  const [compareRoleB, setCompareRoleB] = useState<string>('Manager');
  const [matrixModuleFilter, setMatrixModuleFilter] = useState<string>('ALL');
  const [matrixSearch, setMatrixSearch] = useState('');
  const [presetTargetRole, setPresetTargetRole] = useState<string>('BranchManager');
  const [presetKey, setPresetKey] = useState<string>('BRANCH_LEAD');
  const [simUserId, setSimUserId] = useState<string>(INITIAL_RBAC_USERS[2].id);
  const [simUnitCode, setSimUnitCode] = useState<string>('HUB-AA');

  // Modals
  const [roleModal, setRoleModal] = useState<{ mode: 'create' | 'edit' | 'clone'; source?: RbacRoleRecord } | null>(null);
  const [roleForm, setRoleForm] = useState({
    name: '',
    displayName: '',
    description: '',
    defaultScope: 'BRANCH' as RbacRoleRecord['defaultScope'],
  });

  const [permModal, setPermModal] = useState<{ mode: 'create' | 'edit'; item?: RbacPermissionRecord } | null>(null);
  const [permForm, setPermForm] = useState({
    code: '',
    module: 'Strategy & Planning' as RbacPermissionRecord['module'],
    name: '',
    description: '',
    riskTier: 'STANDARD' as RbacPermissionRecord['riskTier'],
  });

  const [userModal, setUserModal] = useState<{ mode: 'create' | 'edit'; item?: RbacUserRecord } | null>(null);
  const [userForm, setUserForm] = useState({
    fullName: '',
    email: '',
    employeeCode: '',
    unitCode: 'EPSS-HQ',
    unitName: 'EPSS Headquarters',
    roles: ['Employee'] as string[],
    mfaEnabled: true,
  });

  const [rlsModal, setRlsModal] = useState<{ mode: 'create' | 'edit'; item?: RlsOrgAccessRecord } | null>(null);
  const [rlsForm, setRlsForm] = useState({
    userEmail: INITIAL_RBAC_USERS[0].email,
    fullName: INITIAL_RBAC_USERS[0].fullName,
    orgUnitCode: 'HUB-AA',
    orgPathPrefix: '/EPSS-HQ/HUB-AA',
    accessLevel: 'WRITE' as RlsOrgAccessRecord['accessLevel'],
    includeDescendants: true,
    expiresAt: '2026-12-31',
  });

  const [fpModal, setFpModal] = useState<{ mode: 'create' | 'edit'; item?: FieldAccessPolicyRecord } | null>(null);
  const [fpForm, setFpForm] = useState({
    entityName: 'CompensationReview',
    fieldName: '',
    protectionMode: 'MASKED' as FieldAccessPolicyRecord['protectionMode'],
    exemptRoles: 'SystemAdmin,HrOfficer',
    complianceTag: 'PII_CONFIDENTIAL',
    status: 'ENABLED' as FieldAccessPolicyRecord['status'],
  });

  const [alertModal, setAlertModal] = useState<{ mode: 'create' | 'edit'; item?: GovernanceAlertRuleRecord } | null>(null);
  const [alertForm, setAlertForm] = useState({
    code: '',
    name: '',
    metric: 'ScoreVariancePct',
    condition: 'Delta > 10%',
    channel: 'IN_APP_EMAIL' as GovernanceAlertRuleRecord['channel'],
    severity: 'HIGH' as GovernanceAlertRuleRecord['severity'],
    status: 'ENABLED' as GovernanceAlertRuleRecord['status'],
  });

  const [confirmDelete, setConfirmDelete] = useState<{
    title: string;
    message: string;
    onConfirm: () => void;
  } | null>(null);

  const dirtyCount = useMemo(() => {
    let diff = 0;
    for (const r of roles) {
      const a = scopedGrants[r.name] ?? {};
      const b = savedScopedGrants[r.name] ?? {};
      for (const p of permissions) {
        if ((a[p.code] ?? 'NONE') !== (b[p.code] ?? 'NONE')) diff++;
      }
    }
    return diff;
  }, [roles, scopedGrants, savedScopedGrants, permissions]);

  const totalGrantCount = useMemo(() => {
    let total = 0;
    for (const r of roles) {
      const g = scopedGrants[r.name] ?? {};
      total += Object.values(g).filter((s) => s && s !== 'NONE').length;
    }
    return total;
  }, [roles, scopedGrants]);

  const activeAdminCount = useMemo(
    () => users.filter((u) => u.status === 'ACTIVE' && u.roles.includes('SystemAdmin')).length,
    [users]
  );

  // Live Separation of Duties (SoD) conflict calculation across non-SystemAdmin roles and multi-role users
  const sodConflicts = useMemo<SodConflictHit[]>(() => {
    const hits: SodConflictHit[] = [];
    for (const r of roles) {
      if (r.name === 'SystemAdmin') continue;
      const g = scopedGrants[r.name] ?? {};
      for (const rule of INITIAL_SOD_RULES) {
        if ((g[rule.permA] && g[rule.permA] !== 'NONE') && (g[rule.permB] && g[rule.permB] !== 'NONE')) {
          hits.push({
            id: `${rule.id}-${r.name}`,
            ruleCode: rule.code,
            ruleName: rule.name,
            targetType: 'Role',
            targetKey: r.name,
            targetLabel: `${r.displayName} (${r.name})`,
            pair: `${rule.permA} + ${rule.permB}`,
            permB: rule.permB,
            severity: rule.severity,
            rationale: rule.rationale,
          });
        }
      }
    }
    for (const u of users) {
      if (u.roles.includes('SystemAdmin') || u.roles.length < 2) continue;
      const unionCodes = new Set<string>();
      for (const rn of u.roles) {
        for (const [code, scope] of Object.entries(scopedGrants[rn] ?? {})) {
          if (scope && scope !== 'NONE') unionCodes.add(code);
        }
      }
      for (const rule of INITIAL_SOD_RULES) {
        if (unionCodes.has(rule.permA) && unionCodes.has(rule.permB)) {
          const alreadyFlaggedOnSingleRole = hits.some(
            (h) => h.targetType === 'Role' && h.ruleCode === rule.code && u.roles.includes(h.targetKey)
          );
          if (!alreadyFlaggedOnSingleRole) {
            hits.push({
              id: `${rule.id}-${u.id}`,
              ruleCode: rule.code,
              ruleName: rule.name,
              targetType: 'Multi-Role User',
              targetKey: u.id,
              targetLabel: `${u.fullName} (${u.roles.join(' + ')})`,
              pair: `${rule.permA} + ${rule.permB}`,
              permB: rule.permB,
              severity: rule.severity,
              rationale: rule.rationale,
            });
          }
        }
      }
    }
    return hits;
  }, [roles, users, scopedGrants]);

  const filteredPermissions = useMemo(() => {
    const q = matrixSearch.trim().toLowerCase();
    return permissions.filter((p) => {
      if (matrixModuleFilter !== 'ALL' && p.module !== matrixModuleFilter) return false;
      if (!q) return true;
      return (
        p.code.toLowerCase().includes(q) ||
        p.name.toLowerCase().includes(q) ||
        p.module.toLowerCase().includes(q)
      );
    });
  }, [permissions, matrixModuleFilter, matrixSearch]);

  const groupedPermissions = useMemo(() => {
    const groups: { module: string; items: RbacPermissionRecord[] }[] = [];
    for (const mod of MODULES) {
      const items = filteredPermissions.filter((p) => p.module === mod);
      if (items.length > 0) groups.push({ module: mod, items });
    }
    return groups;
  }, [filteredPermissions]);

  // Role Diff Comparator
  const roleDiff = useMemo(() => {
    const mapA = scopedGrants[compareRoleA] ?? {};
    const mapB = scopedGrants[compareRoleB] ?? {};
    const onlyA: { perm: RbacPermissionRecord; scope: GrantScope }[] = [];
    const both: { perm: RbacPermissionRecord; scopeA: GrantScope; scopeB: GrantScope }[] = [];
    const onlyB: { perm: RbacPermissionRecord; scope: GrantScope }[] = [];

    for (const p of permissions) {
      const sA = mapA[p.code] && mapA[p.code] !== 'NONE' ? mapA[p.code] : null;
      const sB = mapB[p.code] && mapB[p.code] !== 'NONE' ? mapB[p.code] : null;
      if (sA && sB) both.push({ perm: p, scopeA: sA, scopeB: sB });
      else if (sA) onlyA.push({ perm: p, scope: sA });
      else if (sB) onlyB.push({ perm: p, scope: sB });
    }
    return { onlyA, both, onlyB };
  }, [compareRoleA, compareRoleB, permissions, scopedGrants]);

  // Effective Access Simulator computation
  const simResult = useMemo(() => {
    const user = users.find((u) => u.id === simUserId) ?? users[0];
    const unit = ORG_UNITS.find((o) => o.code === simUnitCode) ?? ORG_UNITS[0];
    const scopeRank: Record<GrantScope, number> = { NONE: 0, SELF: 1, TEAM: 2, BRANCH: 3, DIRECTORATE: 4, GLOBAL: 5 };

    const effectiveRows = permissions.map((p) => {
      let bestScope: GrantScope = 'NONE';
      let viaRole = '—';
      for (const rn of user?.roles ?? []) {
        const s = scopedGrants[rn]?.[p.code] ?? 'NONE';
        if (scopeRank[s] > scopeRank[bestScope]) {
          bestScope = s;
          viaRole = rn;
        }
      }
      return {
        id: p.id,
        code: p.code,
        module: p.module,
        name: p.name,
        decision: bestScope !== 'NONE' ? 'GRANTED' : 'DENIED',
        viaRole,
        scopeTier: bestScope,
      };
    });

    const userRls = rlsEntries.filter((r) => r.userEmail === user?.email && r.status === 'ACTIVE');
    const unitMatch =
      (user?.roles ?? []).includes('SystemAdmin') ||
      (user?.roles ?? []).includes('DirectorGeneral') ||
      user?.unitCode === unit?.code ||
      userRls.some((r) => r.orgUnitCode === unit?.code || (r.includeDescendants && r.orgPathPrefix === '/EPSS-HQ'));

    const allowedCount = effectiveRows.filter((r) => r.decision === 'GRANTED').length;
    return { user, unit, effectiveRows, userRls, unitMatch, allowedCount };
  }, [simUserId, simUnitCode, users, permissions, scopedGrants, rlsEntries]);

  function notify(msg: string, tone: 'success' | 'warning' | 'error' = 'success') {
    setToast({ msg, tone });
  }

  // --- Role CRUD ---
  function openRoleModal(mode: 'create' | 'edit' | 'clone', source?: RbacRoleRecord) {
    if (mode === 'create') {
      setRoleForm({ name: '', displayName: '', description: '', defaultScope: 'BRANCH' });
    } else if (source) {
      setRoleForm({
        name: mode === 'clone' ? `${source.name}Custom` : source.name,
        displayName: mode === 'clone' ? `${source.displayName} (Copy)` : source.displayName,
        description: source.description,
        defaultScope: source.defaultScope,
      });
    }
    setRoleModal({ mode, source });
  }

  function submitRoleForm(e: React.FormEvent) {
    e.preventDefault();
    const cleanName = roleForm.name.trim().replace(/\s+/g, '');
    if (!cleanName || !roleForm.displayName.trim()) return;

    if (roleModal?.mode === 'edit' && roleModal.source) {
      const targetId = roleModal.source.id;
      const updated: RbacRoleRecord = {
        ...roleModal.source,
        displayName: roleForm.displayName.trim(),
        description: roleForm.description.trim(),
        defaultScope: roleForm.defaultScope,
      };
      setRoles((prev) => prev.map((r) => (r.id === targetId ? updated : r)));
      if (selectedRole.id === targetId) setSelectedRole(updated);
      notify(`Updated role "${updated.displayName}".`);
    } else {
      if (roles.some((r) => r.name.toLowerCase() === cleanName.toLowerCase())) {
        notify(`Role key "${cleanName}" already exists.`, 'error');
        return;
      }
      const created: RbacRoleRecord = {
        id: `role-${Date.now()}`,
        name: cleanName,
        displayName: roleForm.displayName.trim(),
        description: roleForm.description.trim() || 'Custom enterprise governance role.',
        defaultScope: roleForm.defaultScope,
        isSystem: false,
        userCount: 0,
        status: 'ACTIVE',
      };
      const copiedMap: Record<string, GrantScope> =
        roleModal?.mode === 'clone' && roleModal.source
          ? { ...(scopedGrants[roleModal.source.name] ?? {}) }
          : { 'Plan.View': roleForm.defaultScope === 'ALL_ORG' ? 'GLOBAL' : roleForm.defaultScope };
      setRoles((prev) => [...prev, created]);
      setScopedGrants((prev) => ({ ...prev, [created.name]: copiedMap }));
      setSavedScopedGrants((prev) => ({ ...prev, [created.name]: copiedMap }));
      setSelectedRole(created);
      notify(
        roleModal?.mode === 'clone'
          ? `Cloned "${roleModal.source?.name}" into "${created.name}" (${Object.keys(copiedMap).length} scoped grants).`
          : `Created custom role "${created.displayName}".`
      );
    }
    setRoleModal(null);
  }

  function requestDeleteRole(role: RbacRoleRecord) {
    if (role.isSystem) {
      notify(`Built-in role "${role.name}" cannot be deleted.`, 'warning');
      return;
    }
    const grantTotal = Object.values(scopedGrants[role.name] ?? {}).filter((s) => s !== 'NONE').length;
    setConfirmDelete({
      title: `Delete Role "${role.displayName}"`,
      message: `Remove custom role "${role.name}" and revoke its ${grantTotal} permission grants?`,
      onConfirm: () => {
        setRoles((prev) => {
          const next = prev.filter((r) => r.id !== role.id);
          if (selectedRole.id === role.id && next[0]) setSelectedRole(next[0]);
          return next;
        });
        setUsers((prev) =>
          prev.map((u) => ({ ...u, roles: u.roles.filter((rn) => rn !== role.name) }))
        );
        setConfirmDelete(null);
        notify(`Deleted role "${role.displayName}".`);
      },
    });
  }

  // --- Scope-Aware Permission Matrix Controls ---
  function setRolePermScope(roleName: string, permCode: string, scope: GrantScope) {
    if (roleName === 'SystemAdmin' && permCode === 'Security.Rbac' && scope === 'NONE') {
      notify('SystemAdmin retains Security.Rbac to prevent administrative lockout.', 'warning');
      return;
    }
    setScopedGrants((prev) => {
      const roleMap = { ...(prev[roleName] ?? {}) };
      if (scope === 'NONE') {
        delete roleMap[permCode];
      } else {
        roleMap[permCode] = scope;
      }
      return { ...prev, [roleName]: roleMap };
    });
  }

  function toggleGrant(roleName: string, permCode: string) {
    const current = scopedGrants[roleName]?.[permCode] ?? 'NONE';
    if (current !== 'NONE') {
      setRolePermScope(roleName, permCode, 'NONE');
    } else {
      const roleObj = roles.find((r) => r.name === roleName);
      const defScope: GrantScope =
        roleObj?.defaultScope === 'ALL_ORG' || !roleObj ? 'GLOBAL' : roleObj.defaultScope;
      setRolePermScope(roleName, permCode, defScope);
    }
  }

  function bulkToggleRoleColumn(roleName: string) {
    const roleMap = scopedGrants[roleName] ?? {};
    const allEnabled = filteredPermissions.every((p) => roleMap[p.code] && roleMap[p.code] !== 'NONE');
    const roleObj = roles.find((r) => r.name === roleName);
    const defScope: GrantScope =
      roleObj?.defaultScope === 'ALL_ORG' || !roleObj ? 'GLOBAL' : roleObj.defaultScope;

    setScopedGrants((prev) => {
      const nextRoleMap = { ...(prev[roleName] ?? {}) };
      for (const p of filteredPermissions) {
        if (roleName === 'SystemAdmin' && p.code === 'Security.Rbac' && allEnabled) continue;
        if (allEnabled) delete nextRoleMap[p.code];
        else nextRoleMap[p.code] = defScope;
      }
      return { ...prev, [roleName]: nextRoleMap };
    });
    notify(`${allEnabled ? 'Revoked' : 'Granted'} ${filteredPermissions.length} visible permissions on ${roleName}.`, 'warning');
  }

  function applyPresetToRole() {
    const preset = ROLE_PRESETS[presetKey];
    if (!preset || !presetTargetRole) return;
    setScopedGrants((prev) => {
      const nextMap: Record<string, GrantScope> = {};
      for (const p of permissions) {
        if (presetTargetRole === 'SystemAdmin' && p.code === 'Security.Rbac') {
          nextMap[p.code] = 'GLOBAL';
        } else if (preset.codes === null || preset.codes.includes(p.code)) {
          nextMap[p.code] = preset.scope;
        }
      }
      return { ...prev, [presetTargetRole]: nextMap };
    });
    notify(`Applied "${preset.label}" template to ${presetTargetRole}. Save Matrix to finalize.`);
  }

  function saveMatrix() {
    setSavedScopedGrants(scopedGrants);
    notify(`Saved scope-tiered RBAC matrix across ${roles.length} roles and ${permissions.length} permissions.`);
  }

  function openPermModal(mode: 'create' | 'edit', item?: RbacPermissionRecord) {
    if (mode === 'edit' && item) {
      setPermForm({
        code: item.code,
        module: item.module,
        name: item.name,
        description: item.description,
        riskTier: item.riskTier,
      });
    } else {
      setPermForm({
        code: '',
        module: 'Strategy & Planning',
        name: '',
        description: '',
        riskTier: 'STANDARD',
      });
    }
    setPermModal({ mode, item });
  }

  function submitPermForm(e: React.FormEvent) {
    e.preventDefault();
    const code = permForm.code.trim();
    if (!code || !permForm.name.trim()) return;
    if (permModal?.mode === 'edit' && permModal.item) {
      setPermissions((prev) =>
        prev.map((p) =>
          p.id === permModal.item!.id
            ? { ...p, module: permForm.module, name: permForm.name.trim(), description: permForm.description.trim(), riskTier: permForm.riskTier }
            : p
        )
      );
      notify(`Updated permission "${code}".`);
    } else {
      if (permissions.some((p) => p.code.toLowerCase() === code.toLowerCase())) {
        notify(`Permission code "${code}" already exists.`, 'error');
        return;
      }
      const created: RbacPermissionRecord = {
        id: `perm-${Date.now()}`,
        code,
        module: permForm.module,
        name: permForm.name.trim(),
        description: permForm.description.trim(),
        riskTier: permForm.riskTier,
      };
      setPermissions((prev) => [...prev, created]);
      setScopedGrants((prev) => ({
        ...prev,
        SystemAdmin: { ...(prev.SystemAdmin ?? {}), [code]: 'GLOBAL' },
      }));
      notify(`Added permission "${code}" to ${permForm.module}.`);
    }
    setPermModal(null);
  }

  function requestDeletePerm(perm: RbacPermissionRecord) {
    setConfirmDelete({
      title: `Delete Permission "${perm.code}"`,
      message: `Remove "${perm.name}" from the permission catalog and revoke it from all roles?`,
      onConfirm: () => {
        setPermissions((prev) => prev.filter((p) => p.id !== perm.id));
        setScopedGrants((prev) => {
          const next: Record<string, Record<string, GrantScope>> = {};
          for (const [rn, map] of Object.entries(prev)) {
            const copy = { ...map };
            delete copy[perm.code];
            next[rn] = copy;
          }
          return next;
        });
        setConfirmDelete(null);
        notify(`Removed permission "${perm.code}".`);
      },
    });
  }

  // --- Users & Role Assignment ---
  function openUserModal(mode: 'create' | 'edit', item?: RbacUserRecord) {
    if (mode === 'edit' && item) {
      setUserForm({
        fullName: item.fullName,
        email: item.email,
        employeeCode: item.employeeCode,
        unitCode: item.unitCode,
        unitName: item.unitName,
        roles: [...item.roles],
        mfaEnabled: item.mfaEnabled,
      });
    } else {
      setUserForm({
        fullName: '',
        email: '',
        employeeCode: `EPSS-0${Math.floor(2200 + Math.random() * 700)}`,
        unitCode: 'HUB-AA',
        unitName: 'Addis Ababa Central Hub',
        roles: ['Employee'],
        mfaEnabled: true,
      });
    }
    setUserModal({ mode, item });
  }

  function submitUserForm(e: React.FormEvent) {
    e.preventDefault();
    if (!userForm.fullName.trim() || !userForm.email.trim()) return;
    if (userForm.roles.length === 0) {
      notify('Assign at least one role to the user account.', 'warning');
      return;
    }
    if (userModal?.mode === 'edit' && userModal.item) {
      const removingLastAdmin =
        userModal.item.roles.includes('SystemAdmin') &&
        !userForm.roles.includes('SystemAdmin') &&
        activeAdminCount <= 1;
      if (removingLastAdmin) {
        notify('Cannot remove SystemAdmin from the last active administrator account.', 'error');
        return;
      }
      setUsers((prev) =>
        prev.map((u) =>
          u.id === userModal.item!.id
            ? {
                ...u,
                fullName: userForm.fullName.trim(),
                unitCode: userForm.unitCode,
                unitName: userForm.unitName,
                roles: userForm.roles,
                mfaEnabled: userForm.mfaEnabled,
              }
            : u
        )
      );
      notify(`Updated roles and scope for ${userForm.fullName.trim()}.`);
    } else {
      const created: RbacUserRecord = {
        id: `usr-${Date.now()}`,
        fullName: userForm.fullName.trim(),
        email: userForm.email.trim().toLowerCase(),
        employeeCode: userForm.employeeCode.trim(),
        unitCode: userForm.unitCode,
        unitName: userForm.unitName,
        roles: userForm.roles,
        mfaEnabled: userForm.mfaEnabled,
        lastLogin: 'Provisioned (Never signed in)',
        status: 'ACTIVE',
      };
      setUsers((prev) => [created, ...prev]);
      notify(`Provisioned user "${created.fullName}" with ${created.roles.join(', ')}.`);
    }
    setUserModal(null);
  }

  function toggleUserLock(user: RbacUserRecord) {
    if (user.id === 'usr-1' && user.status === 'ACTIVE') {
      notify('Self-lockout protection blocked locking the active administrator session.', 'error');
      return;
    }
    if (user.status === 'ACTIVE' && user.roles.includes('SystemAdmin') && activeAdminCount <= 1) {
      notify('Cannot lock the last active SystemAdmin account.', 'error');
      return;
    }
    const nextStatus = user.status === 'ACTIVE' ? 'LOCKED' : 'ACTIVE';
    setUsers((prev) => prev.map((u) => (u.id === user.id ? { ...u, status: nextStatus } : u)));
    notify(`${nextStatus === 'LOCKED' ? 'Locked' : 'Unlocked'} account for ${user.fullName}.`);
  }

  // --- RLS Org Scope CRUD ---
  function openRlsModal(mode: 'create' | 'edit', item?: RlsOrgAccessRecord) {
    if (mode === 'edit' && item) {
      setRlsForm({
        userEmail: item.userEmail,
        fullName: item.fullName,
        orgUnitCode: item.orgUnitCode,
        orgPathPrefix: item.orgPathPrefix,
        accessLevel: item.accessLevel,
        includeDescendants: item.includeDescendants,
        expiresAt: item.expiresAt,
      });
    } else {
      setRlsForm({
        userEmail: users[0]?.email ?? '',
        fullName: users[0]?.fullName ?? '',
        orgUnitCode: 'HUB-BD',
        orgPathPrefix: '/EPSS-HQ/HUB-BD',
        accessLevel: 'WRITE',
        includeDescendants: true,
        expiresAt: '2026-12-31',
      });
    }
    setRlsModal({ mode, item });
  }

  function submitRlsForm(e: React.FormEvent) {
    e.preventDefault();
    const matchedUser = users.find((u) => u.email === rlsForm.userEmail);
    if (rlsModal?.mode === 'edit' && rlsModal.item) {
      setRlsEntries((prev) =>
        prev.map((r) =>
          r.id === rlsModal.item!.id
            ? {
                ...r,
                orgUnitCode: rlsForm.orgUnitCode.trim(),
                orgPathPrefix: rlsForm.orgPathPrefix.trim(),
                accessLevel: rlsForm.accessLevel,
                includeDescendants: rlsForm.includeDescendants,
                expiresAt: rlsForm.expiresAt,
              }
            : r
        )
      );
      notify(`Updated RLS org access for ${rlsModal.item.fullName}.`);
    } else {
      const created: RlsOrgAccessRecord = {
        id: `rls-${Date.now()}`,
        userId: matchedUser?.id ?? `usr-${Date.now()}`,
        userEmail: rlsForm.userEmail,
        fullName: matchedUser?.fullName ?? rlsForm.fullName,
        orgUnitCode: rlsForm.orgUnitCode.trim(),
        orgPathPrefix: rlsForm.orgPathPrefix.trim(),
        accessLevel: rlsForm.accessLevel,
        includeDescendants: rlsForm.includeDescendants,
        expiresAt: rlsForm.expiresAt,
        status: 'ACTIVE',
      };
      setRlsEntries((prev) => [created, ...prev]);
      notify(`Granted ${created.accessLevel} RLS scope on ${created.orgPathPrefix}.`);
    }
    setRlsModal(null);
  }

  // --- Field Security Matrix Cycle + Rules CRUD ---
  function cycleFieldCell(entityFieldKey: string, roleName: string) {
    const current: FieldAccessMode = fieldMatrix[entityFieldKey]?.[roleName] ?? 'DEFAULT';
    const nextMode = FIELD_MODES[(FIELD_MODES.indexOf(current) + 1) % FIELD_MODES.length];
    setFieldMatrix((prev) => ({
      ...prev,
      [entityFieldKey]: {
        ...(prev[entityFieldKey] ?? {}),
        [roleName]: nextMode,
      },
    }));
    notify(`${entityFieldKey} · ${roleName} -> ${nextMode}`);
  }

  function openFpModal(mode: 'create' | 'edit', item?: FieldAccessPolicyRecord) {
    if (mode === 'edit' && item) {
      setFpForm({
        entityName: item.entityName,
        fieldName: item.fieldName,
        protectionMode: item.protectionMode,
        exemptRoles: item.exemptRoles,
        complianceTag: item.complianceTag,
        status: item.status,
      });
    } else {
      setFpForm({
        entityName: 'Employee',
        fieldName: '',
        protectionMode: 'MASKED',
        exemptRoles: 'SystemAdmin,HrOfficer',
        complianceTag: 'PII_STRICT',
        status: 'ENABLED',
      });
    }
    setFpModal({ mode, item });
  }

  function submitFpForm(e: React.FormEvent) {
    e.preventDefault();
    if (!fpForm.fieldName.trim()) return;
    const key = `${fpForm.entityName.trim()}.${fpForm.fieldName.trim()}`;
    if (fpModal?.mode === 'edit' && fpModal.item) {
      setFieldPolicies((prev) =>
        prev.map((f) => (f.id === fpModal.item!.id ? { ...f, ...fpForm, fieldName: fpForm.fieldName.trim() } : f))
      );
      notify(`Updated field policy on ${key}.`);
    } else {
      const created: FieldAccessPolicyRecord = {
        id: `fp-${Date.now()}`,
        ...fpForm,
        fieldName: fpForm.fieldName.trim(),
      };
      setFieldPolicies((prev) => [created, ...prev]);
      setFieldMatrix((prev) => {
        if (prev[key]) return prev;
        const row: Record<string, FieldAccessMode> = {};
        const exempt = fpForm.exemptRoles.split(',').map((s) => s.trim());
        for (const r of roles) {
          row[r.name] = exempt.includes(r.name) ? 'WRITE' : (fpForm.protectionMode === 'READ_ONLY' ? 'READ' : fpForm.protectionMode);
        }
        return { ...prev, [key]: row };
      });
      notify(`Created field masking policy on ${key}.`);
    }
    setFpModal(null);
  }

  function openAlertModal(mode: 'create' | 'edit', item?: GovernanceAlertRuleRecord) {
    if (mode === 'edit' && item) {
      setAlertForm({
        code: item.code,
        name: item.name,
        metric: item.metric,
        condition: item.condition,
        channel: item.channel,
        severity: item.severity,
        status: item.status,
      });
    } else {
      setAlertForm({
        code: `ALR-GOV-${String(alertRules.length + 1).padStart(2, '0')}`,
        name: '',
        metric: 'RlsOverrideAttempt',
        condition: 'Denied >= 3 in 15m',
        channel: 'SIEM_WEBHOOK',
        severity: 'HIGH',
        status: 'ENABLED',
      });
    }
    setAlertModal({ mode, item });
  }

  function submitAlertForm(e: React.FormEvent) {
    e.preventDefault();
    if (!alertForm.name.trim()) return;
    if (alertModal?.mode === 'edit' && alertModal.item) {
      setAlertRules((prev) =>
        prev.map((a) => (a.id === alertModal.item!.id ? { ...a, ...alertForm, name: alertForm.name.trim() } : a))
      );
      notify(`Updated governance alert "${alertForm.name}".`);
    } else {
      const created: GovernanceAlertRuleRecord = {
        id: `alr-${Date.now()}`,
        ...alertForm,
        name: alertForm.name.trim(),
      };
      setAlertRules((prev) => [created, ...prev]);
      notify(`Added governance alert rule "${created.code}".`);
    }
    setAlertModal(null);
  }

  const selectedGrantsMap = scopedGrants[selectedRole?.name ?? ''] ?? {};
  const selectedGrantedPerms = permissions.filter(
    (p) => selectedGrantsMap[p.code] && selectedGrantsMap[p.code] !== 'NONE'
  );
  const selectedMembers = users.filter((u) => u.roles.includes(selectedRole?.name ?? ''));

  const fieldModeColorCls: Record<FieldAccessMode, string> = {
    WRITE: 'border-emerald-300 dark:border-emerald-800 bg-emerald-50/70 dark:bg-emerald-950/30 text-emerald-700 dark:text-emerald-400',
    READ: 'border-blue-300 dark:border-blue-800 bg-blue-50/70 dark:bg-blue-950/30 text-blue-700 dark:text-blue-400',
    MASKED: 'border-amber-300 dark:border-amber-800 bg-amber-50/70 dark:bg-amber-950/30 text-amber-700 dark:text-amber-400',
    HIDDEN: 'border-red-300 dark:border-red-800 bg-red-50/70 dark:bg-red-950/30 text-red-700 dark:text-red-400',
    DEFAULT: 'border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-800/40 text-slate-500 dark:text-slate-400',
  };

  return (
    <div>
      <ModuleHeader
        title="Roles, Permissions & Access Control Matrices"
        subtitle="Enterprise RBAC workbench: scope-tiered permission matrix, Separation of Duties conflict matrix, effective access simulator, role comparison diff, RLS scoping, and field security matrix."
        actions={
          <>
            {dirtyCount > 0 && (
              <PrimaryButton onClick={saveMatrix}>
                <Save className="w-3.5 h-3.5" />
                <span>Save Matrix ({dirtyCount})</span>
              </PrimaryButton>
            )}
            <SecondaryButton onClick={() => openRoleModal('create')}>
              <Plus className="w-3.5 h-3.5" />
              <span>New Custom Role</span>
            </SecondaryButton>
          </>
        }
      />

      <KpiMetricStrip
        items={[
          { label: 'Configured Roles', value: roles.length, note: `${roles.filter((r) => !r.isSystem).length} custom · ${roles.filter((r) => r.isSystem).length} built-in`, tone: 'emerald' },
          { label: 'Scoped Matrix Grants', value: totalGrantCount, note: `Across ${permissions.length} granular capabilities`, tone: 'teal' },
          { label: 'SoD Policy Conflicts', value: sodConflicts.length, note: sodConflicts.length ? `${sodConflicts.filter((s) => s.severity === 'CRITICAL').length} critical toxic pairs` : 'Clean segregation posture', tone: sodConflicts.length ? 'amber' : 'emerald' },
          { label: 'RLS & Field Guards', value: rlsEntries.length + fieldPolicies.length, note: `${rlsEntries.length} org scopes · ${fieldPolicies.length} field masks`, tone: 'emerald' },
        ]}
      />

      <ToastBanner message={toast?.msg ?? null} tone={toast?.tone ?? 'success'} onDismiss={() => setToast(null)} />

      <TabBar
        activeId={activeTab}
        onChange={(id) => setActiveTab(id as typeof activeTab)}
        tabs={[
          { id: 'roles', label: 'Roles & Diff Matrix', count: roles.length, icon: <Shield className="w-3.5 h-3.5" /> },
          { id: 'matrix', label: 'Scope Permission Matrix', count: dirtyCount > 0 ? `${dirtyCount}*` : permissions.length, icon: <CheckSquare className="w-3.5 h-3.5" /> },
          { id: 'sod', label: 'SoD & Access Simulator', count: sodConflicts.length, icon: <ShieldAlert className="w-3.5 h-3.5" /> },
          { id: 'users', label: 'Users & Assignments', count: users.length, icon: <Users className="w-3.5 h-3.5" /> },
          { id: 'rls', label: 'Org Scope & RLS', count: rlsEntries.length, icon: <FolderTree className="w-3.5 h-3.5" /> },
          { id: 'security', label: 'Field Matrix & Alerts', count: Object.keys(fieldMatrix).length + alertRules.length, icon: <EyeOff className="w-3.5 h-3.5" /> },
        ]}
      />

      {/* TAB 1: ROLES DIRECTORY & COMPARISON DIFF */}
      {activeTab === 'roles' && (
        <div className="space-y-4">
          <div className="grid grid-cols-1 xl:grid-cols-12 gap-4">
            <Panel
              title="Enterprise Role Definitions"
              subtitle="Select any role row to inspect scoped capabilities and assigned accounts"
              action={<CrudToolbar createLabel="New Role" onCreate={() => openRoleModal('create')} />}
              className="xl:col-span-8"
            >
              <DataTable
                rows={roles}
                exportFilename="EPMS_RBAC_Roles"
                onRowClick={(r) => setSelectedRole(r)}
                columns={[
                  {
                    key: 'name',
                    label: 'Role Key',
                    render: (r) => (
                      <span className="font-mono text-xs font-semibold text-slate-900 dark:text-slate-100">
                        {r.name}
                      </span>
                    ),
                  },
                  { key: 'displayName', label: 'Display Name' },
                  { key: 'defaultScope', label: 'Default Scope' },
                  {
                    key: 'isSystem',
                    label: 'Grants',
                    align: 'right',
                    render: (r) => (
                      <span className="font-mono font-semibold tabular-nums">
                        {Object.values(scopedGrants[r.name] ?? {}).filter((s) => s !== 'NONE').length}
                      </span>
                    ),
                  },
                  { key: 'userCount', label: 'Users', align: 'right' },
                  { key: 'status', label: 'Status', render: (r) => <StatusText status={r.status} /> },
                  {
                    key: 'id',
                    label: 'Actions',
                    render: (r) => (
                      <RowActions
                        onEdit={() => openRoleModal('edit', r)}
                        onDelete={() => requestDeleteRole(r)}
                        deleteDisabled={r.isSystem}
                        extra={
                          <button
                            type="button"
                            onClick={() => openRoleModal('clone', r)}
                            title="Clone Role"
                            className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 text-slate-700 dark:text-slate-200 hover:border-[#16a34a] cursor-pointer whitespace-nowrap"
                          >
                            <CopyPlus className="w-3 h-3" />
                            <span>Clone</span>
                          </button>
                        }
                      />
                    ),
                  },
                ]}
              />
            </Panel>

            <Panel
              title={selectedRole ? selectedRole.displayName : 'Role Inspector'}
              subtitle={selectedRole ? `${selectedRole.name} · Default Scope: ${selectedRole.defaultScope}` : ''}
              action={
                selectedRole && (
                  <SecondaryButton onClick={() => setActiveTab('matrix')}>Open in Matrix →</SecondaryButton>
                )
              }
              className="xl:col-span-4 space-y-4"
            >
              {selectedRole && (
                <>
                  <p className="text-xs text-slate-600 dark:text-slate-300 leading-relaxed">
                    {selectedRole.description}
                  </p>

                  <div className="grid grid-cols-2 gap-2.5">
                    <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800">
                      <div className="text-[11px] text-slate-500">Scoped Grants</div>
                      <div className="text-lg font-bold font-mono text-emerald-700 dark:text-emerald-400 tabular-nums mt-0.5">
                        {selectedGrantedPerms.length} / {permissions.length}
                      </div>
                    </div>
                    <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800">
                      <div className="text-[11px] text-slate-500">Governance Tier</div>
                      <div className="text-sm font-semibold text-slate-800 dark:text-slate-100 mt-1">
                        {selectedRole.isSystem ? 'System Protected' : 'Custom Role'}
                      </div>
                    </div>
                  </div>

                  <div>
                    <h4 className="text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-2">
                      Granted Capabilities &amp; Scope ({selectedGrantedPerms.length})
                    </h4>
                    <div className="max-h-48 overflow-y-auto epms-scroll space-y-1 pr-1">
                      {selectedGrantedPerms.map((p) => (
                        <div
                          key={p.id}
                          className="flex items-center justify-between gap-2 px-2.5 py-1.5 rounded bg-emerald-50/50 dark:bg-emerald-950/20 border border-emerald-200/70 dark:border-emerald-900/50 text-xs"
                        >
                          <div className="min-w-0">
                            <div className="font-medium text-slate-800 dark:text-slate-100 truncate">{p.name}</div>
                            <div className="font-mono text-[10px] text-slate-500">{p.code}</div>
                          </div>
                          <span className="font-mono text-[10px] font-semibold text-emerald-700 dark:text-emerald-400 shrink-0">
                            {selectedGrantsMap[p.code]}
                          </span>
                        </div>
                      ))}
                    </div>
                  </div>

                  <div>
                    <h4 className="text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-2">
                      Sample Assigned Accounts ({selectedMembers.length})
                    </h4>
                    <div className="space-y-1.5 text-xs">
                      {selectedMembers.length === 0 ? (
                        <p className="text-slate-400">No sample accounts assigned to this role yet.</p>
                      ) : (
                        selectedMembers.map((m) => (
                          <div key={m.id} className="flex items-center justify-between gap-2 py-1 border-b border-slate-100 dark:border-slate-800 last:border-none">
                            <div>
                              <div className="font-semibold text-slate-800 dark:text-slate-100">{m.fullName}</div>
                              <div className="text-[11px] text-slate-500">{m.email}</div>
                            </div>
                            <StatusText status={m.status} />
                          </div>
                        ))
                      )}
                    </div>
                  </div>
                </>
              )}
            </Panel>
          </div>

          <Panel
            title="Side-by-Side Role Comparison Diff Matrix"
            subtitle="Contrast granted capabilities and organizational scope tiers across any two roles"
            action={
              <div className="flex flex-wrap items-center gap-2 text-xs">
                <GitCompare className="w-3.5 h-3.5 text-[#16a34a]" />
                <select
                  value={compareRoleA}
                  onChange={(e) => setCompareRoleA(e.target.value)}
                  className="px-2.5 py-1 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
                >
                  {roles.map((r) => <option key={r.id} value={r.name}>Role A: {r.name}</option>)}
                </select>
                <span className="text-slate-400">vs</span>
                <select
                  value={compareRoleB}
                  onChange={(e) => setCompareRoleB(e.target.value)}
                  className="px-2.5 py-1 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
                >
                  {roles.map((r) => <option key={r.id} value={r.name}>Role B: {r.name}</option>)}
                </select>
              </div>
            }
          >
            <div className="grid grid-cols-1 md:grid-cols-3 gap-3 text-xs">
              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800 max-h-64 overflow-y-auto epms-scroll">
                <div className="text-[11px] font-bold uppercase tracking-wider text-blue-700 dark:text-blue-400 mb-2">
                  Only in {compareRoleA} ({roleDiff.onlyA.length})
                </div>
                {roleDiff.onlyA.length === 0 ? (
                  <p className="text-slate-400">No exclusive capabilities.</p>
                ) : (
                  <div className="space-y-1.5">
                    {roleDiff.onlyA.map((item) => (
                      <div key={item.perm.id} className="flex items-center justify-between gap-2 py-1 border-b border-slate-200/60 dark:border-slate-800 last:border-none">
                        <span className="font-medium truncate">{item.perm.name}</span>
                        <span className="font-mono text-[10px] text-blue-700 dark:text-blue-400 shrink-0">{item.scope}</span>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800 max-h-64 overflow-y-auto epms-scroll">
                <div className="text-[11px] font-bold uppercase tracking-wider text-emerald-700 dark:text-emerald-400 mb-2">
                  Shared Capabilities ({roleDiff.both.length})
                </div>
                {roleDiff.both.length === 0 ? (
                  <p className="text-slate-400">No shared capabilities.</p>
                ) : (
                  <div className="space-y-1.5">
                    {roleDiff.both.map((item) => (
                      <div key={item.perm.id} className="flex items-center justify-between gap-2 py-1 border-b border-slate-200/60 dark:border-slate-800 last:border-none">
                        <span className="font-medium truncate">{item.perm.name}</span>
                        <span className="font-mono text-[10px] text-emerald-700 dark:text-emerald-400 shrink-0">
                          {item.scopeA === item.scopeB ? item.scopeA : `${item.scopeA} / ${item.scopeB}`}
                        </span>
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800 max-h-64 overflow-y-auto epms-scroll">
                <div className="text-[11px] font-bold uppercase tracking-wider text-slate-600 dark:text-slate-300 mb-2">
                  Only in {compareRoleB} ({roleDiff.onlyB.length})
                </div>
                {roleDiff.onlyB.length === 0 ? (
                  <p className="text-slate-400">No exclusive capabilities.</p>
                ) : (
                  <div className="space-y-1.5">
                    {roleDiff.onlyB.map((item) => (
                      <div key={item.perm.id} className="flex items-center justify-between gap-2 py-1 border-b border-slate-200/60 dark:border-slate-800 last:border-none">
                        <span className="font-medium truncate">{item.perm.name}</span>
                        <span className="font-mono text-[10px] text-slate-600 dark:text-slate-400 shrink-0">{item.scope}</span>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </div>
          </Panel>
        </div>
      )}

      {/* TAB 2: SCOPE-AWARE PERMISSION MATRIX */}
      {activeTab === 'matrix' && (
        <Panel
          title="Scope-Aware Role × Permission Matrix"
          subtitle="Toggle privileges and configure granular org-scope tiers (GLOBAL, DIRECTORATE, BRANCH, TEAM, SELF) per cell."
          action={
            <CrudToolbar
              createLabel="Add Permission"
              onCreate={() => openPermModal('create')}
              extraActions={
                <PrimaryButton onClick={saveMatrix} disabled={dirtyCount === 0}>
                  <Save className="w-3.5 h-3.5" />
                  <span>{dirtyCount > 0 ? `Save ${dirtyCount} Changes` : 'Matrix Saved'}</span>
                </PrimaryButton>
              }
            />
          }
        >
          <div className="flex flex-wrap items-center justify-between gap-3 mb-4">
            <div className="flex flex-wrap items-center gap-2">
              <input
                type="search"
                value={matrixSearch}
                onChange={(e) => setMatrixSearch(e.target.value)}
                placeholder="Search permission code or name…"
                className="w-56 px-3 py-1.5 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
              />
              <select
                value={matrixModuleFilter}
                onChange={(e) => setMatrixModuleFilter(e.target.value)}
                className="px-3 py-1.5 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
              >
                <option value="ALL">All Modules ({permissions.length})</option>
                {MODULES.map((m) => (
                  <option key={m} value={m}>
                    {m}
                  </option>
                ))}
              </select>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <select
                value={presetTargetRole}
                onChange={(e) => setPresetTargetRole(e.target.value)}
                className="px-2.5 py-1.5 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
              >
                {roles.map((r) => <option key={r.id} value={r.name}>Target: {r.name}</option>)}
              </select>
              <select
                value={presetKey}
                onChange={(e) => setPresetKey(e.target.value)}
                className="px-2.5 py-1.5 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
              >
                {Object.entries(ROLE_PRESETS).map(([k, v]) => (
                  <option key={k} value={k}>Template: {v.label}</option>
                ))}
              </select>
              <SecondaryButton onClick={applyPresetToRole}>Apply Preset</SecondaryButton>
            </div>
          </div>

          <div className="overflow-x-auto border border-slate-200 dark:border-slate-800 rounded-lg">
            <table className="w-full border-collapse text-xs">
              <thead>
                <tr className="bg-slate-50 dark:bg-[#0e151e] border-b border-slate-200 dark:border-slate-800">
                  <th className="px-3 py-2.5 text-left text-[11px] font-semibold uppercase tracking-wider text-slate-500 min-w-[260px]">
                    Permission &amp; Risk Tier
                  </th>
                  {roles.map((r) => {
                    const count = Object.values(scopedGrants[r.name] ?? {}).filter((s) => s !== 'NONE').length;
                    return (
                      <th
                        key={r.id}
                        className="px-2 py-2 text-center text-[11px] font-semibold text-slate-700 dark:text-slate-200 whitespace-nowrap"
                      >
                        <div>{r.name}</div>
                        <div className="text-[10px] font-normal text-slate-400 tabular-nums">{count} active</div>
                        <button
                          type="button"
                          onClick={() => bulkToggleRoleColumn(r.name)}
                          className="mt-1 px-1.5 py-0.5 text-[10px] font-medium rounded border border-slate-200 dark:border-slate-700 text-slate-500 hover:border-[#16a34a] hover:text-[#16a34a] cursor-pointer whitespace-nowrap"
                        >
                          Toggle Col
                        </button>
                      </th>
                    );
                  })}
                  <th className="px-3 py-2.5 text-right text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                    Catalog
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {groupedPermissions.map((grp) => (
                  <React.Fragment key={grp.module}>
                    <tr className="bg-emerald-50/50 dark:bg-emerald-950/20">
                      <td
                        colSpan={roles.length + 2}
                        className="px-3 py-2 text-[11px] font-bold uppercase tracking-wider text-emerald-800 dark:text-emerald-300"
                      >
                        {grp.module} ({grp.items.length})
                      </td>
                    </tr>
                    {grp.items.map((perm) => (
                      <tr key={perm.id} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/30">
                        <td className="px-3 py-2.5">
                          <div className="flex items-center gap-2">
                            <span className="font-semibold text-slate-800 dark:text-slate-100">{perm.name}</span>
                            {perm.riskTier === 'CRITICAL' && (
                              <span className="text-[10px] font-semibold text-red-700 dark:text-red-400">
                                · CRITICAL
                              </span>
                            )}
                          </div>
                          <div className="text-[11px] text-slate-500 font-mono">{perm.code}</div>
                        </td>
                        {roles.map((r) => {
                          const scope = scopedGrants[r.name]?.[perm.code] ?? 'NONE';
                          const savedScope = savedScopedGrants[r.name]?.[perm.code] ?? 'NONE';
                          const checked = scope !== 'NONE';
                          const changed = scope !== savedScope;
                          return (
                            <td
                              key={`${perm.id}-${r.id}`}
                              className={`px-2 py-2 text-center align-middle ${
                                changed ? 'bg-amber-50/80 dark:bg-amber-950/30' : ''
                              }`}
                            >
                              <div className="flex flex-col items-center gap-1">
                                <input
                                  type="checkbox"
                                  checked={checked}
                                  onChange={() => toggleGrant(r.name, perm.code)}
                                  aria-label={`${r.name} ${perm.code}`}
                                  className="w-4 h-4 accent-[#16a34a] rounded cursor-pointer"
                                />
                                {checked && (
                                  <select
                                    value={scope}
                                    onChange={(e) => setRolePermScope(r.name, perm.code, e.target.value as GrantScope)}
                                    aria-label={`${r.name} ${perm.code} scope`}
                                    className="px-1 py-0.5 text-[10px] font-mono font-semibold bg-emerald-50/70 dark:bg-emerald-950/40 text-emerald-800 dark:text-emerald-300 border border-emerald-200 dark:border-emerald-800 rounded cursor-pointer"
                                  >
                                    {SCOPE_TIERS.map((s) => (
                                      <option key={s} value={s}>{s}</option>
                                    ))}
                                  </select>
                                )}
                              </div>
                            </td>
                          );
                        })}
                        <td className="px-3 py-2 text-right">
                          <RowActions
                            onEdit={() => openPermModal('edit', perm)}
                            onDelete={() => requestDeletePerm(perm)}
                          />
                        </td>
                      </tr>
                    ))}
                  </React.Fragment>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
      )}

      {/* TAB 3: SEPARATION OF DUTIES (SoD) & EFFECTIVE ACCESS SIMULATOR */}
      {activeTab === 'sod' && (
        <div className="space-y-4">
          <Panel
            title="Separation of Duties (SoD) Toxic-Pair Conflict Matrix"
            subtitle="Automated policy scan detecting conflicting privileges on individual roles and multi-role user combinations (SystemAdmin excluded by emergency governance)."
            action={
              <span className={`inline-flex items-center gap-1.5 text-xs font-semibold ${sodConflicts.length ? 'text-amber-700 dark:text-amber-400' : 'text-emerald-700 dark:text-emerald-400'}`}>
                <AlertTriangle className="w-3.5 h-3.5" />
                <span>{sodConflicts.length} active conflict(s)</span>
              </span>
            }
          >
            <DataTable
              rows={sodConflicts}
              exportFilename="EPMS_SoD_Conflicts"
              columns={[
                { key: 'ruleCode', label: 'Rule', width: '90px' },
                { key: 'targetType', label: 'Target Type', width: '125px' },
                { key: 'targetLabel', label: 'Role / Account' },
                { key: 'ruleName', label: 'Conflict Policy' },
                {
                  key: 'pair',
                  label: 'Toxic Combination',
                  render: (s) => <span className="font-mono text-[11px] font-semibold">{s.pair}</span>,
                },
                { key: 'severity', label: 'Severity', render: (s) => <StatusText status={s.severity} /> },
                {
                  key: 'id',
                  label: 'Remediation',
                  render: (s) =>
                    s.targetType === 'Role' ? (
                      <button
                        type="button"
                        onClick={() => {
                          setRolePermScope(s.targetKey, s.permB, 'NONE');
                          notify(`Staged revocation of ${s.permB} from ${s.targetKey}. Save Matrix to persist.`, 'warning');
                        }}
                        className="px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 text-red-700 dark:text-red-400 hover:border-red-500 cursor-pointer whitespace-nowrap"
                      >
                        Revoke {s.permB}
                      </button>
                    ) : (
                      <span className="text-[11px] text-slate-400">Split user roles</span>
                    ),
                },
              ]}
            />
          </Panel>

          <Panel
            title='Effective Access & RLS Simulator ("Who Has Access?")'
            subtitle="Resolve cumulative permission grants, effective scope tier, and Row-Level Security unit visibility for any user × org unit pair."
            action={
              <div className="flex flex-wrap items-center gap-2 text-xs">
                <SearchCheck className="w-3.5 h-3.5 text-[#16a34a]" />
                <select
                  value={simUserId}
                  onChange={(e) => setSimUserId(e.target.value)}
                  className="px-2.5 py-1 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
                >
                  {users.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.fullName} ({u.roles.join(', ')})
                    </option>
                  ))}
                </select>
                <select
                  value={simUnitCode}
                  onChange={(e) => setSimUnitCode(e.target.value)}
                  className="px-2.5 py-1 text-xs bg-slate-50 dark:bg-[#0d141c] border border-slate-200 dark:border-slate-700 rounded-lg"
                >
                  {ORG_UNITS.map((ou) => (
                    <option key={ou.id} value={ou.code}>
                      {ou.code} — {ou.name}
                    </option>
                  ))}
                </select>
              </div>
            }
          >
            <div className="grid grid-cols-1 md:grid-cols-3 gap-3 mb-4">
              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800">
                <div className="text-[11px] text-slate-500">Effective Capabilities</div>
                <div className="text-lg font-bold font-mono text-emerald-700 dark:text-emerald-400 tabular-nums mt-0.5">
                  {simResult.allowedCount} / {permissions.length}
                </div>
                <div className="text-[11px] text-slate-500 mt-1">Roles: {simResult.user?.roles.join(', ') || 'None'}</div>
              </div>
              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800">
                <div className="text-[11px] text-slate-500">Target Org Unit RLS Gate</div>
                <div className="mt-1">
                  <StatusText status={simResult.unitMatch ? 'GRANTED' : 'BLOCKED'} />
                </div>
                <div className="text-[11px] text-slate-500 mt-1">
                  Unit: {simResult.unit?.code} · {simResult.userRls.length} explicit RLS rule(s)
                </div>
              </div>
              <div className="p-3 rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800">
                <div className="text-[11px] text-slate-500">Account Posture</div>
                <div className="mt-1">
                  <StatusText status={simResult.user?.status ?? 'ACTIVE'} />
                </div>
                <div className="text-[11px] text-slate-500 mt-1">
                  MFA: {simResult.user?.mfaEnabled ? 'Enforced' : 'Not Enrolled'} · Home: {simResult.user?.unitCode}
                </div>
              </div>
            </div>

            <DataTable
              rows={simResult.effectiveRows}
              exportFilename={`Effective_Access_${simResult.user?.employeeCode ?? 'User'}`}
              columns={[
                { key: 'module', label: 'Module' },
                {
                  key: 'code',
                  label: 'Capability Code',
                  render: (r) => <span className="font-mono text-xs">{r.code}</span>,
                },
                { key: 'name', label: 'Capability' },
                { key: 'decision', label: 'Decision', render: (r) => <StatusText status={r.decision} /> },
                { key: 'viaRole', label: 'Granting Role' },
                {
                  key: 'scopeTier',
                  label: 'Effective Scope',
                  render: (r) => <span className="font-mono text-xs font-semibold">{r.scopeTier}</span>,
                },
              ]}
            />
          </Panel>
        </div>
      )}

      {/* TAB 4: USERS & ROLE ASSIGNMENT */}
      {activeTab === 'users' && (
        <Panel
          title="Enterprise User Directory & Role Assignment"
          subtitle="Assign multiple RBAC roles, verify MFA posture, and enforce anti-self-lockout safeguards."
          action={
            <PrimaryButton onClick={() => openUserModal('create')}>
              <UserPlus className="w-3.5 h-3.5" />
              <span>Provision User</span>
            </PrimaryButton>
          }
        >
          <DataTable
            rows={users}
            exportFilename="EPMS_RBAC_Users"
            searchPlaceholder="Search users by name, email, unit, or role…"
            columns={[
              { key: 'employeeCode', label: 'Emp Code', width: '100px' },
              {
                key: 'fullName',
                label: 'User Account',
                render: (u) => (
                  <div>
                    <div className="font-semibold text-slate-900 dark:text-slate-100">{u.fullName}</div>
                    <div className="text-[11px] text-slate-500">{u.email}</div>
                  </div>
                ),
              },
              { key: 'unitName', label: 'Primary Unit' },
              {
                key: 'roles',
                label: 'Assigned Roles',
                render: (u) => (
                  <span className="font-mono text-[11px] font-semibold text-emerald-700 dark:text-emerald-400">
                    {u.roles.join(', ') || 'None'}
                  </span>
                ),
              },
              {
                key: 'mfaEnabled',
                label: 'MFA',
                render: (u) => <StatusText status={u.mfaEnabled ? 'ENABLED' : 'PENDING'} />,
              },
              { key: 'status', label: 'Account', render: (u) => <StatusText status={u.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (u) => (
                  <RowActions
                    onEdit={() => openUserModal('edit', u)}
                    editLabel="Roles & Scope"
                    extra={
                      <button
                        type="button"
                        onClick={() => toggleUserLock(u)}
                        className="inline-flex items-center gap-1 px-2 py-1 text-[11px] font-medium rounded border border-slate-200 dark:border-slate-700 hover:border-amber-500 cursor-pointer whitespace-nowrap"
                      >
                        {u.status === 'ACTIVE' ? <Lock className="w-3 h-3" /> : <Unlock className="w-3 h-3" />}
                        <span>{u.status === 'ACTIVE' ? 'Lock' : 'Unlock'}</span>
                      </button>
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
      )}

      {/* TAB 5: ORG SCOPE & RLS */}
      {activeTab === 'rls' && (
        <Panel
          title="Row-Level Security (RLS) Organizational Unit Access"
          subtitle="Restrict query visibility and approval authority to explicit organizational hierarchy prefixes."
          action={<CrudToolbar createLabel="Grant Org Access" onCreate={() => openRlsModal('create')} />}
        >
          <DataTable
            rows={rlsEntries}
            exportFilename="EPMS_RLS_Org_Access"
            columns={[
              { key: 'fullName', label: 'User' },
              { key: 'userEmail', label: 'Email' },
              { key: 'orgUnitCode', label: 'Unit Code' },
              {
                key: 'orgPathPrefix',
                label: 'Hierarchy Prefix',
                render: (r) => <span className="font-mono text-xs">{r.orgPathPrefix}</span>,
              },
              { key: 'accessLevel', label: 'Level' },
              {
                key: 'includeDescendants',
                label: 'Sub-Units',
                render: (r) => (r.includeDescendants ? 'Cascade Down' : 'Exact Unit Only'),
              },
              { key: 'expiresAt', label: 'Expires' },
              { key: 'status', label: 'State', render: (r) => <StatusText status={r.status} /> },
              {
                key: 'id',
                label: 'Actions',
                render: (r) => (
                  <RowActions
                    onEdit={() => openRlsModal('edit', r)}
                    onDelete={() =>
                      setConfirmDelete({
                        title: 'Revoke RLS Scope',
                        message: `Revoke ${r.accessLevel} access on ${r.orgPathPrefix} for ${r.fullName}?`,
                        onConfirm: () => {
                          setRlsEntries((prev) => prev.filter((x) => x.id !== r.id));
                          setConfirmDelete(null);
                          notify(`Revoked RLS org scope for ${r.fullName}.`);
                        },
                      })
                    }
                  />
                ),
              },
            ]}
          />
        </Panel>
      )}

      {/* TAB 6: FIELD SECURITY MATRIX & ALERT RULES */}
      {activeTab === 'security' && (
        <div className="space-y-4">
          <Panel
            title="Interactive Entity.Field × Role Protection Matrix"
            subtitle="Click any matrix cell to cycle field protection level: READ → WRITE → MASKED → HIDDEN → DEFAULT."
          >
            <div className="overflow-x-auto border border-slate-200 dark:border-slate-800 rounded-lg">
              <table className="w-full border-collapse text-xs">
                <thead>
                  <tr className="bg-slate-50 dark:bg-[#0e151e] border-b border-slate-200 dark:border-slate-800">
                    <th className="px-3 py-2.5 text-left text-[11px] font-semibold uppercase tracking-wider text-slate-500 min-w-[240px]">
                      Entity.Field
                    </th>
                    {roles.map((r) => (
                      <th key={r.id} className="px-2 py-2.5 text-center text-[11px] font-semibold text-slate-700 dark:text-slate-200 whitespace-nowrap">
                        {r.name}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                  {Object.keys(fieldMatrix).map((key) => {
                    const [entity, field] = key.split('.');
                    return (
                      <tr key={key} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/30">
                        <td className="px-3 py-2.5">
                          <span className="font-semibold text-slate-900 dark:text-slate-100">{entity}.</span>
                          <span className="font-mono font-semibold text-emerald-700 dark:text-emerald-400">{field}</span>
                        </td>
                        {roles.map((r) => {
                          const mode: FieldAccessMode = fieldMatrix[key]?.[r.name] ?? 'DEFAULT';
                          return (
                            <td key={`${key}-${r.id}`} className="px-2 py-2 text-center">
                              <button
                                type="button"
                                onClick={() => cycleFieldCell(key, r.name)}
                                className={`px-2 py-1 text-[10px] font-mono font-bold rounded border cursor-pointer whitespace-nowrap min-w-[66px] ${fieldModeColorCls[mode]}`}
                              >
                                {mode}
                              </button>
                            </td>
                          );
                        })}
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </Panel>

          <Panel
            title="Field-Level Security & PII Masking Policies"
            subtitle="Protect sensitive compensation, national ID, and confidential HR notes by role exemption."
            action={<CrudToolbar createLabel="New Field Policy" onCreate={() => openFpModal('create')} />}
          >
            <DataTable
              rows={fieldPolicies}
              exportFilename="EPMS_Field_Security_Policies"
              columns={[
                { key: 'entityName', label: 'Entity' },
                {
                  key: 'fieldName',
                  label: 'Protected Field',
                  render: (f) => <span className="font-mono text-xs font-semibold">{f.fieldName}</span>,
                },
                { key: 'protectionMode', label: 'Protection', render: (f) => <StatusText status={f.protectionMode} /> },
                { key: 'exemptRoles', label: 'Exempt Roles' },
                { key: 'complianceTag', label: 'Compliance Tag' },
                { key: 'status', label: 'Status', render: (f) => <StatusText status={f.status} /> },
                {
                  key: 'id',
                  label: 'Actions',
                  render: (f) => (
                    <RowActions
                      onEdit={() => openFpModal('edit', f)}
                      onDelete={() =>
                        setConfirmDelete({
                          title: 'Delete Field Security Policy',
                          message: `Remove protection policy on ${f.entityName}.${f.fieldName}?`,
                          onConfirm: () => {
                            setFieldPolicies((prev) => prev.filter((x) => x.id !== f.id));
                            setConfirmDelete(null);
                            notify(`Deleted field policy on ${f.entityName}.${f.fieldName}.`);
                          },
                        })
                      }
                    />
                  ),
                },
              ]}
            />
          </Panel>

          <Panel
            title="Security & Governance Alert Rules"
            subtitle="Automated notifications and SIEM webhooks for privilege changes and SLA breaches."
            action={
              <PrimaryButton onClick={() => openAlertModal('create')}>
                <BellRing className="w-3.5 h-3.5" />
                <span>New Alert Rule</span>
              </PrimaryButton>
            }
          >
            <DataTable
              rows={alertRules}
              exportFilename="EPMS_Governance_Alert_Rules"
              columns={[
                { key: 'code', label: 'Code', width: '110px' },
                { key: 'name', label: 'Rule Name' },
                { key: 'metric', label: 'Trigger Signal' },
                { key: 'condition', label: 'Condition' },
                { key: 'channel', label: 'Channel' },
                { key: 'severity', label: 'Severity', render: (a) => <StatusText status={a.severity} /> },
                { key: 'status', label: 'State', render: (a) => <StatusText status={a.status} /> },
                {
                  key: 'id',
                  label: 'Actions',
                  render: (a) => (
                    <RowActions
                      onEdit={() => openAlertModal('edit', a)}
                      onDelete={() =>
                        setConfirmDelete({
                          title: 'Delete Alert Rule',
                          message: `Delete alert rule "${a.name}" (${a.code})?`,
                          onConfirm: () => {
                            setAlertRules((prev) => prev.filter((x) => x.id !== a.id));
                            setConfirmDelete(null);
                            notify(`Deleted alert rule ${a.code}.`);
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
      )}

      {/* ROLE MODAL */}
      <ModalDialog
        open={!!roleModal}
        title={
          roleModal?.mode === 'edit'
            ? `Edit Role — ${roleModal.source?.name}`
            : roleModal?.mode === 'clone'
            ? `Clone Role — ${roleModal.source?.name}`
            : 'Create Custom RBAC Role'
        }
        onClose={() => setRoleModal(null)}
      >
        <form onSubmit={submitRoleForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Role Key (PascalCase)" required>
              <input
                className={INPUT_CLS}
                value={roleForm.name}
                disabled={roleModal?.mode === 'edit'}
                onChange={(e) => setRoleForm((f) => ({ ...f, name: e.target.value }))}
                placeholder="e.g. RegionalAuditor"
                required
              />
            </FormField>
            <FormField label="Display Name" required>
              <input
                className={INPUT_CLS}
                value={roleForm.displayName}
                onChange={(e) => setRoleForm((f) => ({ ...f, displayName: e.target.value }))}
                placeholder="e.g. Regional Quality Auditor"
                required
              />
            </FormField>
          </div>
          <FormField label="Default Organizational Visibility Scope">
            <select
              className={INPUT_CLS}
              value={roleForm.defaultScope}
              onChange={(e) => setRoleForm((f) => ({ ...f, defaultScope: e.target.value as RbacRoleRecord['defaultScope'] }))}
            >
              <option value="ALL_ORG">ALL_ORG — Enterprise-wide</option>
              <option value="DIRECTORATE">DIRECTORATE — HQ Directorate Tree</option>
              <option value="BRANCH">BRANCH — Assigned Regional Hub</option>
              <option value="TEAM">TEAM — Direct Reports Only</option>
              <option value="SELF">SELF — Personal Scorecard Only</option>
            </select>
          </FormField>
          <FormField label="Description">
            <textarea
              rows={3}
              className={INPUT_CLS}
              value={roleForm.description}
              onChange={(e) => setRoleForm((f) => ({ ...f, description: e.target.value }))}
            />
          </FormField>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setRoleModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">
              <ShieldCheck className="w-3.5 h-3.5" />
              <span>{roleModal?.mode === 'edit' ? 'Save Role' : 'Create Role'}</span>
            </PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      {/* PERMISSION MODAL */}
      <ModalDialog
        open={!!permModal}
        title={permModal?.mode === 'edit' ? `Edit Permission — ${permModal.item?.code}` : 'Add Permission to Catalog'}
        onClose={() => setPermModal(null)}
      >
        <form onSubmit={submitPermForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Permission Code" required>
              <input
                className={INPUT_CLS}
                value={permForm.code}
                disabled={permModal?.mode === 'edit'}
                onChange={(e) => setPermForm((f) => ({ ...f, code: e.target.value }))}
                placeholder="e.g. Budget.Approve"
                required
              />
            </FormField>
            <FormField label="Module" required>
              <select
                className={INPUT_CLS}
                value={permForm.module}
                onChange={(e) => setPermForm((f) => ({ ...f, module: e.target.value as RbacPermissionRecord['module'] }))}
              >
                {MODULES.map((m) => (
                  <option key={m} value={m}>{m}</option>
                ))}
              </select>
            </FormField>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Display Name" required>
              <input
                className={INPUT_CLS}
                value={permForm.name}
                onChange={(e) => setPermForm((f) => ({ ...f, name: e.target.value }))}
                required
              />
            </FormField>
            <FormField label="Risk Tier">
              <select
                className={INPUT_CLS}
                value={permForm.riskTier}
                onChange={(e) => setPermForm((f) => ({ ...f, riskTier: e.target.value as RbacPermissionRecord['riskTier'] }))}
              >
                <option value="STANDARD">STANDARD</option>
                <option value="ELEVATED">ELEVATED</option>
                <option value="CRITICAL">CRITICAL</option>
              </select>
            </FormField>
          </div>
          <FormField label="Description">
            <textarea
              rows={2}
              className={INPUT_CLS}
              value={permForm.description}
              onChange={(e) => setPermForm((f) => ({ ...f, description: e.target.value }))}
            />
          </FormField>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setPermModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">
              <KeyRound className="w-3.5 h-3.5" />
              <span>Save Permission</span>
            </PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      {/* USER ROLE ASSIGNMENT MODAL */}
      <ModalDialog
        open={!!userModal}
        title={userModal?.mode === 'edit' ? `Assign Roles — ${userModal.item?.fullName}` : 'Provision Enterprise User'}
        onClose={() => setUserModal(null)}
      >
        <form onSubmit={submitUserForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Full Name" required>
              <input
                className={INPUT_CLS}
                value={userForm.fullName}
                onChange={(e) => setUserForm((f) => ({ ...f, fullName: e.target.value }))}
                required
              />
            </FormField>
            <FormField label="Corporate Email" required>
              <input
                type="email"
                className={INPUT_CLS}
                value={userForm.email}
                disabled={userModal?.mode === 'edit'}
                onChange={(e) => setUserForm((f) => ({ ...f, email: e.target.value }))}
                required
              />
            </FormField>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Unit Code">
              <input
                className={INPUT_CLS}
                value={userForm.unitCode}
                onChange={(e) => setUserForm((f) => ({ ...f, unitCode: e.target.value }))}
              />
            </FormField>
            <FormField label="Unit Name">
              <input
                className={INPUT_CLS}
                value={userForm.unitName}
                onChange={(e) => setUserForm((f) => ({ ...f, unitName: e.target.value }))}
              />
            </FormField>
          </div>
          <div>
            <div className="text-xs font-semibold text-slate-700 dark:text-slate-200 mb-2">
              Assigned Roles
            </div>
            <div className="grid grid-cols-2 sm:grid-cols-3 gap-2">
              {roles.map((r) => {
                const checked = userForm.roles.includes(r.name);
                return (
                  <label
                    key={r.id}
                    className={`flex items-center gap-2 px-2.5 py-2 rounded-lg border text-xs cursor-pointer ${
                      checked
                        ? 'border-[#16a34a] bg-emerald-50/70 dark:bg-emerald-950/30 font-semibold'
                        : 'border-slate-200 dark:border-slate-700'
                    }`}
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() =>
                        setUserForm((f) => ({
                          ...f,
                          roles: checked ? f.roles.filter((x) => x !== r.name) : [...f.roles, r.name],
                        }))
                      }
                      className="accent-[#16a34a]"
                    />
                    <span className="truncate">{r.name}</span>
                  </label>
                );
              })}
            </div>
          </div>
          <label className="flex items-center gap-2 text-xs text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              checked={userForm.mfaEnabled}
              onChange={(e) => setUserForm((f) => ({ ...f, mfaEnabled: e.target.checked }))}
              className="accent-[#16a34a]"
            />
            <span>Enforce Hardware / Authenticator MFA</span>
          </label>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setUserModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">Save User Assignment</PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      {/* RLS ORG ACCESS MODAL */}
      <ModalDialog
        open={!!rlsModal}
        title={rlsModal?.mode === 'edit' ? 'Edit Row-Level Security Scope' : 'Grant Row-Level Security Org Scope'}
        onClose={() => setRlsModal(null)}
      >
        <form onSubmit={submitRlsForm} className="space-y-4">
          <FormField label="User Account" required>
            <select
              className={INPUT_CLS}
              value={rlsForm.userEmail}
              disabled={rlsModal?.mode === 'edit'}
              onChange={(e) => {
                const u = users.find((x) => x.email === e.target.value);
                setRlsForm((f) => ({ ...f, userEmail: e.target.value, fullName: u?.fullName ?? '' }));
              }}
            >
              {users.map((u) => (
                <option key={u.id} value={u.email}>
                  {u.fullName} ({u.email})
                </option>
              ))}
            </select>
          </FormField>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Target Org Unit Code" required>
              <input
                className={INPUT_CLS}
                value={rlsForm.orgUnitCode}
                onChange={(e) => setRlsForm((f) => ({ ...f, orgUnitCode: e.target.value }))}
                required
              />
            </FormField>
            <FormField label="Org Path Prefix" required>
              <input
                className={INPUT_CLS}
                value={rlsForm.orgPathPrefix}
                onChange={(e) => setRlsForm((f) => ({ ...f, orgPathPrefix: e.target.value }))}
                required
              />
            </FormField>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Access Level">
              <select
                className={INPUT_CLS}
                value={rlsForm.accessLevel}
                onChange={(e) => setRlsForm((f) => ({ ...f, accessLevel: e.target.value as RlsOrgAccessRecord['accessLevel'] }))}
              >
                <option value="READ">READ</option>
                <option value="WRITE">WRITE</option>
                <option value="APPROVE">APPROVE</option>
              </select>
            </FormField>
            <FormField label="Expires On">
              <input
                type="date"
                className={INPUT_CLS}
                value={rlsForm.expiresAt}
                onChange={(e) => setRlsForm((f) => ({ ...f, expiresAt: e.target.value }))}
              />
            </FormField>
          </div>
          <label className="flex items-center gap-2 text-xs text-slate-700 dark:text-slate-200">
            <input
              type="checkbox"
              checked={rlsForm.includeDescendants}
              onChange={(e) => setRlsForm((f) => ({ ...f, includeDescendants: e.target.checked }))}
              className="accent-[#16a34a]"
            />
            <span>Cascade access to child hubs &amp; subordinate units</span>
          </label>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setRlsModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">Save RLS Rule</PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      {/* FIELD POLICY MODAL */}
      <ModalDialog
        open={!!fpModal}
        title={fpModal?.mode === 'edit' ? 'Edit Field Security Policy' : 'Create Field Security Policy'}
        onClose={() => setFpModal(null)}
      >
        <form onSubmit={submitFpForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Entity" required>
              <input
                className={INPUT_CLS}
                value={fpForm.entityName}
                onChange={(e) => setFpForm((f) => ({ ...f, entityName: e.target.value }))}
                required
              />
            </FormField>
            <FormField label="Field Name" required>
              <input
                className={INPUT_CLS}
                value={fpForm.fieldName}
                onChange={(e) => setFpForm((f) => ({ ...f, fieldName: e.target.value }))}
                placeholder="e.g. BaseSalaryEtb"
                required
              />
            </FormField>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Protection Mode">
              <select
                className={INPUT_CLS}
                value={fpForm.protectionMode}
                onChange={(e) => setFpForm((f) => ({ ...f, protectionMode: e.target.value as FieldAccessPolicyRecord['protectionMode'] }))}
              >
                <option value="HIDDEN">HIDDEN</option>
                <option value="MASKED">MASKED</option>
                <option value="READ_ONLY">READ_ONLY</option>
              </select>
            </FormField>
            <FormField label="Compliance Tag">
              <input
                className={INPUT_CLS}
                value={fpForm.complianceTag}
                onChange={(e) => setFpForm((f) => ({ ...f, complianceTag: e.target.value }))}
              />
            </FormField>
          </div>
          <FormField label="Exempt Roles (comma-separated)">
            <input
              className={INPUT_CLS}
              value={fpForm.exemptRoles}
              onChange={(e) => setFpForm((f) => ({ ...f, exemptRoles: e.target.value }))}
            />
          </FormField>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setFpModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">Save Field Policy</PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      {/* ALERT RULE MODAL */}
      <ModalDialog
        open={!!alertModal}
        title={alertModal?.mode === 'edit' ? 'Edit Governance Alert Rule' : 'Create Governance Alert Rule'}
        onClose={() => setAlertModal(null)}
      >
        <form onSubmit={submitAlertForm} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Rule Code" required>
              <input
                className={INPUT_CLS}
                value={alertForm.code}
                onChange={(e) => setAlertForm((f) => ({ ...f, code: e.target.value }))}
                required
              />
            </FormField>
            <FormField label="Severity">
              <select
                className={INPUT_CLS}
                value={alertForm.severity}
                onChange={(e) => setAlertForm((f) => ({ ...f, severity: e.target.value as GovernanceAlertRuleRecord['severity'] }))}
              >
                <option value="MODERATE">MODERATE</option>
                <option value="HIGH">HIGH</option>
                <option value="CRITICAL">CRITICAL</option>
              </select>
            </FormField>
          </div>
          <FormField label="Rule Name" required>
            <input
              className={INPUT_CLS}
              value={alertForm.name}
              onChange={(e) => setAlertForm((f) => ({ ...f, name: e.target.value }))}
              required
            />
          </FormField>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <FormField label="Trigger Signal">
              <input
                className={INPUT_CLS}
                value={alertForm.metric}
                onChange={(e) => setAlertForm((f) => ({ ...f, metric: e.target.value }))}
              />
            </FormField>
            <FormField label="Condition">
              <input
                className={INPUT_CLS}
                value={alertForm.condition}
                onChange={(e) => setAlertForm((f) => ({ ...f, condition: e.target.value }))}
              />
            </FormField>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <SecondaryButton onClick={() => setAlertModal(null)}>Cancel</SecondaryButton>
            <PrimaryButton type="submit">Save Alert Rule</PrimaryButton>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={!!confirmDelete}
        title={confirmDelete?.title ?? ''}
        message={confirmDelete?.message ?? ''}
        onCancel={() => setConfirmDelete(null)}
        onConfirm={() => confirmDelete?.onConfirm()}
      />
    </div>
  );
}
