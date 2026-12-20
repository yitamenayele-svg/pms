/**
 * @license
 * SPDX-License-Identifier: Apache-2.0
 */
import { useEffect, useState } from 'react';
import { INITIAL_NOTIFICATIONS } from './data/epmsData';
import type { EpmsNotification, LocaleCode, UserRole } from './types/epms';
import { AppShell } from './components/shell/AppShell';
import { ExecutiveDashboard } from './views/ExecutiveDashboard';
import { RoleDashboardsView } from './views/RoleDashboardsView';
import { StrategyPlanningView } from './views/StrategyPlanningView';
import { PlanDesignerView } from './views/PlanDesignerView';
import { ExecutionScoringView } from './views/ExecutionScoringView';
import { RolesPermissionsView } from './views/RolesPermissionsView';
import { TalentGovernanceAdminView } from './views/TalentGovernanceAdminView';

function resolveView(
  activeViewId: string,
  onNavigate: (id: string) => void,
  role: UserRole,
  onPushNotifications: (items: EpmsNotification[]) => void
) {
  if (activeViewId === 'dashboard-executive') {
    return (
      <ExecutiveDashboard
        onNavigate={onNavigate}
        onPushNotifications={onPushNotifications}
      />
    );
  }
  if (activeViewId.startsWith('dashboard-')) {
    return <RoleDashboardsView viewId={activeViewId} onNavigate={onNavigate} />;
  }
  if (activeViewId === 'planning-designer') {
    return <PlanDesignerView role={role} />;
  }
  if (activeViewId === 'admin-roles') {
    return <RolesPermissionsView />;
  }
  if (
    activeViewId.startsWith('planning-') ||
    activeViewId.startsWith('cascading-') ||
    activeViewId === 'growth-strategy-map'
  ) {
    return <StrategyPlanningView viewId={activeViewId} role={role} />;
  }
  if (
    activeViewId.startsWith('execution-') ||
    activeViewId.startsWith('scoring-') ||
    activeViewId === 'growth-initiatives' ||
    activeViewId === 'growth-action-plans' ||
    activeViewId === 'growth-delivery'
  ) {
    return <ExecutionScoringView viewId={activeViewId} />;
  }
  return <TalentGovernanceAdminView viewId={activeViewId} />;
}

export default function App() {
  const [activeViewId, setActiveViewId] = useState<string>('dashboard-executive');
  const [role, setRole] = useState<UserRole>('DirectorGeneral');
  const [locale, setLocale] = useState<LocaleCode>('en');
  const [darkMode, setDarkMode] = useState<boolean>(() => {
    try {
      return localStorage.getItem('epms.theme') === 'dark';
    } catch {
      return false;
    }
  });
  const [notifications, setNotifications] = useState<EpmsNotification[]>(INITIAL_NOTIFICATIONS);

  useEffect(() => {
    const root = document.documentElement;
    if (darkMode) {
      root.classList.add('dark');
      localStorage.setItem('epms.theme', 'dark');
    } else {
      root.classList.remove('dark');
      localStorage.setItem('epms.theme', 'light');
    }
  }, [darkMode]);

  function handleMarkRead(id: string) {
    setNotifications((prev) =>
      prev.map((n) => (n.id === id ? { ...n, unread: false } : n))
    );
  }

  function handleMarkAllRead() {
    setNotifications((prev) => prev.map((n) => ({ ...n, unread: false })));
  }

  function handlePushNotifications(incoming: EpmsNotification[]) {
    if (!incoming.length) return;
    setNotifications((prev) => {
      const seen = new Set(prev.map((p) => p.id));
      const fresh = incoming.filter((item) => !seen.has(item.id));
      return fresh.length ? [...fresh, ...prev] : prev;
    });
  }

  return (
    <AppShell
      activeViewId={activeViewId}
      onSelectView={setActiveViewId}
      role={role}
      onChangeRole={setRole}
      locale={locale}
      onChangeLocale={setLocale}
      darkMode={darkMode}
      onToggleDarkMode={() => setDarkMode((d) => !d)}
      notifications={notifications}
      onMarkNotificationRead={handleMarkRead}
      onMarkAllRead={handleMarkAllRead}
    >
      {resolveView(activeViewId, setActiveViewId, role, handlePushNotifications)}
    </AppShell>
  );
}
