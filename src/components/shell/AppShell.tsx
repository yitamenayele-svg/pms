import React, { useEffect, useMemo, useRef, useState } from 'react';
import {
  Bell,
  Check,
  ChevronDown,
  ChevronRight,
  ChevronUp,
  Globe,
  KeyRound,
  LogOut,
  Moon,
  PanelLeft,
  Search,
  ShieldCheck,
  Sun,
  UserCircle2,
  X,
} from 'lucide-react';
import {
  ALL_NAV_ITEMS,
  NAV_GROUPS,
  getLocalizedGroupLabel,
  getLocalizedItemLabel,
  getNavGroupById,
  getNavItemById,
  isRoleAllowed,
} from '../../config/navigation';
import {
  SCORECARD_SNAPSHOTS,
  STRATEGIC_RISKS,
  USER_PROFILE,
} from '../../data/epmsData';
import type {
  EpmsNotification,
  LocaleCode,
  NavGroupId,
  UserRole,
} from '../../types/epms';
import { LucideIcon } from '../ui/LucideIcon';
import { ModalDialog, StatusText } from '../ui/WorkspacePrimitives';
import { GlobalFilterBar } from './GlobalFilterBar';

interface SearchResult {
  id: string;
  kind: 'View' | 'Risk' | 'Snapshot';
  title: string;
  meta: string;
  targetViewId: string;
}

const ROLE_LABELS: Record<UserRole, string> = {
  DirectorGeneral: 'Executive / Director General',
  PlanningDirector: 'Planning Directorate',
  BranchManager: 'Branch Hub Manager',
  Manager: 'Department Manager',
  Auditor: 'Internal Auditor',
  HrOfficer: 'HR & Talent Officer',
  SystemAdmin: 'System Administrator',
};

const SIDEBAR_SECTIONS: { id: string; title: string; groups: NavGroupId[] }[] = [
  { id: 'overview', title: 'Overview', groups: ['dashboards'] },
  { id: 'strategy', title: 'Strategy & Alignment', groups: ['strategy', 'cascading', 'portfolio'] },
  { id: 'performance', title: 'Execution & Scoring', groups: ['execution', 'scoring'] },
  { id: 'people', title: 'Talent & Governance', groups: ['people', 'governance'] },
  { id: 'org', title: 'Organisation & System', groups: ['org', 'workflow', 'admin'] },
];

export function AppShell({
  activeViewId,
  onSelectView,
  role,
  onChangeRole,
  locale,
  onChangeLocale,
  darkMode,
  onToggleDarkMode,
  notifications,
  onMarkNotificationRead,
  onMarkAllRead,
  children,
}: {
  activeViewId: string;
  onSelectView: (viewId: string) => void;
  role: UserRole;
  onChangeRole: (role: UserRole) => void;
  locale: LocaleCode;
  onChangeLocale: (locale: LocaleCode) => void;
  darkMode: boolean;
  onToggleDarkMode: () => void;
  notifications: EpmsNotification[];
  onMarkNotificationRead: (id: string) => void;
  onMarkAllRead: () => void;
  children: React.ReactNode;
}) {
  const activeItem = getNavItemById(activeViewId);
  const activeGroup = getNavGroupById(activeItem.groupId);

  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [menuSearch, setMenuSearch] = useState('');
  const [openGroups, setOpenGroups] = useState<Record<NavGroupId, boolean>>({
    dashboards: true,
    strategy: false,
    cascading: false,
    portfolio: false,
    execution: false,
    scoring: false,
    people: false,
    governance: false,
    org: false,
    workflow: false,
    admin: false,
  });

  const [searchOpen, setSearchOpen] = useState(false);
  const [searchQuery, setSearchQuery] = useState('');
  const [searchCursor, setSearchCursor] = useState(0);
  const searchInputRef = useRef<HTMLInputElement>(null);
  const searchWrapRef = useRef<HTMLDivElement>(null);

  const [langOpen, setLangOpen] = useState(false);
  const langWrapRef = useRef<HTMLDivElement>(null);

  const [notifOpen, setNotifOpen] = useState(false);
  const [notifFilterUnread, setNotifFilterUnread] = useState(false);
  const notifWrapRef = useRef<HTMLDivElement>(null);

  const [profileOpen, setProfileOpen] = useState(false);
  const [accountModalOpen, setAccountModalOpen] = useState(false);
  const [mfaEnabled, setMfaEnabled] = useState(true);
  const profileWrapRef = useRef<HTMLDivElement>(null);

  // Ensure active navigation group expands whenever active view changes
  useEffect(() => {
    setOpenGroups((prev) => ({
      ...prev,
      [activeItem.groupId]: true,
    }));
  }, [activeItem.groupId]);

  // Ctrl+K / Cmd+K global shortcut & outside-click dismissal
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setSearchOpen(true);
        setTimeout(() => {
          searchInputRef.current?.focus();
          searchInputRef.current?.select();
        }, 20);
      }
      if (e.key === 'Escape') {
        setSearchOpen(false);
        setLangOpen(false);
        setNotifOpen(false);
        setProfileOpen(false);
      }
    };
    const onMouseDown = (e: MouseEvent) => {
      const target = e.target as Node;
      if (searchWrapRef.current && !searchWrapRef.current.contains(target)) {
        setSearchOpen(false);
      }
      if (langWrapRef.current && !langWrapRef.current.contains(target)) {
        setLangOpen(false);
      }
      if (notifWrapRef.current && !notifWrapRef.current.contains(target)) {
        setNotifOpen(false);
      }
      if (profileWrapRef.current && !profileWrapRef.current.contains(target)) {
        setProfileOpen(false);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    window.addEventListener('mousedown', onMouseDown);
    return () => {
      window.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('mousedown', onMouseDown);
    };
  }, []);

  const visibleGroups = useMemo(() => {
    const q = menuSearch.trim().toLowerCase();
    return NAV_GROUPS.filter((g) => isRoleAllowed(g.allowedRoles, role))
      .map((g) => {
        const groupLabel = getLocalizedGroupLabel(g, locale).toLowerCase();
        const roleItems = g.items.filter((i) => isRoleAllowed(i.allowedRoles, role));
        const filteredItems =
          !q || groupLabel.includes(q)
            ? roleItems
            : roleItems.filter(
                (i) =>
                  getLocalizedItemLabel(i, locale).toLowerCase().includes(q) ||
                  i.label.toLowerCase().includes(q)
              );
        return { ...g, items: filteredItems };
      })
      .filter((g) => g.items.length > 0);
  }, [role, menuSearch, locale]);

  const searchResults = useMemo<SearchResult[]>(() => {
    const q = searchQuery.trim().toLowerCase();
    if (q.length < 2) return [];
    const results: SearchResult[] = [];

    for (const item of ALL_NAV_ITEMS) {
      if (!isRoleAllowed(item.allowedRoles, role)) continue;
      if (
        item.label.toLowerCase().includes(q) ||
        item.path.toLowerCase().includes(q) ||
        item.summary.toLowerCase().includes(q)
      ) {
        results.push({
          id: `v-${item.id}`,
          kind: 'View',
          title: item.label,
          meta: item.path,
          targetViewId: item.id,
        });
      }
    }

    for (const risk of STRATEGIC_RISKS) {
      if (
        risk.code.toLowerCase().includes(q) ||
        risk.title.toLowerCase().includes(q) ||
        risk.ownerUnit.toLowerCase().includes(q)
      ) {
        results.push({
          id: `r-${risk.id}`,
          kind: 'Risk',
          title: `${risk.code} — ${risk.title}`,
          meta: `${risk.ownerUnit} · Exposure ${risk.exposureScore}`,
          targetViewId: 'governance-risks',
        });
      }
    }

    for (const snap of SCORECARD_SNAPSHOTS) {
      if (
        snap.subjectName.toLowerCase().includes(q) ||
        snap.subjectCode.toLowerCase().includes(q)
      ) {
        results.push({
          id: `s-${snap.id}`,
          kind: 'Snapshot',
          title: `${snap.subjectCode} — ${snap.subjectName}`,
          meta: `${snap.periodLabel} · ${snap.finalScore.toFixed(1)}%`,
          targetViewId: 'scoring-snapshots',
        });
      }
    }

    return results.slice(0, 9);
  }, [searchQuery, role]);

  useEffect(() => {
    setSearchCursor(0);
  }, [searchResults.length]);

  const unreadCount = useMemo(
    () => notifications.filter((n) => n.unread).length,
    [notifications]
  );

  const visibleNotifications = useMemo(
    () => (notifFilterUnread ? notifications.filter((n) => n.unread) : notifications),
    [notifications, notifFilterUnread]
  );

  function handleSelectNav(viewId: string) {
    onSelectView(viewId);
    setMobileMenuOpen(false);
    setSearchOpen(false);
    setSearchQuery('');
  }

  function toggleGroup(groupId: NavGroupId) {
    setOpenGroups((prev) => ({
      ...prev,
      [groupId]: !prev[groupId],
    }));
  }

  const localeLabel = locale === 'am' ? 'ET አማርኛ' : 'EN English';

  return (
    <div
      className="min-h-screen flex bg-[#f8fafc] dark:bg-[#0b1117] text-slate-900 dark:text-slate-100 transition-colors"
    >
      {/* Mobile Sidebar Backdrop */}
      {mobileMenuOpen && (
        <div
          className="fixed inset-0 z-40 bg-slate-950/50 backdrop-blur-[1px] lg:hidden"
          onClick={() => setMobileMenuOpen(false)}
          aria-hidden="true"
        />
      )}

      {/* Clean White Minimal SaaS Sidebar */}
      <aside
        aria-label="Primary Navigation"
        className={`fixed lg:sticky top-0 left-0 z-50 h-screen flex flex-col bg-white dark:bg-[#131b24] text-slate-700 dark:text-slate-200 border-r border-[#eaeef2] dark:border-[#22303e] transition-all duration-200 shrink-0 ${
          mobileMenuOpen ? 'translate-x-0' : '-translate-x-full lg:translate-x-0'
        } ${sidebarCollapsed ? 'lg:w-[68px]' : 'w-[252px]'}`}
      >
        {/* Clean Brand Wordmark */}
        <div className="h-14 px-5 border-b border-[#eaeef2] dark:border-[#22303e] flex items-center justify-between gap-2 shrink-0">
          <button
            type="button"
            onClick={() => handleSelectNav('dashboard-executive')}
            className={`flex items-center gap-0.5 text-[21px] font-extrabold tracking-tight font-display cursor-pointer whitespace-nowrap ${
              sidebarCollapsed ? 'lg:hidden' : ''
            }`}
          >
            <span className="text-[#16a34a] dark:text-emerald-400">EPMS</span>
            <span className="text-slate-900 dark:text-white">BSC</span>
          </button>

          {sidebarCollapsed && (
            <button
              type="button"
              onClick={() => handleSelectNav('dashboard-executive')}
              className="hidden lg:flex w-full justify-center text-xs font-extrabold tracking-tight font-display cursor-pointer"
              title="EPMS BSC"
            >
              <span className="text-[#16a34a] dark:text-emerald-400">EP</span>
              <span className="text-slate-900 dark:text-white">MS</span>
            </button>
          )}

          <button
            type="button"
            onClick={() => setMobileMenuOpen(false)}
            className="lg:hidden p-1.5 rounded-lg text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer"
            aria-label="Close navigation drawer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Sidebar Menu Search */}
        {!sidebarCollapsed && (
          <div className="px-3.5 pt-3.5 pb-2 shrink-0">
            <div className="relative">
              <Search
                className="w-3.5 h-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
                aria-hidden="true"
              />
              <input
                type="search"
                value={menuSearch}
                onChange={(e) => setMenuSearch(e.target.value)}
                placeholder="Search menu..."
                aria-label="Filter navigation menu"
                className="w-full pl-8 pr-3 py-1.5 text-[12.5px] bg-[#f8fafc] dark:bg-[#0d141c] border border-[#e5e9ef] dark:border-[#243240] rounded-lg text-slate-800 dark:text-slate-100 placeholder:text-slate-400 focus:outline-none focus:border-[#16a34a] dark:focus:border-emerald-400"
              />
            </div>
          </div>
        )}

        {/* Categorized Navigation Tree */}
        <nav className="flex-1 overflow-y-auto px-3 py-2 space-y-4 epms-scroll">
          {visibleGroups.length === 0 ? (
            <div className="px-2 py-6 text-center text-xs text-slate-400">
              No menu items match &ldquo;{menuSearch}&rdquo;.
            </div>
          ) : (
            SIDEBAR_SECTIONS.map((section) => {
              const sectionGroups = visibleGroups.filter((g) => section.groups.includes(g.id));
              if (!sectionGroups.length) return null;

              return (
                <div key={section.id} className="space-y-1">
                  {!sidebarCollapsed && (
                    <div className="px-2.5 pb-0.5 text-[11.5px] font-medium text-slate-400 dark:text-slate-500">
                      {section.title}
                    </div>
                  )}

                  {sectionGroups.map((group) => {
                    const isSearching = menuSearch.trim().length > 0;
                    const isOpen = isSearching || !!openGroups[group.id];
                    const groupContainsActive = group.items.some((i) => i.id === activeViewId);

                    return (
                      <div key={group.id} className="space-y-0.5">
                        <button
                          type="button"
                          onClick={() => {
                            if (sidebarCollapsed) {
                              setSidebarCollapsed(false);
                              setOpenGroups((prev) => ({ ...prev, [group.id]: true }));
                            } else {
                              toggleGroup(group.id);
                            }
                          }}
                          aria-expanded={isOpen}
                          title={getLocalizedGroupLabel(group, locale)}
                          className={`w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-[13px] transition-colors cursor-pointer ${
                            groupContainsActive
                              ? 'bg-[#ecfdf5] dark:bg-emerald-950/40 text-[#15803d] dark:text-emerald-300 font-semibold'
                              : 'text-slate-700 dark:text-slate-300 hover:bg-slate-50 dark:hover:bg-slate-800/60 font-medium'
                          } ${sidebarCollapsed ? 'lg:justify-center lg:px-2' : ''}`}
                        >
                          <span className="flex items-center gap-2.5 min-w-0">
                            <LucideIcon
                              name={group.iconName}
                              className={`w-4 h-4 shrink-0 ${
                                groupContainsActive
                                  ? 'text-[#16a34a] dark:text-emerald-400'
                                  : 'text-slate-500 dark:text-slate-400'
                              }`}
                            />
                            <span className={`truncate ${sidebarCollapsed ? 'lg:hidden' : ''}`}>
                              {getLocalizedGroupLabel(group, locale)}
                            </span>
                          </span>
                          {!sidebarCollapsed &&
                            (isOpen ? (
                              <ChevronUp className="w-3.5 h-3.5 shrink-0 opacity-70" aria-hidden="true" />
                            ) : (
                              <ChevronDown className="w-3.5 h-3.5 shrink-0 opacity-50" aria-hidden="true" />
                            ))}
                        </button>

                        {(isOpen || sidebarCollapsed) && (
                          <div
                            className={`space-y-0.5 ${
                              sidebarCollapsed ? 'hidden lg:block' : 'pl-8 pr-1 py-0.5'
                            }`}
                          >
                            {group.items.map((item) => {
                              const active = item.id === activeViewId;
                              if (
                                sidebarCollapsed &&
                                !active &&
                                group.id !== activeItem.groupId
                              ) {
                                return null;
                              }
                              return (
                                <button
                                  key={item.id}
                                  type="button"
                                  onClick={() => handleSelectNav(item.id)}
                                  title={getLocalizedItemLabel(item, locale)}
                                  className={`w-full flex items-center gap-2 py-1.5 px-2 rounded-md text-[12.5px] transition-colors cursor-pointer text-left ${
                                    active
                                      ? 'text-[#16a34a] dark:text-emerald-400 font-semibold'
                                      : 'text-slate-600 dark:text-slate-400 hover:text-slate-900 dark:hover:text-slate-100 font-normal'
                                  } ${sidebarCollapsed ? 'lg:justify-center lg:px-2' : ''}`}
                                >
                                  {sidebarCollapsed && (
                                    <LucideIcon name={item.iconName} className="w-3.5 h-3.5 shrink-0" />
                                  )}
                                  <span
                                    className={`truncate ${sidebarCollapsed ? 'lg:hidden' : ''}`}
                                  >
                                    {getLocalizedItemLabel(item, locale)}
                                  </span>
                                </button>
                              );
                            })}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              );
            })
          )}
        </nav>
      </aside>

      {/* Main Column */}
      <div className="flex-1 min-w-0 flex flex-col">
        {/* Clean Minimal Sticky Topbar */}
        <header className="sticky top-0 z-30 h-14 bg-white dark:bg-[#131b24] border-b border-[#eaeef2] dark:border-[#22303e] px-4 sm:px-6 flex items-center gap-3 shrink-0">
          <button
            type="button"
            onClick={() => {
              if (window.innerWidth < 1024) {
                setMobileMenuOpen((v) => !v);
              } else {
                setSidebarCollapsed((v) => !v);
              }
            }}
            aria-label="Toggle navigation"
            className="p-1.5 rounded-lg text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer shrink-0"
          >
            <PanelLeft className="w-4 h-4" />
          </button>

          {/* Clean Breadcrumbs matching reference style */}
          <nav
            aria-label="Breadcrumb"
            className="flex items-center gap-1.5 text-[12.5px] text-slate-500 dark:text-slate-400 min-w-0 truncate"
          >
            <button
              type="button"
              onClick={() => handleSelectNav('dashboard-executive')}
              className="hover:text-[#16a34a] dark:hover:text-emerald-400 font-medium cursor-pointer whitespace-nowrap shrink-0"
            >
              {activeGroup ? getLocalizedGroupLabel(activeGroup, locale) : 'Dashboard'}
            </button>
            <ChevronRight className="w-3.5 h-3.5 text-slate-400 shrink-0" aria-hidden="true" />
            <span className="font-medium text-slate-800 dark:text-slate-100 truncate">
              {getLocalizedItemLabel(activeItem, locale)}
            </span>
          </nav>

          <div className="flex-1" />

          {/* Quick Command Search (Ctrl+K) */}
          <div ref={searchWrapRef} className="relative shrink-0">
            <button
              type="button"
              onClick={() => {
                setSearchOpen((v) => !v);
                setTimeout(() => searchInputRef.current?.focus(), 20);
              }}
              title="Quick Search (Ctrl+K)"
              aria-label="Global quick search"
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg text-xs text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer"
            >
              <Search className="w-3.5 h-3.5" />
              <span className="hidden md:inline font-mono text-[10.5px] text-slate-400">Ctrl+K</span>
            </button>

            {searchOpen && (
              <div className="absolute right-0 top-10 w-80 sm:w-96 bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#243240] rounded-xl shadow-xl z-50 overflow-hidden">
                <div className="p-2.5 border-b border-[#eaeef2] dark:border-[#243240] relative">
                  <Search className="w-3.5 h-3.5 text-slate-400 absolute left-5 top-1/2 -translate-y-1/2 pointer-events-none" />
                  <input
                    ref={searchInputRef}
                    type="search"
                    value={searchQuery}
                    onChange={(e) => setSearchQuery(e.target.value)}
                    onKeyDown={(e) => {
                      if (!searchResults.length) return;
                      if (e.key === 'ArrowDown') {
                        e.preventDefault();
                        setSearchCursor((c) => (c + 1) % searchResults.length);
                      } else if (e.key === 'ArrowUp') {
                        e.preventDefault();
                        setSearchCursor((c) => (c - 1 + searchResults.length) % searchResults.length);
                      } else if (e.key === 'Enter' && searchResults[searchCursor]) {
                        e.preventDefault();
                        handleSelectNav(searchResults[searchCursor].targetViewId);
                      }
                    }}
                    placeholder="Jump to module, risk, or snapshot..."
                    className="w-full pl-8 pr-3 py-1.5 text-xs bg-[#f8fafc] dark:bg-[#0d141c] border border-[#e5e9ef] dark:border-[#243240] rounded-lg text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
                  />
                </div>
                {searchQuery.trim().length < 2 ? (
                  <div className="p-3 text-[11.5px] text-slate-400 text-center">
                    Type 2+ characters to search views, risks, or scorecards.
                  </div>
                ) : searchResults.length === 0 ? (
                  <div className="p-4 text-xs text-center text-slate-500">
                    No matches found for &ldquo;{searchQuery}&rdquo;.
                  </div>
                ) : (
                  <div className="max-h-72 overflow-y-auto divide-y divide-slate-100 dark:divide-slate-800">
                    {searchResults.map((hit, idx) => (
                      <button
                        key={hit.id}
                        type="button"
                        onClick={() => handleSelectNav(hit.targetViewId)}
                        className={`w-full px-3.5 py-2.5 text-left flex items-center justify-between gap-3 cursor-pointer ${
                          idx === searchCursor
                            ? 'bg-[#ecfdf5] dark:bg-emerald-950/35'
                            : 'hover:bg-slate-50 dark:hover:bg-slate-800/40'
                        }`}
                      >
                        <div className="min-w-0">
                          <div className="text-xs font-semibold text-slate-800 dark:text-slate-100 truncate">
                            {hit.title}
                          </div>
                          <div className="text-[11px] text-slate-500 dark:text-slate-400 truncate">
                            {hit.meta}
                          </div>
                        </div>
                        <span className="text-[10px] font-semibold uppercase tracking-wider text-[#16a34a] dark:text-emerald-400 shrink-0">
                          {hit.kind}
                        </span>
                      </button>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>

          {/* Language Dropdown matching reference topbar */}
          <div ref={langWrapRef} className="relative shrink-0">
            <button
              type="button"
              onClick={() => setLangOpen((v) => !v)}
              className="inline-flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg text-xs font-medium text-slate-700 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer whitespace-nowrap"
              aria-label="Select interface language"
            >
              <Globe className="w-3.5 h-3.5 text-slate-500" />
              <span className="hidden sm:inline">{localeLabel}</span>
              <ChevronDown className="w-3 h-3 text-slate-400" />
            </button>

            {langOpen && (
              <div className="absolute right-0 top-10 w-36 bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#243240] rounded-xl shadow-lg z-50 p-1">
                {(['en', 'am'] as LocaleCode[]).map((code) => (
                  <button
                    key={code}
                    type="button"
                    onClick={() => {
                      onChangeLocale(code);
                      setLangOpen(false);
                    }}
                    className={`w-full text-left px-3 py-1.5 rounded-lg text-xs cursor-pointer ${
                      locale === code
                        ? 'bg-[#ecfdf5] dark:bg-emerald-950/40 text-[#15803d] dark:text-emerald-300 font-semibold'
                        : 'text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800'
                    }`}
                  >
                    {code === 'en' ? 'EN · English' : 'ET · አማርኛ'}
                  </button>
                ))}
              </div>
            )}
          </div>

          {/* Theme Toggle */}
          <button
            type="button"
            onClick={onToggleDarkMode}
            title={darkMode ? 'Switch to light theme' : 'Switch to dark theme'}
            aria-label={darkMode ? 'Switch to light theme' : 'Switch to dark theme'}
            className="p-1.5 rounded-lg text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer shrink-0"
          >
            {darkMode ? <Sun className="w-4 h-4" /> : <Moon className="w-4 h-4" />}
          </button>

          {/* Notifications Bell Popover */}
          <div ref={notifWrapRef} className="relative shrink-0">
            <button
              type="button"
              onClick={() => setNotifOpen((v) => !v)}
              title="Notifications"
              aria-label={`Notifications (${unreadCount} unread)`}
              className="relative p-1.5 rounded-lg text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer"
            >
              <Bell className="w-4 h-4" />
              {unreadCount > 0 && (
                <span className="absolute -top-0.5 -right-0.5 min-w-[16px] h-[16px] px-1 rounded-full bg-red-600 text-white text-[9.5px] font-bold flex items-center justify-center border-2 border-white dark:border-[#131b24] tabular-nums">
                  {unreadCount}
                </span>
              )}
            </button>

            {notifOpen && (
              <div className="absolute right-0 top-10 w-80 sm:w-96 bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#243240] rounded-xl shadow-2xl z-50 overflow-hidden">
                <div className="px-4 py-2.5 border-b border-slate-100 dark:border-slate-800 flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <span className="text-xs font-semibold text-slate-900 dark:text-slate-100">
                      Notifications
                    </span>
                    <span className="text-[11px] font-mono text-slate-500 dark:text-slate-400 tabular-nums">
                      {unreadCount} unread
                    </span>
                  </div>
                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => setNotifFilterUnread((f) => !f)}
                      className="text-[11px] font-medium text-slate-600 dark:text-slate-300 hover:text-[#16a34a] cursor-pointer"
                    >
                      {notifFilterUnread ? 'Show all' : 'Unread only'}
                    </button>
                    {unreadCount > 0 && (
                      <button
                        type="button"
                        onClick={onMarkAllRead}
                        className="text-[11px] font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
                      >
                        Mark all read
                      </button>
                    )}
                  </div>
                </div>

                <div className="max-h-80 overflow-y-auto divide-y divide-slate-100 dark:divide-slate-800 epms-scroll">
                  {visibleNotifications.length === 0 ? (
                    <div className="p-6 text-center text-xs text-slate-500 dark:text-slate-400">
                      All caught up — no unread notifications.
                    </div>
                  ) : (
                    visibleNotifications.map((n) => (
                      <button
                        key={n.id}
                        type="button"
                        onClick={() => {
                          onMarkNotificationRead(n.id);
                          setNotifOpen(false);
                          handleSelectNav(n.targetViewId);
                        }}
                        className={`w-full text-left px-4 py-3 hover:bg-slate-50 dark:hover:bg-slate-800/40 cursor-pointer transition-colors ${
                          n.unread ? 'bg-[#ecfdf5]/60 dark:bg-emerald-950/20' : ''
                        }`}
                      >
                        <div className="flex items-start justify-between gap-2">
                          <span className="text-xs font-semibold text-slate-900 dark:text-slate-100">
                            {n.title}
                          </span>
                          {n.unread && (
                            <span className="text-[10px] font-bold text-[#16a34a] dark:text-emerald-400 shrink-0">
                              NEW
                            </span>
                          )}
                        </div>
                        <p className="text-[11.5px] text-slate-600 dark:text-slate-300 mt-1 leading-relaxed">
                          {n.body}
                        </p>
                        <div className="text-[10.5px] text-slate-400 mt-1.5 flex items-center gap-1.5">
                          <span>{n.category}</span>
                          <span>·</span>
                          <span>{n.timestamp}</span>
                        </div>
                      </button>
                    ))
                  )}
                </div>

                <div className="px-4 py-2 bg-slate-50 dark:bg-[#0e151e] border-t border-slate-100 dark:border-slate-800 text-center">
                  <button
                    type="button"
                    onClick={() => {
                      setNotifOpen(false);
                      handleSelectNav('workflow-notifications');
                    }}
                    className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
                  >
                    Open Notifications Centre
                  </button>
                </div>
              </div>
            )}
          </div>

          {/* Clean Circular Profile Avatar */}
          <div ref={profileWrapRef} className="relative shrink-0">
            <button
              type="button"
              onClick={() => setProfileOpen((v) => !v)}
              title={`${USER_PROFILE.fullName} · ${ROLE_LABELS[role]}`}
              aria-label="User profile and role switcher"
              className="w-8 h-8 rounded-full bg-slate-800 dark:bg-emerald-600 text-white text-[11px] font-bold flex items-center justify-center cursor-pointer ring-2 ring-slate-200 dark:ring-slate-700 hover:ring-[#16a34a] transition-all"
            >
              {USER_PROFILE.initials}
            </button>

            {profileOpen && (
              <div className="absolute right-0 top-10 w-72 bg-white dark:bg-[#131b24] border border-[#eaeef2] dark:border-[#243240] rounded-xl shadow-2xl z-50 overflow-hidden">
                <div className="px-4 py-3 border-b border-slate-100 dark:border-slate-800">
                  <div className="text-xs font-semibold text-slate-900 dark:text-slate-100">
                    {USER_PROFILE.fullName}
                  </div>
                  <div className="text-[11px] text-slate-500 dark:text-slate-400">
                    {USER_PROFILE.email}
                  </div>
                  <div className="text-[11px] text-[#16a34a] dark:text-emerald-400 font-medium mt-1">
                    {USER_PROFILE.title}
                  </div>
                </div>

                <div className="px-4 py-3 border-b border-slate-100 dark:border-slate-800">
                  <label
                    htmlFor="epmsRoleSelect"
                    className="block text-[10.5px] font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-1.5"
                  >
                    Active Role Perspective
                  </label>
                  <select
                    id="epmsRoleSelect"
                    value={role}
                    onChange={(e) => onChangeRole(e.target.value as UserRole)}
                    className="w-full px-2.5 py-1.5 text-xs bg-[#f8fafc] dark:bg-[#0d141c] border border-[#e5e9ef] dark:border-slate-700 rounded-lg text-slate-800 dark:text-slate-100 focus:outline-none focus:border-[#16a34a]"
                  >
                    {(Object.keys(ROLE_LABELS) as UserRole[]).map((rKey) => (
                      <option key={rKey} value={rKey}>
                        {ROLE_LABELS[rKey]}
                      </option>
                    ))}
                  </select>
                </div>

                <div className="p-1.5 space-y-0.5">
                  <button
                    type="button"
                    onClick={() => {
                      setProfileOpen(false);
                      setAccountModalOpen(true);
                    }}
                    className="w-full flex items-center gap-2.5 px-3 py-2 text-xs text-slate-700 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 rounded-lg cursor-pointer"
                  >
                    <KeyRound className="w-3.5 h-3.5 text-slate-500" />
                    <span>Account Security &amp; MFA</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setProfileOpen(false);
                      handleSelectNav('dashboard-mine');
                    }}
                    className="w-full flex items-center gap-2.5 px-3 py-2 text-xs text-slate-700 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 rounded-lg cursor-pointer"
                  >
                    <UserCircle2 className="w-3.5 h-3.5 text-slate-500" />
                    <span>My Personal Scorecard</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setProfileOpen(false);
                      handleSelectNav('workflow-delegations');
                    }}
                    className="w-full flex items-center gap-2.5 px-3 py-2 text-xs text-slate-700 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 rounded-lg cursor-pointer"
                  >
                    <ShieldCheck className="w-3.5 h-3.5 text-slate-500" />
                    <span>Approval Delegations</span>
                  </button>
                </div>
              </div>
            )}
          </div>
        </header>

        {/* Advanced Global Scorecard Filtering Bar */}
        <GlobalFilterBar />

        {/* Main Viewport */}
        <main className="flex-1 w-full max-w-[1600px] mx-auto px-4 sm:px-7 py-5">
          {children}
        </main>

        {/* Clean Enterprise Footer */}
        <footer className="px-6 py-3 border-t border-[#eaeef2] dark:border-[#22303e] bg-white dark:bg-[#131b24] text-xs text-slate-500 dark:text-slate-400 flex flex-wrap items-center justify-between gap-2">
          <span>
            Ethiopian Pharmaceuticals Supply Service · Enterprise Performance Management (BSC)
          </span>
          <span className="font-mono text-[11px]">
            FY 2025/26 · {USER_PROFILE.unit}
          </span>
        </footer>
      </div>

      {/* Account Security & MFA Modal */}
      <ModalDialog
        open={accountModalOpen}
        title="Account Profile & Security Settings"
        subtitle="Manage enterprise identity bindings, active role permissions, and TOTP authenticator."
        onClose={() => setAccountModalOpen(false)}
      >
        <div className="space-y-4 text-xs">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 p-3.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-[#0e151e]">
            <div>
              <div className="text-slate-500 dark:text-slate-400">Account Holder</div>
              <div className="font-semibold text-slate-900 dark:text-slate-100 mt-0.5">
                {USER_PROFILE.fullName}
              </div>
            </div>
            <div>
              <div className="text-slate-500 dark:text-slate-400">Work Email</div>
              <div className="font-mono text-slate-900 dark:text-slate-100 mt-0.5">
                {USER_PROFILE.email}
              </div>
            </div>
            <div>
              <div className="text-slate-500 dark:text-slate-400">Employee Code</div>
              <div className="font-mono text-slate-900 dark:text-slate-100 mt-0.5">
                {USER_PROFILE.employeeCode}
              </div>
            </div>
            <div>
              <div className="text-slate-500 dark:text-slate-400">Active Role</div>
              <div className="font-semibold text-[#16a34a] dark:text-emerald-400 mt-0.5">
                {ROLE_LABELS[role]}
              </div>
            </div>
          </div>

          <div className="flex items-center justify-between p-3.5 rounded-lg border border-slate-200 dark:border-slate-800">
            <div>
              <div className="font-semibold text-slate-900 dark:text-slate-100">
                Two-Factor Authenticator (TOTP)
              </div>
              <div className="text-slate-500 dark:text-slate-400 mt-0.5">
                Required before finalizing unit snapshots or approving KPI restatements.
              </div>
            </div>
            <button
              type="button"
              onClick={() => setMfaEnabled((v) => !v)}
              className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg font-semibold cursor-pointer ${
                mfaEnabled
                  ? 'bg-emerald-600 text-white'
                  : 'bg-slate-200 dark:bg-slate-800 text-slate-700 dark:text-slate-200'
              }`}
            >
              <Check className="w-3.5 h-3.5" />
              <span>{mfaEnabled ? 'MFA Enabled' : 'Enable MFA'}</span>
            </button>
          </div>

          <div className="flex items-center justify-between pt-2 border-t border-slate-200 dark:border-slate-800">
            <StatusText status="ACTIVE" />
            <button
              type="button"
              onClick={() => setAccountModalOpen(false)}
              className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-[#16a34a] text-white font-semibold hover:bg-[#15803d] cursor-pointer"
            >
              <LogOut className="w-3.5 h-3.5" />
              <span>Close</span>
            </button>
          </div>
        </div>
      </ModalDialog>
    </div>
  );
}
