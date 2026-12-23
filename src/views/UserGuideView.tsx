import { useState } from 'react';
import {
  AlertTriangle,
  BookOpen,
  Camera,
  CheckCircle2,
  Download,
  FileText,
  GitBranch,
  ShieldCheck,
  Users,
} from 'lucide-react';
import { ModuleHeader } from '../components/ui/ModuleWorkspace';
import { Panel } from '../components/ui/WorkspacePrimitives';

type GuideTab = 'sections' | 'roles' | 'scenarios' | 'diagrams' | 'audit' | 'screenshots';

const SECTIONS = [
  { num: '1', title: 'Executive Introduction & Platform Overview', desc: 'EPMS BSC vision, NOT_REPORTED integrity rule, mandatory perspective governance, and audit custody.' },
  { num: '2', title: 'System Architecture & Organizational Levels (5 Tiers)', desc: 'Enterprise, Directorate/Department, Division/Hub, Team, and Individual Employee tier modeling.' },
  { num: '3', title: 'Getting Started, Navigation & Keyboard Shortcuts', desc: 'Dual-client overview (React + ASP.NET Core 11 Razor) and Ctrl+K / Enter / Esc / Page Up-Down controls.' },
  { num: '4', title: 'Role-Based User Guides & Permission Matrix', desc: 'Responsibilities, scope, menus, approvals, and delegation boundaries for all configured roles.' },
  { num: '5', title: 'BSC Perspective Classification & Duplicate Prevention', desc: 'Canonical 4 perspectives, strict dropdown filtering, real-time duplicate reuse warnings, and server guards.' },
  { num: '6', title: 'Strategic Planning & Plan Designer', desc: 'Active cycle setup, 100% weight audit, objective/KPI formula configuration, and tree validation.' },
  { num: '7', title: 'Cascading, Cloning & Alignment Workflows', desc: 'Parent-child traceability across 5 tiers with locked canonical perspective inheritance.' },
  { num: '8', title: 'Execution: Annual Plans, Tasks, Actuals & Evidence', desc: 'Quarterly milestones, operational deliverables, unplanned surges, and SHA-256 checksummed evidence.' },
  { num: '9', title: 'Scoring Engine, Snapshots, Evaluations & Restatements', desc: 'Formula scoring, completeness gates, calibration moderation, locked snapshots, and restatement chains.' },
  { num: '10', title: 'Executive Dashboard, Multi-Year Trends & Drilldown', desc: 'Click-to-drill Perspective and Hub buttons, YoY comparison (2016–2018 EFY), commentary, and PDF export.' },
  { num: '11', title: 'Talent Management, Calibration, Competency 360 & PIPs', desc: '360 behavioral scores, calibration distribution boards, structured PIPs, and 9-Box succession analytics.' },
  { num: '12', title: 'End-to-End Practical Scenarios (Scenarios 1–7)', desc: 'Complete walkthroughs using realistic EPSS supply-chain data from strategic planning to audit review.' },
  { num: '13', title: 'Administrator Guide: Enterprise Sync, Outbox & Jobs', desc: 'Newly scaffolded /Admin/Integrations console, ApiEnterpriseSync endpoints, and Quartz jobs JOB-01..09.' },
  { num: '14', title: 'Troubleshooting, FAQ & Implementation Accuracy Audit', desc: 'Common blockers plus honest matrix of implemented, scaffolded, and missing Razor views.' },
  { num: '15', title: 'Screenshot Library, Annotations & Capture Checklist', desc: '10 numbered live capture slots marked [CAPTURE PENDING] with exact routes, roles, and callout annotations.' },
];

const ROLE_GUIDES = [
  { role: 'SystemAdmin / Super Admin', scope: 'Enterprise', menus: '/Admin/Integrations, Roles, Audit Trail, Jobs', duties: 'Manage HR/ERP connectors, run idempotent sync batches, govern policies & RBAC. Emergency overrides audited.' },
  { role: 'DirectorGeneral (Executive)', scope: 'Enterprise', menus: 'Executive Dashboard, Perspectives, Snapshots', duties: 'Monitor BSC index, drill down Perspective → Hub → Employee, log quarter commentary, lock period snapshots.' },
  { role: 'PlanningDirector', scope: 'Enterprise', menus: 'Plan Designer, Cycles, Objectives, KPIs, Cascading', duties: 'Enforce 100% perspective weight sums, resolve duplicates, validate 5-tier cascade completeness.' },
  { role: 'BranchManager (Dir./Hub)', scope: 'Hub Subtree', menus: 'Branch Dashboard, Hub Scorecard, Evidence Queue', duties: 'Cascade targets within assigned hub, verify hub evidence submissions, delegate inside same hub subtree only.' },
  { role: 'Manager (Team Leader)', scope: 'Team', menus: 'Manager Dashboard, Tasks, Actuals, Evaluations', duties: 'Assign team KPIs/tasks, coach staff, approve/return evidence, delegate task follow-ups inside reporting line.' },
  { role: 'HrOfficer', scope: 'People', menus: 'Competency 360, PIPs, 9-Box, HR Sync', duties: 'Administer 360 rounds, calibration boards, improvement plans, and HR master-data synchronization.' },
  { role: 'Auditor (Reviewer)', scope: 'Enterprise (RO)', menus: 'Auditor Dashboard, Score Audit Trail, Reports', duties: 'Read-only verification of SHA-256 evidence hashes, anomaly flags, restatements, and commentary trails.' },
  { role: 'Employee (Self-Service)', scope: 'SELF', menus: 'My Dashboard, Employee Scorecard, Tasks, Actuals', duties: 'Submit own KPI actuals, upload evidence, respond to feedback. Cannot delegate personal accountability.' },
];

const SCENARIOS = [
  { id: 1, title: 'Enterprise Strategic Planning', role: 'PlanningDirector', data: 'FY2025-26-BSC (20/30/30/20%) · OBJ-CUS-01 · KPI-CUS-01 (Baseline 84%, Target 95%)', result: 'Duplicate banner prompts reuse; Plan Audit reports 0 mismatches and 100% weight.' },
  { id: 2, title: '5-Tier Cascading Alignment', role: 'PlanDir → Branch → Mgr', data: 'OBJ-CUS-01 → Procurement Dir → AA Central Hub → Fulfillment Team → EMP-1042', result: 'Canonical perspective locked at every tier; 100% child weight roll-up.' },
  { id: 3, title: 'Team Leader Management & Delegation', role: 'Manager', data: 'Weekly cold-chain temp audit · Leave review delegation inside team hierarchy', result: 'Delegation validated & audited; submission missing signed log stays PENDING.' },
  { id: 4, title: 'Employee Performance Management', role: 'Employee (EMP-2018)', data: 'Q2 Fill Rate actual 93.5% vs 95% · Q2_Dispatch_Log.pdf · Customs delay note', result: 'Status DRAFT → SUBMITTED; SHA-256 checksum recorded; provisional score updated.' },
  { id: 5, title: 'Monitoring, Variance & Drilldown', role: 'DirectorGeneral', data: 'Internal Process drill pill → YoY toggle → Q2 note → AA Hub → EMP-1042 modal', result: 'Commentary persisted; vector PDF exports trend chart, notes, and KPI attainment.' },
  { id: 6, title: 'Evaluation, Calibration & Finalization', role: 'Mgr → HR → DG', data: '100% completeness gate · 360 behavioral score · Calibration adjustment', result: 'Snapshot locked immutable; post-close fixes require audited Restatement.' },
  { id: 7, title: 'Enterprise Server Sync & Audit', role: 'SystemAdmin / Auditor', data: '/Admin/Integrations · Outbox Health · Manual HR sync · /Audit/ScoreTrail', result: 'SyncBatchReport logged with counts; audit captures actor and UTC timestamp.' },
];

const SCREENSHOTS = [
  { id: 'SS-01', screen: 'Executive Dashboard (dashboard-executive / /Dashboard/Executive)', role: 'DG', notes: '(1) Cycle picker (2) Perspective drill pills (3) Hub drill buttons (4) Export PDF' },
  { id: 'SS-02', screen: 'BSC Perspectives & Multi-Year Chart (/Planning/Perspectives)', role: 'DG', notes: '(1) Role scope badge (2) YoY toggle (3) Quarter commentary (4) Export Trend PDF' },
  { id: 'SS-03', screen: 'Perspective → Hub → Employee Scorecard Modal', role: 'DG / BM', notes: '(1) ← Executive Dashboard (2) Breadcrumb (3) Hub list (4) Employee Detail Modal' },
  { id: 'SS-04', screen: 'Strategic Plan Designer (/Planning/Designer)', role: 'PlanDir', notes: '(1) Perspective tabs (2) Duplicate warning banner (3) Weight sum (4) Reuse button' },
  { id: 'SS-05', screen: 'Cascading & Clone Workbench (/Cascading/Workbench)', role: 'PlanDir', notes: '(1) Parent picker (2) Locked canonical perspective (3) Roll-up %' },
  { id: 'SS-06', screen: 'Actuals Entry & Evidence Queue (/Execution/*)', role: 'Emp / Mgr', notes: '(1) Actual input (2) SHA-256 badge (3) Variance note (4) Approve / Return' },
  { id: 'SS-07', screen: 'Calibration Board & Snapshots (/People/Calibration)', role: 'HR / DG', notes: '(1) Distribution chart (2) Reason box (3) Gate check (4) Lock Snapshot' },
  { id: 'SS-08', screen: 'Admin Integrations & Sync (/Admin/Integrations)', role: 'SysAdmin', notes: '(1) Outbox KPI cards (2) Connectors grid (3) Batch reports (4) Sync modal' },
  { id: 'SS-09', screen: 'Score Audit Trail (/Audit/ScoreTrail)', role: 'Auditor', notes: '(1) Entity filter (2) Before/After JSON diff (3) Actor & UTC timestamp' },
  { id: 'SS-10', screen: 'Interactive User Guide & Help Center (help-docs)', role: 'All', notes: '(1) PDF/DOCX/MD downloads (2) Role Guides (3) Diagrams (4) Audit' },
];

const AUDIT_ROWS = [
  { item: 'Executive Dashboard & Drilldown', react: 'Implemented', razor: 'Implemented', note: 'Direct Perspective & Hub drills open Employee Scorecard modal' },
  { item: 'BSC Perspective & Duplicate Guards', 'react': 'Implemented', razor: 'Implemented', note: 'perspectiveValidation.ts & PerspectiveClassificationValidator.cs' },
  { item: 'Multi-Year Trends & Vector PDF Export', react: 'Implemented', razor: 'Implemented', note: 'Recharts + jsPDF vector PDF & DevExtreme + ScoreAuditTrails' },
  { item: 'Enterprise Sync (/Admin/Integrations)', react: 'Via Guide', razor: 'Newly Scaffolded', note: 'AdminController.cs, ApiEnterpriseSync.cs, Views/Admin/Integrations.cshtml' },
  { item: 'Other /Admin/* Razor Views', react: 'Partial UI', razor: 'Missing Views', note: 'Linked in _SidebarNav.cshtml; dedicated .cshtml views not yet scaffolded' },
  { item: 'dotnet build / Live DB Runtime Check', react: 'N/A', razor: 'Not Executed', note: 'Static brace/type verification passed; run in target SDK host' },
  { item: 'Live Pixel Screenshots', react: 'Pending', razor: 'Pending', note: 'No Chromium/Playwright in container — zero fabricated images' },
];

function WorkflowDiagrams() {
  return (
    <div className="space-y-4">
      <Panel title="Diagram A — 5-Tier Organizational Hierarchy" subtitle="EPSS Strategic Performance Roll-Up Structure">
        <svg viewBox="0 0 760 220" className="w-full h-auto max-h-[240px]">
          <defs>
            <marker id="arrNavy" markerWidth="8" markerHeight="8" refX="6" refY="3" orient="auto">
              <path d="M0,0 L0,6 L7,3 z" fill="#1e3a5f" />
            </marker>
          </defs>
          <rect x="260" y="10" width="240" height="36" rx="6" fill="#eff6ff" stroke="#1e3a5f" strokeWidth="1.5" />
          <text x="380" y="25" textAnchor="middle" fontSize="11" fontWeight="700" fill="#1e3a5f">Tier 1: Enterprise / Organization</text>
          <text x="380" y="39" textAnchor="middle" fontSize="9.5" fill="#475569">EPSS Headquarters · Cycle Owner</text>

          <line x1="380" y1="46" x2="380" y2="62" stroke="#1e3a5f" strokeWidth="1.3" markerEnd="url(#arrNavy)" />
          <line x1="155" y1="54" x2="605" y2="54" stroke="#94a3b8" strokeWidth="1.1" />
          <line x1="155" y1="54" x2="155" y2="62" stroke="#1e3a5f" strokeWidth="1.2" markerEnd="url(#arrNavy)" />
          <line x1="605" y1="54" x2="605" y2="62" stroke="#1e3a5f" strokeWidth="1.2" markerEnd="url(#arrNavy)" />

          <rect x="65" y="64" width="180" height="34" rx="6" fill="#f0fdfa" stroke="#0f766e" strokeWidth="1.4" />
          <text x="155" y="79" textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#0f766e">Tier 2: Procurement Dir.</text>
          <text x="155" y="92" textAnchor="middle" fontSize="9" fill="#475569">Tender &amp; Sourcing</text>

          <rect x="290" y="64" width="180" height="34" rx="6" fill="#f0fdfa" stroke="#0f766e" strokeWidth="1.4" />
          <text x="380" y="79" textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#0f766e">Tier 2: Distribution &amp; Fleet</text>
          <text x="380" y="92" textAnchor="middle" fontSize="9" fill="#475569">National Hub Operations</text>

          <rect x="515" y="64" width="180" height="34" rx="6" fill="#f0fdfa" stroke="#0f766e" strokeWidth="1.4" />
          <text x="605" y="79" textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#0f766e">Tier 2: Finance &amp; Grants</text>
          <text x="605" y="92" textAnchor="middle" fontSize="9" fill="#475569">Revolving Drug Fund</text>

          <line x1="380" y1="98" x2="380" y2="118" stroke="#1e3a5f" strokeWidth="1.3" markerEnd="url(#arrNavy)" />
          <rect x="285" y="120" width="190" height="30" rx="6" fill="#eff6ff" stroke="#1d4ed8" strokeWidth="1.3" />
          <text x="380" y="139" textAnchor="middle" fontSize="10" fontWeight="700" fill="#1e3a5f">Tier 3: Regional Hubs (AA, Mekelle, Hawassa)</text>

          <line x1="380" y1="150" x2="380" y2="164" stroke="#1e3a5f" strokeWidth="1.3" markerEnd="url(#arrNavy)" />
          <rect x="175" y="166" width="185" height="30" rx="6" fill="#fef9c3" stroke="#ca8a04" strokeWidth="1.3" />
          <text x="267" y="185" textAnchor="middle" fontSize="10" fontWeight="700" fill="#854d0e">Tier 4: Team (Cold Chain / Ops)</text>

          <line x1="360" y1="181" x2="400" y2="181" stroke="#1e3a5f" strokeWidth="1.3" markerEnd="url(#arrNavy)" />
          <rect x="403" y="166" width="195" height="30" rx="6" fill="#f3e8ff" stroke="#7e22ce" strokeWidth="1.3" />
          <text x="500" y="185" textAnchor="middle" fontSize="10" fontWeight="700" fill="#6b21a8">Tier 5: Individual Employee (KPIs)</text>
        </svg>
      </Panel>

      <Panel title="Diagram B — 5-Tier Cascading & Contribution Alignment" subtitle="Canonical BSC Perspective remains locked across every tier">
        <svg viewBox="0 0 760 88" className="w-full h-auto max-h-[110px]">
          <defs>
            <marker id="arrTeal" markerWidth="8" markerHeight="8" refX="6" refY="3" orient="auto">
              <path d="M0,0 L0,6 L7,3 z" fill="#0f766e" />
            </marker>
          </defs>
          {[
            { x: 10, t: 'BSC Perspective', s: 'Customer · 30%', bg: '#eff6ff', bd: '#1e3a5f' },
            { x: 162, t: 'Enterprise Obj', s: 'OBJ-CUS-01 · 95%', bg: '#f0fdfa', bd: '#0f766e' },
            { x: 314, t: 'Directorate Obj', s: 'DIR-PROC · <7d', bg: '#f0fdfa', bd: '#0f766e' },
            { x: 466, t: 'Hub / Unit Obj', s: 'HUB-AA · 96%', bg: '#eff6ff', bd: '#1d4ed8' },
            { x: 618, t: 'Employee KPI', s: 'EMP-1042 · 24h', bg: '#f3e8ff', bd: '#7e22ce' },
          ].map((b, i) => (
            <g key={b.t}>
              <rect x={b.x} y="16" width="132" height="52" rx="6" fill={b.bg} stroke={b.bd} strokeWidth="1.4" />
              <text x={b.x + 66} y="38" textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#0f172a">{b.t}</text>
              <text x={b.x + 66} y="54" textAnchor="middle" fontSize="9" fill="#475569">{b.s}</text>
              {i < 4 && (
                <line x1={b.x + 132} y1="42" x2={b.x + 150} y2="42" stroke="#0f766e" strokeWidth="1.5" markerEnd="url(#arrTeal)" />
              )}
            </g>
          ))}
        </svg>
      </Panel>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <Panel title="Diagram C — Evaluation & Approval Workflow">
          <svg viewBox="0 0 460 115" className="w-full h-auto">
            {[
              { x: 6, label: '1. Actuals', sub: 'SHA-256 PDF', bg: '#eff6ff', bd: '#1e3a5f' },
              { x: 96, label: '2. Score', sub: 'Formula', bg: '#eff6ff', bd: '#1e3a5f' },
              { x: 186, label: '3. Review', sub: 'Approve/Ret', bg: '#fef9c3', bd: '#ca8a04' },
              { x: 276, label: '4. Calibrate', sub: 'HR/DG Board', bg: '#f0fdfa', bd: '#0f766e' },
              { x: 366, label: '5. Snapshot', sub: 'Immutable', bg: '#dcfce7', bd: '#15803d' },
            ].map((s, idx) => (
              <g key={s.label}>
                <rect x={s.x} y="24" width="82" height="46" rx="6" fill={s.bg} stroke={s.bd} strokeWidth="1.3" />
                <text x={s.x + 41} y="44" textAnchor="middle" fontSize="9.5" fontWeight="700" fill="#0f172a">{s.label}</text>
                <text x={s.x + 41} y="58" textAnchor="middle" fontSize="8" fill="#475569">{s.sub}</text>
                {idx < 4 && <line x1={s.x + 82} y1="47" x2={s.x + 94} y2="47" stroke="#0f766e" strokeWidth="1.2" />}
              </g>
            ))}
            <text x="6" y="96" fontSize="8.5" fill="#64748b">Post-close adjustments require an audited Restatement (SupersedesActualId).</text>
          </svg>
        </Panel>

        <Panel title="Diagram D — Delegation Hierarchy Validation">
          <svg viewBox="0 0 460 115" className="w-full h-auto">
            {[
              { x: 6, label: 'Request', sub: 'From → To', bg: '#eff6ff', bd: '#1e3a5f' },
              { x: 120, label: 'Check 1', sub: 'Active & Dates', bg: '#fef9c3', bd: '#ca8a04' },
              { x: 234, label: 'Check 2', sub: 'No Self/Loop', bg: '#fef9c3', bd: '#ca8a04' },
              { x: 348, label: 'Approved', sub: 'Subtree Valid', bg: '#dcfce7', bd: '#15803d' },
            ].map((s, idx) => (
              <g key={s.label}>
                <rect x={s.x} y="24" width="102" height="46" rx="6" fill={s.bg} stroke={s.bd} strokeWidth="1.3" />
                <text x={s.x + 51} y="44" textAnchor="middle" fontSize="9.5" fontWeight="700" fill="#0f172a">{s.label}</text>
                <text x={s.x + 51} y="58" textAnchor="middle" fontSize="8" fill="#475569">{s.sub}</text>
                {idx < 3 && <line x1={s.x + 102} y1="47" x2={s.x + 118} y2="47" stroke="#0f766e" strokeWidth="1.2" />}
              </g>
            ))}
            <text x="6" y="96" fontSize="8.5" fill="#64748b">Cross-unit scope violations and circular delegation chains are rejected automatically.</text>
          </svg>
        </Panel>
      </div>
    </div>
  );
}

export function UserGuideView() {
  const [tab, setTab] = useState<GuideTab>('sections');

  const tabs: Array<{ id: GuideTab; label: string; icon: typeof BookOpen }> = [
    { id: 'sections', label: 'Guide (15 Sections)', icon: BookOpen },
    { id: 'roles', label: 'Role Guides', icon: Users },
    { id: 'scenarios', label: '7 Scenarios', icon: CheckCircle2 },
    { id: 'diagrams', label: 'Workflow Diagrams', icon: GitBranch },
    { id: 'audit', label: 'Admin & Accuracy Audit', icon: ShieldCheck },
    { id: 'screenshots', label: 'Screenshot Checklist', icon: Camera },
  ];

  return (
    <div className="space-y-4">
      <ModuleHeader
        title="EPMS Complete User Guide & Documentation Center"
        subtitle="Full 15-section enterprise manual, role guides, 7 end-to-end scenarios, workflow diagrams, accuracy audit, and downloadable editions."
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <a
              href="/docs/EPMS_Complete_User_Guide.pdf"
              download
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-[#1e3a5f] text-white text-xs font-semibold hover:bg-[#162d4b]"
            >
              <Download className="w-3.5 h-3.5" />
              <span>PDF Guide</span>
            </a>
            <a
              href="/docs/EPMS_Complete_User_Guide.docx"
              download
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-[#0f766e] text-white text-xs font-semibold hover:bg-[#0d655e]"
            >
              <FileText className="w-3.5 h-3.5" />
              <span>DOCX Guide</span>
            </a>
            <a
              href="/docs/EPMS_User_Guide_Complete.md"
              download
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-[#0e151e] text-slate-700 dark:text-slate-200 text-xs font-semibold hover:bg-slate-50"
            >
              <Download className="w-3.5 h-3.5" />
              <span>Markdown</span>
            </a>
          </div>
        }
      />

      <div className="rounded-xl border border-amber-200 dark:border-amber-800/70 bg-amber-50/80 dark:bg-amber-950/30 px-4 py-3 flex items-start gap-2.5 text-xs text-amber-900 dark:text-amber-200">
        <AlertTriangle className="w-4 h-4 shrink-0 mt-0.5 text-amber-600" />
        <div>
          <strong>Screenshot Capture Notice:</strong> Headless browser tooling (Chromium/Playwright) is not installed in this build container, so <strong>no screenshots are fabricated</strong>. See the <strong>Screenshot Checklist</strong> tab for the 10 live screen slots marked <code className="font-mono">[CAPTURE PENDING]</code> with numbered annotation blueprints.
        </div>
      </div>

      <div className="flex flex-wrap gap-1.5 border-b border-slate-200 dark:border-slate-800 pb-2">
        {tabs.map((t) => {
          const Icon = t.icon;
          const active = tab === t.id;
          return (
            <button
              key={t.id}
              type="button"
              onClick={() => setTab(t.id)}
              className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold transition-colors cursor-pointer ${
                active
                  ? 'bg-[#1e3a5f] text-white'
                  : 'bg-slate-100 dark:bg-[#131b24] text-slate-700 dark:text-slate-300 hover:bg-slate-200 dark:hover:bg-slate-800'
              }`}
            >
              <Icon className="w-3.5 h-3.5" />
              <span>{t.label}</span>
            </button>
          );
        })}
      </div>

      {tab === 'sections' && (
        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-3">
          {SECTIONS.map((s) => (
            <div key={s.num} className="bg-white dark:bg-[#131b24] border border-slate-200 dark:border-slate-800 rounded-xl p-4 space-y-1.5">
              <div className="flex items-center gap-2">
                <span className="w-6 h-6 rounded-md bg-[#1e3a5f] text-white text-xs font-bold flex items-center justify-center shrink-0">
                  {s.num}
                </span>
                <h4 className="text-xs font-bold text-slate-900 dark:text-slate-100">{s.title}</h4>
              </div>
              <p className="text-[11.5px] text-slate-600 dark:text-slate-400 leading-relaxed">{s.desc}</p>
            </div>
          ))}
        </div>
      )}

      {tab === 'roles' && (
        <Panel title="Role-Based Quick Guides & Delegation Boundaries" subtitle="All configured roles across React & ASP.NET Core Razor">
          <div className="overflow-x-auto">
            <table className="w-full text-xs text-left">
              <thead>
                <tr className="border-b border-slate-200 dark:border-slate-800 text-slate-500 uppercase text-[10.5px]">
                  <th className="py-2 pr-3">Role</th>
                  <th className="py-2 pr-3">Scope</th>
                  <th className="py-2 pr-3">Primary Menus</th>
                  <th className="py-2">Core Duties &amp; Delegation</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                {ROLE_GUIDES.map((r) => (
                  <tr key={r.role}>
                    <td className="py-2.5 pr-3 font-semibold text-slate-900 dark:text-slate-100 whitespace-nowrap">{r.role}</td>
                    <td className="py-2.5 pr-3 whitespace-nowrap"><span className="px-2 py-0.5 rounded bg-slate-100 dark:bg-slate-800 font-mono text-[10.5px]">{r.scope}</span></td>
                    <td className="py-2.5 pr-3 text-slate-600 dark:text-slate-300">{r.menus}</td>
                    <td className="py-2.5 text-slate-600 dark:text-slate-400">{r.duties}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
      )}

      {tab === 'scenarios' && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          {SCENARIOS.map((sc) => (
            <Panel key={sc.id} title={`Scenario ${sc.id}: ${sc.title}`} subtitle={`Actor: ${sc.role}`}>
              <div className="space-y-2 text-xs">
                <div className="rounded-lg bg-slate-50 dark:bg-[#0e151e] border border-slate-200 dark:border-slate-800 px-3 py-2 text-slate-700 dark:text-slate-300">
                  <strong>Flow &amp; Data:</strong> {sc.data}
                </div>
                <div className="text-emerald-700 dark:text-emerald-400">
                  <strong>Expected Result:</strong> {sc.result}
                </div>
              </div>
            </Panel>
          ))}
        </div>
      )}

      {tab === 'diagrams' && <WorkflowDiagrams />}

      {tab === 'audit' && (
        <div className="space-y-4">
          <Panel title="Implementation Status & Accuracy Audit (December 2026)" subtitle="Honest status across React Workspace and ASP.NET Core 11 Razor">
            <div className="overflow-x-auto">
              <table className="w-full text-xs text-left">
                <thead>
                  <tr className="border-b border-slate-200 dark:border-slate-800 text-slate-500 uppercase text-[10.5px]">
                    <th className="py-2 pr-3">Module / Item</th>
                    <th className="py-2 pr-3">React App</th>
                    <th className="py-2 pr-3">ASP.NET Razor</th>
                    <th className="py-2">Status Note</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                  {AUDIT_ROWS.map((row) => (
                    <tr key={row.item}>
                      <td className="py-2.5 pr-3 font-semibold text-slate-900 dark:text-slate-100">{row.item}</td>
                      <td className="py-2.5 pr-3 font-mono text-[11px]">{row.react}</td>
                      <td className="py-2.5 pr-3 font-mono text-[11px]">{row.razor}</td>
                      <td className="py-2.5 text-slate-600 dark:text-slate-400">{row.note}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </Panel>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <Panel title="Balanced Scorecard Scoring Formulas">
              <ul className="space-y-2 text-xs text-slate-600 dark:text-slate-300 leading-relaxed">
                <li><strong>Higher-Is-Better:</strong> min(Cap, Actual / Target × 100), floored to 0% below cutoff.</li>
                <li><strong>Lower-Is-Better:</strong> min(Cap, Target / max(Actual, ε) × 100).</li>
                <li><strong>Dual-Track Composite:</strong> 70% weighted KPI attainment + 30% calibrated 360° competency.</li>
              </ul>
            </Panel>
            <Panel title="Keyboard Shortcuts">
              <ul className="space-y-2 text-xs text-slate-600 dark:text-slate-300">
                <li><code className="font-mono font-semibold text-[#0f766e]">Ctrl / Cmd + K</code> — Global enterprise search</li>
                <li><code className="font-mono font-semibold text-[#0f766e]">Esc</code> — Dismiss open modal or popup</li>
                <li><code className="font-mono font-semibold text-[#0f766e]">Export PDF / CSV</code> — Available on dashboards &amp; data grids</li>
              </ul>
            </Panel>
          </div>
        </div>
      )}

      {tab === 'screenshots' && (
        <Panel title="Live Screenshot Library & Capture Checklist" subtitle="Capture at 1440×900 px in light mode with numbered #1e3a5f callout circles">
          <div className="overflow-x-auto">
            <table className="w-full text-xs text-left">
              <thead>
                <tr className="border-b border-slate-200 dark:border-slate-800 text-slate-500 uppercase text-[10.5px]">
                  <th className="py-2 pr-3">ID</th>
                  <th className="py-2 pr-3">Target Screen / Route</th>
                  <th className="py-2 pr-3">Role</th>
                  <th className="py-2 pr-3">Status</th>
                  <th className="py-2">Numbered Annotations</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                {SCREENSHOTS.map((ss) => (
                  <tr key={ss.id}>
                    <td className="py-2.5 pr-3 font-mono font-bold text-[#1e3a5f] dark:text-sky-400">{ss.id}</td>
                    <td className="py-2.5 pr-3 font-medium text-slate-900 dark:text-slate-100">{ss.screen}</td>
                    <td className="py-2.5 pr-3 whitespace-nowrap">{ss.role}</td>
                    <td className="py-2.5 pr-3 whitespace-nowrap">
                      <span className="px-2 py-0.5 rounded border border-amber-300 bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-300 dark:border-amber-700 font-mono text-[10.5px]">
                        CAPTURE PENDING
                      </span>
                    </td>
                    <td className="py-2.5 text-slate-600 dark:text-slate-400">{ss.notes}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
      )}
    </div>
  );
}
