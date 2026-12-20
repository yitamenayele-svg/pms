# EPMS / Balanced Scorecard — Phase 1 Assessment & Complete UI/UX Redesign Tracker

## 1. Architecture Summary
- **Backend**: ASP.NET Core 11 MVC (`EPMS.Web`), Clean/Layered Solution (`EPMS.Domain`, `EPMS.Application`, `EPMS.Infrastructure`, `EPMS.Web`, `EPMS.Tests`).
- **ORM / Database**: Entity Framework Core (`EpmsDbContext`) with SQL Server, immutable SHA-256 hash-chained `ScoreAuditTrail`, `ScorecardSnapshot` + `SnapshotKpiLine`, Quartz background jobs (`JOB-01..09`), and SignalR hub (`/hubs/epms`).
- **UI Stack**: Razor MVC Views (`.cshtml`) + DevExpress 26.1.6 (`DevExtreme.AspNet.Core`, `DevExtreme.AspNet.Data`, `DevExpress.AspNetCore.Reporting`) with vendored client assets (`dx.common.css`, `dx.light.css`, `dx.dark.css`, `jquery.min.js`, `dx.all.js`).
- **Multi-Language & RTL**: `en-US`, `am-ET` (Ethiopic), `ar-EG` (RTL) via `UiStrings`.

## 2. Critical Defects & Gaps Identified in Source Audit
1. **CSS Token & Class Mismatches**:
   - `Views/Dashboard/Executive.cshtml` references `.epms-risk-matrix`, `.band-low`, `.band-moderate`, `.band-high`, `.band-critical`, `.rm-score`, `.rm-count`, `.badge-green`, `.badge-amber`, `.badge-blue`, `.badge-red` — none defined in `site.css` (which used `.risk-matrix` and `.badge.green` instead).
   - `Views/Help/Index.cshtml`, `Views/Home/Shell.cshtml`, `Views/Scoring/Evaluations.cshtml` use `.epms-table` — missing from `site.css`.
2. **Client Runtime Crash (`openDetail`)**:
   - `wwwroot/js/site.js` `openDetail(title, build, width)` assumes `build` is a function `build(el)`, whereas `Views/Workflow/Inbox.cshtml` and `Views/Execution/EvidenceQueue.cshtml` pass an array `[{ label, value }]`, causing `TypeError: build is not a function`.
3. **Shell, Navigation & Theme Gaps**:
   - Light/Dark mode is server-only (`Appearance.Theme`) with incomplete dark styling and no instant topbar switcher.
   - Sidebar <900px forces collapsed groups open inside a 64px rail with no mobile off-canvas drawer or collapsed hover tooltips.
   - Topbar search shortcut (`Ctrl+K`) and notification popover preview are missing.
   - `epms.grid()` `remoteOperations` disables grouping/summary, `exportCsv` only exports the current visible page (20 rows), and `openCrud()` lacks read-only fields, field hints, and custom validation callbacks.
4. **Thin / Duplicative Module Screens**:
   - **Role Dashboards**: `Manager`, `Branch`, `Planning`, `Auditor` all replicate `Executive` boilerplate with no role-tailored charts, filters, or audit actions.
   - **Admin Area (18 screens)**: `Compensation`, `Compliance`, `Forms`, `Identity`, `Integrations`, `Jobs`, `Payroll`, `PeriodClose`, `Policies` are minimal 16–45 line generic scaffolds exposing raw GUIDs/JSON.
   - **Growth Area (17 screens)**: `CheckIns`, `Feedback`, `Okrs`, `Probation`, `Analytics`, `Succession`, `Surveys` are minimal 16–40 line scaffolds lacking KPI summaries, curated columns, visualizations, or workflow modals.
5. **Backend Scalability Bottlenecks (8,000+ Employee Scale)**:
   - `DataController.cs:173`: loads up to 100,000 `SnapshotId`s into memory via `.Take(100000).ToListAsync()`. Must become an SQL `IN (SELECT ...)` subquery expression.
   - `ApiCrud.cs:211-230`: `CountReferencesAsync` iterates `set.Cast<object>()` across every DbSet in memory. Must use server-side `IQueryable.Any`/`Count` expressions.
   - `ApiEnterprise.cs`: `ListRisks` (lines 337–339) and `ExecutiveSummary` (lines 1915, 1936) load full `KPIs`, `Employees`, and `WorkflowInstances` tables instead of filtering/aggregating in SQL.
   - Synchronous `.Count()` / `.ToList()` EF calls in `ApiOrgPlanning.Paged<T>`, `ApiCascadingExecution.ListActuals`, `ApiGrowth`, `ApiAdminGrowth`, `ApiWorkflowAdmin`, `ApiScoringPeople`.

## 3. Redesign Phase Tracker (Phases 1–11)
| Phase | Scope | Status |
|---|---|---|
| Phase 1 | Complete codebase audit, defect inventory, API/view map | Completed |
| Phase 2 | Enterprise design system tokens, light/dark themes, responsive grid/table/badge/matrix CSS, upgraded `site.js` factories | Completed |
| Phase 3 | Application shell (`_Layout.cshtml`, `Shell.cshtml`, `Error.cshtml`, `Account/*`) with breadcrumbs, theme toggle, mobile drawer, notifications popover, `Ctrl+K` search | Completed |
| Phase 4 | Executive & Role Dashboards (`Executive`, `Mine`, `Manager`, `Branch`, `Planning`, `Auditor`) | Completed |
| Phase 5–7 | Planning, Cascading & Cloning Wizard, Execution (`AnnualPlan`, `Tasks`, `Unplanned`, `Actuals`, `EvidenceQueue`, `EvidenceDetail`) | Completed |
| Phase 5–8 | Scoring (`Preview`, `UnitScorecard`, `EmployeeScorecard`, `Evaluations`, `Snapshots`, `Restatements`), People, Org, Workflow, Audit, Help | Completed |
| Phase 6 & 9 | Reports Centre (XtraReports `WebDocumentViewer` + PDFs), Analytics Explorer (`dxFilterBuilder` + `dxPivotGrid`), Admin (18 views) & Growth (17 views) | Completed |
| Phase 10 | EF Core async & SQL subquery performance optimization (`DataController`, `ApiCrud`, `ApiOrgPlanning`, `ApiEnterprise`, `ApiGrowth`, etc.) | Completed |
| Phase 11 | Static JS/HTML/route QA validation, Module Acceptance Report, Deliverable ZIP | Completed |

## 4. Verified Controller-to-View Binding Reference
- `DataController`: `/api/data/{entity}` (DevExtreme remote ops for 50+ entity aliases)
- `ApiOrgPlanning`: `/api/v1/org/*`, `/api/v1/employees*`, `/api/v1/cycles*`, `/api/v1/plans/*`, `/api/v1/perspectives*`, `/api/v1/objectives*`, `/api/v1/kpis*`
- `ApiCascadingExecution`: `/api/v1/cascading/*`, `/api/v1/tasks*`, `/api/v1/actuals*`, `/api/v1/evidence/*`
- `ApiScoringPeople`: `/api/v1/scoring/*`, `/api/v1/scorecards/*`, `/api/v1/consolidation/*`, `/api/v1/snapshots/*`, `/api/v1/competency/*`, `/api/v1/people/*`, `/api/v1/calibration/*`, `/api/v1/pips*`
- `ApiWorkflowAdmin`: `/api/v1/workflows/*`, `/api/v1/delegations*`, `/api/v1/notifications*`, `/api/v1/admin/*`, `/api/v1/integrations/*`, `/api/v1/reports/*`, `/api/v1/dashboards/executive`, `/api/v1/dashboards/mine`, `/api/v1/audit/*`
- `ApiEnterprise`: `/api/v1/themes*`, `/api/v1/initiatives*`, `/api/v1/action-plans*`, `/api/v1/risks*`, `/api/v1/assumptions*`, `/api/v1/hypotheses*`, `/api/v1/dashboards/executive/summary`, `/api/v1/dashboard-analytics`, `/api/v1/analytics/pivot/*`, `/api/v1/reports/pdf/*`, `/api/v1/search`, `/api/v1/lookups/{kind}`, `/api/v1/saved-views*`, `/api/v1/strategy-map-v2`, `/api/v1/strategy-tree`, `/api/v1/strategy-gantt`, `/api/v1/schedule-events`, `/api/v1/v4/*`
- `ApiGrowth` & `ApiAdminGrowth`: `/api/v1/feedback*`, `/api/v1/checkins*`, `/api/v1/surveys*`, `/api/v1/recognition*`, `/api/v1/okrs*`, `/api/v1/talent/*`, `/api/v1/probation*`, `/api/v1/form-templates*`, `/api/v1/ai-assist/*`, `/api/v1/analytics/*`, `/api/v1/compensation/*`, `/api/v1/payroll/*`, `/api/v1/report-builder/*`, `/api/v1/compliance/*`
- `ApiPerformanceUpgrade`: `/api/v1/performance/period-rollup`, `/api/v1/kpis/{id}/measurement-config`, `/api/v1/cycles/{id}/clone`, `/api/v1/performance/early-bonus/preview`
- `ApiSettings`: `/api/v1/settings*`
- `ApiCrud`: `/api/v1/crud/*`
