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
import { SavedDraftsView } from './views/SavedDraftsView';
import { GlobalFilterProvider } from './context/GlobalFilterContext';
import type { CanonicalPerspectiveCode } from './utils/perspectiveValidation';

interface DrillContext {
  perspective?: CanonicalPerspectiveCode;
  unitName?: string;
}

function resolveView(
  activeViewId: string,
  onNavigate: (id: string) => void,
  role: UserRole,
  onPushNotifications: (items: EpmsNotification[]) => void,
  drillContext: DrillContext | null,
  onDrillToPerspective: (perspective: CanonicalPerspectiveCode) => void,
  onDrillToUnit: (unitName: string) => void,
  onBackToExecutive: () => void
) {
  if (activeViewId === 'dashboard-executive') {
    return (
      <ExecutiveDashboard
        onNavigate={onNavigate}
        onPushNotifications={onPushNotifications}
        onDrillToPerspective={onDrillToPerspective}
        onDrillToUnit={onDrillToUnit}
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
  if (activeViewId === 'cascading-drafts') {
    return (
      <SavedDraftsView
        role={role}
        onPushNotifications={onPushNotifications}
      />
    );
  }
  if (
    activeViewId.startsWith('planning-') ||
    activeViewId.startsWith('cascading-') ||
    activeViewId === 'growth-strategy-map'
  ) {
    return (
      <StrategyPlanningView
        viewId={activeViewId}
        role={role}
        initialPerspective={drillContext?.perspective}
        initialUnitName={drillContext?.unitName}
        onBackToExecutive={drillContext ? onBackToExecutive : undefined}
        onNavigate={onNavigate}
      />
    );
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
  const [drillContext, setDrillContext] = useState<DrillContext | null>(null);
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

  function handleSelectView(id: string) {
    if (id !== 'planning-perspectives') {
      setDrillContext(null);
    }
    setActiveViewId(id);
  }

  function handleDrillToPerspective(perspective: CanonicalPerspectiveCode) {
    setDrillContext({ perspective });
    setActiveViewId('planning-perspectives');
  }

  function handleDrillToUnit(unitName: string) {
    setDrillContext({ perspective: 'FINANCIAL', unitName });
    setActiveViewId('planning-perspectives');
  }

  function handleBackToExecutive() {
    setDrillContext(null);
    setActiveViewId('dashboard-executive');
  }

  return (
    <GlobalFilterProvider>
      <AppShell
        activeViewId={activeViewId}
        onSelectView={handleSelectView}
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
        {resolveView(
          activeViewId,
          handleSelectView,
          role,
          handlePushNotifications,
          drillContext,
          handleDrillToPerspective,
          handleDrillToUnit,
          handleBackToExecutive
        )}
      </AppShell>
    </GlobalFilterProvider>
  );
}
