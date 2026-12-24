# EPMS Cascading Multi-Branch PMS — Deployment & Verification Runbook (Phases 1–6)

**Authoritative Application:** ASP.NET Core MVC / Razor Views + DevExtreme 26.1.6 (`/epms-project/`)  
**Target Scale:** 8,000+ employees across HQ, Directorates, Departments, Teams, and regional Branches  
**Database Engine:** Microsoft SQL Server (idempotent migrations `001`–`013`)

---

## 1. Prerequisites

- **.NET SDK** matching the solution target framework in `EPMS.sln`.
- **SQL Server** instance accessible from the host running `EPMS.Web`.
- **DevExpress / DevExtreme** licensed NuGet feed configured (for package restore of version `26.1.6`).
- **Optional external integrations** (configured via `appsettings.json`, environment variables, or `SystemPolicy` — never commit secrets to source control):
  - `ConnectionStrings:Agelgil` (primary) or `ConnectionStrings:EpmsDb` (fallback alias)
  - `Storage:Provider` = `Local` (default) or `S3`
  - `Authentication:OpenIdConnect:Enabled` = `false` (default local Identity) or `true` with `Authority` / `ClientId` / `ClientSecret`
  - `SystemPolicy` keys for outbound alerts: `Notify.Email.SmtpHost`, `Notify.Email.SmtpPort`, `Notify.Email.FromAddress`, `Notify.Email.UseSsl`, `Notify.Sms.GatewayUrl`, `Notifications.WebhookUrl`

---

## 2. Build & Test Commands (Run in a .NET SDK Environment)

```bash
cd epms-project
dotnet restore EPMS.sln
dotnet build EPMS.sln -c Release --no-restore
dotnet test tests/EPMS.Tests/EPMS.Tests.csproj -c Release --no-build
```

Unit test suites included across Phases 1–6:
- `OrgHierarchyValidatorTests.cs` (Phase 1 — unit/supervisor/position cycle detection, acting dates, cycle readiness)
- `StrategicPlanningGovernanceTests.cs` (Phase 2 — planning cycle state machine, period generation, BSC weight balance, SoD)
- `CascadingGovernanceTests.cs` (Phase 3 — allocation batches, reconciliation grouping, coverage reports, equal share balance)
- `ExecutionGovernanceTests.cs` (Phase 4 — actuals verification state machine, sign-aware RAG, evidence custody, task transitions)
- `ScoringGovernanceTests.cs` (Phase 5 — completeness gate, waivers, immutable restatements, calibration workflow, SHA-256 verification)
- `ExecutiveAnalyticsTests.cs` (Analytics & Reports — RAG distribution, tie-aware unit ranking, trend deltas, `RPT-01..12` validation)
- `Phase6OperationsGovernanceTests.cs` (Phase 6 — KPI alert tolerance rules, PIP lifecycle/override, action progress, readiness scoring)

---

## 3. Database Migration Sequence (`001`–`013`)

`DatabaseMigrator.ApplyAsync` runs idempotent SQL scripts automatically at startup when `Epms:AutoCreateDatabase=true`.  
For controlled production deployments, set `Epms:AutoCreateDatabase=false` and apply scripts strictly in numeric order:

1. `001_initial_schema.sql` — Core tables
2. `002_growth_and_enterprise.sql` — Enterprise & HR extensions
3. `003_v3_gap_tables.sql` — Audit, reporting, close & notification dispatch tables
4. `004_indexes_constraints_views.sql` — Baseline FK constraints & indexes
5. `005_cloning_and_risk_kpi_links.sql` — Cloning lineage & risk-KPI links
6. `006_enterprise_v4_schema_enhancements.sql` — Alert rules, strategy maps & v4 enhancements
7. `007_perspective_classification_uniqueness.sql` — Canonical BSC perspective validation
8. `008_phase1_org_hierarchy_rbac.sql` — Company/Branch/Unit/Position/Assignment constraints & 8k-scale indexes
9. `009_phase2_strategic_planning_governance.sql` — Cycle/Period/Perspective/Objective/KPI workflow columns & checks
10. `010_phase3_cascading_governance.sql` — Cascading link governance columns, self-link check & indexes
11. `011_phase4_execution_evidence_verification.sql` — Evidence review metadata, actual constraints & custody indexes
12. `012_phase5_scoring_calibration_close.sql` — Calibration review/lock columns, snapshot range checks & lineage indexes
13. `013_phase6_alerts_pips_readiness.sql` — PIP closure outcomes/actions, alert thresholds & operational observability indexes

All scripts `008`–`013` are **additive, idempotent, and `GO`-free**.

---

## 4. 7-Tier Security Roles (Separated from Organizational Positions)

System security roles control **authorization**, while `JobPosition` records describe **org-chart placement**:
- `SystemAdmin`, `HrOfficer`, `DirectorGeneral`, `DeputyDG`, `PlanningDirector`, `BranchManager`, `Director`, `DepartmentHead`, `TeamLeader`, `Manager` (legacy alias), `Employee`, `Auditor`.

All 14 named authorization policies in `EpmsPolicies` are registered in `Program.cs`. Users may hold multiple org-scoped role grants via `RoleScopeAssignment`.

---

## 5. Post-Deployment Smoke-Test Checklist

1. **Health & Readiness:** Hit `GET /health` (expect `Healthy`) and open `/Admin/Readiness` (verify gauge loads, zero `FAIL` blockers, and `JOB-01..09` table renders).
2. **Phase 1 — Org Setup:** Open `/Org/Setup`, complete readiness checks, confirm zero circular reporting/unit/position loops in Integrity Report.
3. **Phase 2 — Strategic Planning:** Open `/Planning/Cycles`, generate periods, seed 4 BSC perspectives, confirm `Balance & Readiness` sums to 100%.
4. **Phase 3 — Cascading & Drafts:** Open `/Cascading/Workbench`, save a multi-row draft, reopen in `/Cascading/Drafts`, verify `/Cascading/Completeness` reconciliation & coverage tabs.
5. **Phase 4 — Execution & Evidence:** Open `/Execution/Actuals`, submit an actual, verify in `/Execution/EvidenceQueue`, confirm SoD blocks self-verification.
6. **Phase 5 — Scoring & Close:** Open `/Scoring/UnitScorecard`, review Period Close Readiness, check `/Scoring/Snapshots` SHA-256 chain integrity, verify `/People/Calibration` workflow & adjustments grid.
7. **Executive Dashboards & Reports:** Open `/Reports/ExecutiveScorecards` (gauges, RAG doughnut, perspective bar, trend combo, branch ranking drawer, CSV/PDF board pack) and preview/download a report in `/Reports/Centre`.
8. **Phase 6 — Alerts, Notifications & PIPs:** Open `/Workflow/Alerts`, run a dry breach scan, test tolerance policy save, escalate a breached KPI to a PIP, track progress & justified closure in `/People/Pips`, and confirm **Mark All Read** in `/Workflow/Notifications`.

---

## 6. Pending Governance Gate — Removal Candidates Register

**No modules, database tables, controllers, services, APIs, or views have been deleted.**  
Review the **Removal vs. Hide/Retain Register** in `pms_architecture_review.md` before authorizing cleanup of legacy duplicate pages, stray prototype files inside `epms-project/src/`, or raw `CrudManager` write access.
