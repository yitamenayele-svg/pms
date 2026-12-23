# EPMS (Enterprise Performance Management System) — Complete User Guide

**Organization:** Ethiopian Pharmaceuticals Supply Service (EPSS)  
**Edition:** v2.0 Enterprise Edition (React Workspace + ASP.NET Core 11 Razor Parity)  
**Date:** December 2026  
**Screenshot Status:** `[CAPTURE PENDING — Live Screenshot Requested]` — Headless browser tooling (Playwright/Chromium) is unavailable in the build environment. Per documentation standards, **no screenshots are fabricated**. Every module and procedure below includes a numbered annotation blueprint and capture target in **Section 15 (Screenshot Library & Capture Checklist)**.

---

## Table of Contents

1. Executive Introduction & Platform Overview
2. System Architecture & Organizational Levels (5 Tiers)
3. Getting Started, Navigation & Keyboard Shortcuts
4. Role-Based User Guides & Permission Matrix
5. Balanced Scorecard Perspective Classification & Duplicate Prevention
6. Strategic Planning & Plan Designer
7. Cascading, Cloning & Alignment Workflows
8. Execution Management: Annual Plans, Tasks, Actuals & Evidence
9. Scoring Engine, Snapshots, Evaluations & Restatements
10. Executive Dashboard, Multi-Year Trends & Seamless Drilldown
11. Talent Management, Calibration, Competency 360 & PIPs
12. End-to-End Practical Scenarios (Scenarios 1–7)
13. Administrator Guide: Enterprise Sync, Outbox, Jobs & Security
14. Troubleshooting, FAQ & Implementation Accuracy Audit
15. Screenshot Library, Annotation Guides & Capture Checklist

---

## 1. Executive Introduction & Platform Overview

The **Enterprise Performance Management System (EPMS)** is EPSS's unified Balanced Scorecard (BSC) platform spanning strategic planning, multi-tier cascading, operational execution, evidence-backed actuals tracking, automated weighted scoring, formal period evaluations, calibration, executive reporting, and immutable audit governance.

### Core Integrity Principles
- **No Silent Zero-Filling:** Unreported KPIs remain explicitly flagged as `NOT_REPORTED`. Provisional score, conservative floor score, and completeness percentage are always displayed side-by-side before finalization.
- **Mandatory BSC Perspective Governance:** Every Strategic Objective and KPI must belong to exactly one canonical perspective (`Financial`, `Customer`, `Internal Business Processes`, or `Learning and Growth`). Cross-perspective cascading and duplicate entries within the same perspective are blocked at both UI and server layers.
- **Audit-Grade Custody:** Evidence uploads carry SHA-256 hashes, score changes and quarter variance commentaries persist in `ScoreAuditTrails`, and HR/ERP synchronizations run idempotently via `SyncBatchReports`.

---

## 2. System Architecture & Organizational Levels (5 Tiers)

EPMS models EPSS across five hierarchical performance tiers:

| Tier | Organizational Level | Representative EPSS Example | Primary Planning & Scoring Focus |
| :--- | :--- | :--- | :--- |
| **1** | **Enterprise / Organization** | Ethiopian Pharmaceuticals Supply Service (HQ) | 4 BSC Perspectives, Enterprise Objectives, Master KPIs, Fiscal Cycles |
| **2** | **Directorate / Department** | Procurement & Tender Directorate, Quantification & Forecasting | Cascaded Strategic Objectives, Contribution Weights, Directorate Scorecards |
| **3** | **Division / Unit / Hub** | Addis Ababa Central Hub, Mekelle Regional Hub, Hawassa Hub | Regional Operational Targets, Cold Chain / Fill-Rate Actuals, Evidence Verification |
| **4** | **Team** | Cold Chain Maintenance Team, Tender Evaluation Committee | Action Plans, Operational Tasks, Team-Level Progress Tracking |
| **5** | **Individual Employee** | Senior Supply Chain Officer (`EMP-1042`) | Individual Performance Contracts, Evidence Submission, 360 Feedback, PIPs |

### Diagram A: Organizational Hierarchy

```mermaid
graph TD
  T1["Tier 1: Enterprise / Organization<br/>(EPSS Headquarters)"]
  T2A["Tier 2: Procurement & Tender Directorate"]
  T2B["Tier 2: Distribution & Fleet Directorate"]
  T2C["Tier 2: Finance & Grant Management"]
  T3A["Tier 3: Addis Ababa Central Hub"]
  T3B["Tier 3: Mekelle Regional Hub"]
  T3C["Tier 3: Hawassa Regional Hub"]
  T4A["Tier 4: Cold Chain & Storage Team"]
  T4B["Tier 4: Tender Evaluation Team"]
  T5A["Tier 5: Individual Employee<br/>(Performance Contract & KPIs)"]
  T5B["Tier 5: Individual Employee<br/>(Evidence & Self-Evaluation)"]

  T1 --> T2A
  T1 --> T2B
  T1 --> T2C
  T2B --> T3A
  T2B --> T3B
  T2B --> T3C
  T3A --> T4A
  T2A --> T4B
  T4A --> T5A
  T4B --> T5B
```

---

## 3. Getting Started, Navigation & Keyboard Shortcuts

### Dual-Client Availability
- **Interactive React Workspace:** Fast single-page workspace featuring live charts, inline duplicate prevention, seamless Executive-to-Employee drilldown, vector PDF export, and this interactive User Guide (`help-docs`).
- **ASP.NET Core 11 Razor Solution (`/epms-project/`):** Enterprise MVC application powered by DevExpress 26.1.6 (DevExtreme & XtraReports), Entity Framework Core 11, SQL Server, and Quartz.NET scheduled jobs.

### Keyboard Shortcuts
| Shortcut | Action |
| :--- | :--- |
| `Ctrl + K` / `Cmd + K` | Focus global enterprise search (Employees, Units, Objectives, KPIs) |
| `Enter` | Open highlighted search suggestion or grid row detail |
| `Esc` | Close active popup, modal dialog, or search dropdown without saving |
| `Page Up / Page Down` | Navigate server-paged DevExtreme data grids |

---

## 4. Role-Based User Guides & Permission Matrix

> **Note on Role Mapping:** Configured roles in the live React and Razor platforms are `SystemAdmin`, `DirectorGeneral`, `PlanningDirector`, `BranchManager`, `Manager`, `HrOfficer`, and `Auditor`. Enterprise requirements mentioning **Super Administrator** map to `SystemAdmin` (full platform/policy authority), **Reviewer / Approver** duties are shared across `DirectorGeneral`, `BranchManager`, `Manager`, and `Auditor` (read-only audit verification), and **Employee** self-service corresponds to `SELF`-scoped access (`My Dashboard`, `Employee Scorecard`, `Actuals Entry`, `Tasks`, `Evidence Queue`).

### 4.1 Role & Permission Matrix

| Capability | SystemAdmin / Super Admin | DirectorGeneral (Executive) | PlanningDirector | BranchManager (Dir./Hub Head) | Manager (Team Leader) | HrOfficer | Auditor (Reviewer) | Employee (Self-Service) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| Executive Dashboard & Drilldown | Enterprise | Enterprise | Enterprise | Hub-Scoped | Team-Scoped | People Scope | Enterprise (RO) | Self Only |
| Configure Cycles & Perspectives | Full | Approve | Full | View | View | View | View | View |
| Create Objectives & KPIs | Full | Approve | Full | Hub Cascade | Team Suggest | View | View | None |
| Cascade & Clone Objectives | Full | Full | Full | Within Hub | Within Team | View | View | None |
| Enter Actuals & Upload Evidence | Full | View | View | Hub Units | Team Members | View | Verify RO | Own KPIs |
| Approve Submissions & Evidence | Full | Final | Strategy | Hub Level | Team Level | HR Only | Audit Flag | None |
| Calibration & Competency 360 | Full | Final | View | Hub Input | Team Input | Full | View RO | Self Input |
| Integrations & Sync (`/Admin/Integrations`) | Full | View | None | None | None | HR Sync | Audit View | None |
| Score Audit Trail | Full | View | View | None | None | None | Full RO | Own Trail |

### 4.2 Role-by-Role Quick Guides

#### System Administrator (including Super Administrator responsibilities)
- **Dashboard & Menus:** Access to all navigation groups including **Administration** (`/Admin/Integrations`, Roles & Permissions, Audit Trail, Policy Guards).
- **Permissions & Restrictions:** Sole authority to toggle external HR/ERP connectors, trigger governed sync batches, configure role policies, and run Quartz administrative jobs. Must preserve separation of duties by avoiding approving own personal performance submissions.
- **Key Activities:** Manage `IntegrationRegistries`, inspect `SyncBatchReports` and `TransactionalOutboxes`, verify backup/retention compliance, audit role assignments.
- **Delegation & Approvals:** Can override stuck workflow items under audited emergency protocol; standard approvals remain routed to line managers.
- **Reports:** Full export and audit log access across all 5 tiers.

#### Executive Management / Director General (`DirectorGeneral`)
- **Dashboard & Menus:** Executive Dashboard, Balanced Scorecard Perspectives, Multi-Year Trends, Risk Heatmap, Calibration Board, Snapshots & Finalization.
- **Permissions & Restrictions:** Enterprise-wide read and executive approval scope. Cannot alter raw historical audit trail rows.
- **Key Activities:** Monitor enterprise index, click perspectives/hubs to drill down to individual employee scorecards, log quarter variance commentary, approve final period lock.
- **Delegation:** Can delegate approval authority to `PlanningDirector` or Deputy Director General during travel windows with start/end dates.
- **Reports:** Executive PDF export (including vector perspective trend charts and KPI variance matrix), XtraReports executive packs.

#### Planning Director (`PlanningDirector`)
- **Dashboard & Menus:** Planning Directorate Dashboard, Strategic Plan Designer, Cycles & Plans, BSC Perspectives, Objectives, KPI Catalogue, Cascading Workbench, Strategy Map.
- **Permissions & Restrictions:** Full CRUD over strategic definitions inside open planning cycles; cannot modify locked historical snapshots without initiating a formal Restatement.
- **Key Activities:** Enforce 100% perspective weight sums, eliminate duplicate objectives/KPIs, validate parent-child cascade completeness, review directorate alignment.
- **Delegation & Approvals:** Approves strategic alignment changes and cycle configuration updates.
- **Reports:** Alignment completeness reports, Strategy Map exports, KPI Catalogue audits.

#### Directorate / Department / Hub Head (`BranchManager`)
- **Dashboard & Menus:** Branch Dashboard, Hub Scorecard, Cascading Workbench (scoped to hub subtree), Evidence Queue, Approvals Inbox, Calibration input.
- **Permissions & Restrictions:** Strictly restricted to own hub/directorate subtree (`OrgPathPrefix` enforced in server APIs and `HUB` scope in React drilldown).
- **Key Activities:** Receive cascaded organizational objectives, break down targets across divisions/teams, verify hub evidence submissions, submit hub variance commentary.
- **Delegation:** May delegate evidence review to an assigned deputy or Team Leader within the same hub only.
- **Reports:** Hub KPI variance matrix, hub completeness tracker, staff attainment breakdown.

#### Team Leader (`Manager`)
- **Dashboard & Menus:** Manager Dashboard, Operational Tasks, Annual Plan, Actuals Entry, Evidence Queue, Team Evaluations, Continuous Check-Ins.
- **Permissions & Restrictions:** Scoped to direct team and assigned child units; cannot edit enterprise-level KPI formulas or weights.
- **Key Activities:** Assign team KPIs/tasks, track milestone completion, coach team members, review uploaded evidence, submit team evaluations.
- **Delegation:** May delegate operational task follow-ups strictly to subordinates within the reporting line (validated against hierarchy).
- **Reports:** Team task burndown, individual attainment summary.

#### Employee (Self-Service Tier)
- **Dashboard & Menus:** My Dashboard, Employee Scorecard, Tasks, Actuals Entry (own KPIs), Evidence Upload, Check-Ins, Learning & Development.
- **Permissions & Restrictions:** `SELF` scope only — cannot view peers' confidential ratings, calibration adjustments, or other hubs' scorecards.
- **Key Activities:** Review signed performance contract, enter periodic actuals, attach SHA-256-verified evidence files, submit progress notes, respond to manager feedback.
- **Delegation:** Cannot delegate personal KPI accountability or self-evaluation submission.
- **Reports:** Personal scorecard PDF and historical period attainment summary.

#### Performance Management / HR Officer (`HrOfficer`)
- **Dashboard & Menus:** Competency 360, Improvement Plans (PIP), Continuous Performance Hub, Learning & Surveys, Talent/9-Box Analytics, HR Integration Sync.
- **Permissions & Restrictions:** Broad people-data visibility for talent/PIP processes; cannot modify strategic financial weights or finalized scorecard formulas.
- **Key Activities:** Launch 360 competency rounds, administer PIPs for under-threshold staff, synchronize HR master data (employees, grades, unit assignments), facilitate calibration committees.
- **Delegation:** May co-assign PIP tracking to designated HR business partners.
- **Reports:** Competency distribution, PIP status tracking, workforce readiness metrics.

#### Internal Auditor / Reviewer (`Auditor`)
- **Dashboard & Menus:** Internal Auditor Dashboard, Score Audit Trail, Evidence Integrity Queue, Reports Centre, Enterprise Drilldown (read-only).
- **Permissions & Restrictions:** Strictly read-only across performance records; cannot create, edit, or approve KPIs or actuals.
- **Key Activities:** Inspect SHA-256 evidence hashes, flag anomalies/gaming patterns, review restatement justifications, verify policy compliance and quarter commentary trails.
- **Delegation:** Not permitted to delegate audit sign-offs outside designated Internal Audit staff.
- **Reports:** Hash-chained audit log exports, completeness exception logs, breach/variance reports.

---

## 5. Balanced Scorecard Perspective Classification & Duplicate Prevention

All Strategic Objectives and KPIs enforce strict canonical classification:

| Canonical Code | Official Label | Typical EPSS Focus |
| :--- | :--- | :--- |
| `FINANCIAL` | **Financial** | Fund utilization, cost recovery, revolving drug fund liquidity, audit compliance |
| `CUSTOMER` | **Customer** | Essential medicine availability, health facility satisfaction, order fill rate |
| `INTERNAL_PROCESS` | **Internal Business Processes** | Procurement lead time, warehouse accuracy, cold-chain integrity, fleet delivery SLA |
| `LEARNING_GROWTH` | **Learning and Growth** | Staff competency index, ERP/EPMS adoption, training completion, succession readiness |

### Enforcement Rules (UI + Server)
1. **Mandatory Selection:** Forms cannot save an Objective or KPI without selecting one of the 4 canonical perspectives.
2. **Perspective-Scoped Filtering:** Choosing `Internal Business Processes` filters dropdowns and parent pickers strictly to Internal Business Processes objectives/KPIs.
3. **Real-Time Duplicate Detection:** The live duplicate banner checks normalized codes, exact titles, and fuzzy token overlap inside the same perspective, prompting users to **Reuse Existing Objective/KPI** in one click rather than creating duplicates.
4. **Cascade Perspective Preservation:** Cascading an objective or KPI locks the child record to its parent's canonical perspective; cross-perspective mismatches are blocked in both `GoalAlignmentCascadeBoard` and `ApiOrgPlanning` / `ApiCrud` (`PerspectiveClassificationValidator.cs`).

---

## 6. Strategic Planning & Plan Designer

1. Navigate to **Strategy & Alignment → Strategic Plan Designer** (`/Planning/Designer`).
2. Select the active **Planning Cycle** (e.g., `FY2025-26-BSC`, Ethiopian Fiscal Year 2018 EFY).
3. Verify the **Perspective Weight Audit** sums to **100%**.
4. Create Strategic Objectives under their canonical perspective with owner unit, weight, and target status.
5. Attach measurable KPIs specifying baseline, target, unit (`%`, `Days`, `ETB`, `Count`), direction (`HIGHER_IS_BETTER` / `LOWER_IS_BETTER`), formula version, and frequency.
6. Run the integrated **Validation Tree Audit** in the Settings/Status strip to confirm zero orphan KPIs, zero perspective mismatches, and zero duplicates before publishing.

---

## 7. Cascading, Cloning & Alignment Workflows

### Diagram B: 5-Tier Cascading & Contribution Alignment

```mermaid
flowchart LR
  P["BSC Perspective<br/>(e.g., Customer - 30%)"]
  O1["Tier 1 Enterprise Obj<br/>OBJ-CUS-01: 95% Medicine Availability"]
  O2["Tier 2 Directorate Obj<br/>DIR-PROC: Reduce Tender Lead Time"]
  O3["Tier 3 Hub Obj<br/>HUB-AA: 96% Order Fill Rate"]
  O4["Tier 4 Team Obj<br/>TEAM-CC: 99% Cold Chain Uptime"]
  O5["Tier 5 Employee KPI<br/>EMP-1042: Weekly Temp Log Compliance"]

  P --> O1 --> O2 --> O3 --> O4 --> O5
```

- **Cloning Safeguard:** Use **Cascading & Clone Workbench** (`/Cascading/Workbench`) to copy structures across hubs while preserving `PerspectiveCode` and `ParentObjectiveId` traceability.
- **Reconciliation Gate:** Check **Completeness & Reconciliation** (`/Cascading/Completeness`) to ensure every cascaded child weight rolls up cleanly to 100% of its parent allocation.

---

## 8. Execution Management: Annual Plans, Tasks, Actuals & Evidence

- **Annual Plan (`/Execution/AnnualPlan`):** Breaks annual targets into Q1–Q4 and monthly milestones.
- **Operational Tasks (`/Execution/Tasks`):** Tracks deliverables with due dates, assignees, and SLA escalation badges.
- **Unplanned Work (`/Execution/Unplanned`):** Captures emergency health responses (e.g., epidemic supply surges) separately from baseline contract KPIs so strategic integrity stays transparent.
- **Actuals Entry (`/Execution/Actuals`):** Supports batch entry with variance note capture and automatic threshold evaluation.
- **Evidence Queue (`/Execution/EvidenceQueue`):** Every uploaded PDF/spreadsheet/photo is hashed (`SHA-256`) and routed to the supervisor queue for Approve / Return / Reject disposition.

---

## 9. Scoring Engine, Snapshots, Evaluations & Restatements

### Diagram C: Performance Evaluation & Approval Workflow

```mermaid
flowchart TD
  A["Draft Actuals & Evidence Upload"] --> B["Automated Formula Scoring & Threshold Check"]
  B --> C{"Supervisor Evidence Review"}
  C -->|Returned| A
  C -->|Approved| D["Provisional Unit & Employee Scorecard"]
  D --> E["Completeness Gate Check<br/>(No silent zero-fill)"]
  E --> F["Calibration Board Moderation"]
  F --> G["Formal Period Evaluation & Sign-Off"]
  G --> H["Immutable Snapshot Finalization"]
  H -.->|Approved Correction Only| I["Audited Restatement Chain"]
```

- **Snapshot Finalization (`/Scoring/Snapshots`):** Locks scores for executive reporting and records immutable history.
- **Restatements (`/Scoring/Restatements`):** Any post-close correction requires documented justification, executive sign-off, and creates a linked restatement record (`SupersedesActualId`) without deleting original values.

---

## 10. Executive Dashboard, Multi-Year Trends & Seamless Drilldown

1. Open **Executive Dashboard** (`dashboard-executive` / `/Dashboard/Executive`).
2. Review overall index, completeness %, perspective gauges, and unit comparison bars.
3. Click any **Drill into Perspective →** pill (e.g., `Financial 88.4% →`) or **Drill to Hub →** button (e.g., `ADD-HUB →`) to jump straight into **BSC Perspectives** pre-filtered to that exact context.
4. Use **Historical Performance Trends** to toggle between `Line`, `Area`, `Bar`, `Variance`, and `Multi-Year (2016–2018 EFY)` views.
5. Click any chart quarter to log **Quarter Variance Commentary** (persisted locally in React `localStorage` and audit-persisted in `ScoreAuditTrails` in ASP.NET Core Razor).
6. Click **Export Trend PDF** or **Executive PDF** to generate vector PDF reports with embedded perspective trend charts and KPI variance matrices.
7. In the 3-column **Executive Drilldown** panel, click any **Employee Card** to open the **Employee Scorecard Detail Modal** showing grade, overall vs. perspective-adjusted score, contact info, and aligned KPIs. Use **← Executive Dashboard** at any time to return seamlessly.

---

## 11. Talent Management, Calibration, Competency 360 & PIPs

- **Competency 360 (`/People/Competency`):** Combines supervisor, peer, and self behavioral ratings alongside quantitative KPI scores.
- **Calibration Board (`/People/Calibration`):** Compares rating distributions across directorates and hubs to prevent grade inflation or leniency bias.
- **Improvement Plans (PIP) (`/People/Pips`):** Automatically or manually tracks structured coaching plans, milestones, and follow-up review dates for below-threshold evaluations.
- **Continuous Performance Hub & 9-Box (`/Growth/CheckIns`, `/Growth/NineBox`):** Links regular 1-on-1 check-ins, development plans, and succession bench readiness.

---

## 12. End-to-End Practical Scenarios (Scenarios 1–7)

### Scenario 1: Enterprise Strategic Planning
- **Actor:** `PlanningDirector` (approved by `DirectorGeneral`)
- **Steps:**
  1. Open `FY2025-26-BSC` cycle (`2018 EFY`). Confirm 4 perspective weights: Financial `20%`, Customer `30%`, Internal Business Processes `30%`, Learning and Growth `20%`.
  2. Create Objective `OBJ-CUS-01`: *"Ensure 95% essential medicine availability across federal and regional hospitals"* under `Customer`.
  3. Test duplicate prevention by typing *"essential medicine availability"* — verify warning banner suggests reusing `OBJ-CUS-01`.
  4. Attach KPI `KPI-CUS-01` (`Essential Medicine Availability Rate`, Unit `%`, Baseline `84%`, Target `95%`, Weight `40%`, Direction `HIGHER_IS_BETTER`).
  5. Configure Strategic Initiative `INIT-2026-04`: *Framework Agreement Expansion* with Q1–Q4 milestones.
- **Expected Result:** Plan Validation Audit returns `0` perspective mismatches, `0` duplicate warnings, `100%` weight total.

### Scenario 2: Cascading Objectives (5 Tiers)
- **Actor:** `PlanningDirector` → `BranchManager` → `Manager`
- **Steps:**
  1. From `OBJ-CUS-01` (`Customer`), cascade to Procurement Directorate (`OBJ-DIR-CUS-01`: *"Reduce stock-out duration to < 7 days"*). Perspective remains locked to `Customer`.
  2. Cascade from Directorate to **Addis Ababa Central Hub** (`HUB-AA-CUS-01`: *"Achieve 96% regional order fill rate"*).
  3. Cascade to **Order Fulfillment Team** and assign individual KPI to Officer `EMP-1042` (*"Process emergency requisitions within 24 hours"*).
  4. Open **Completeness & Reconciliation** to confirm child weights equal `100%`.
- **Expected Result:** Full parent-child traceability maintained across all 5 tiers with identical canonical perspective.

### Scenario 3: Team Leader Management & Hierarchy Delegation
- **Actor:** `Manager` (Cold Chain Team Leader)
- **Steps:**
  1. Create team-level operational task *"Complete weekly vaccine fridge temperature audit across 4 bays"*.
  2. Assign KPI contribution targets to 3 team members totaling `100%`.
  3. Temporarily delegate approval review rights during annual leave to senior officer inside the same team hierarchy (system validates target is within subordinate/peer allowed scope).
  4. Review weekly submissions and return 1 entry lacking signed sensor log PDF.
- **Expected Result:** Delegation record logged with start/end dates; returned submission stays `PENDING` until valid evidence is attached.

### Diagram D: Delegation Hierarchy Validation

```mermaid
flowchart TD
  REQ["Delegation Request Submitted"] --> V1{"Active Employment &<br/>Valid Date Range?"}
  V1 -->|No| REJ1["Reject: Invalid Dates / Inactive User"]
  V1 -->|Yes| V2{"No Self-Delegation &<br/>No Circular Chain?"}
  V2 -->|No| REJ2["Reject: Circular / Self Delegation"]
  V2 -->|Yes| V3{"Target Within Authorized<br/>Org Subtree Scope?"}
  V3 -->|No| REJ3["Reject: Cross-Unit Scope Violation"]
  V3 -->|Yes| OK["Approve & Audit-Log Delegation<br/>(Active Until EndDateUtc)"]
```

### Scenario 4: Employee Performance Management
- **Actor:** Employee (`hagos.g@epss.gov.et`, `EMP-2018`, Mekelle Regional Hub)
- **Steps:**
  1. Log into **My Dashboard** (`SELF` scope) and open **Employee Scorecard**.
  2. Enter Q2 actual `93.5%` for `Order Fill Rate` (Target `95%`).
  3. Upload signed warehouse dispatch summary (`Q2_Dispatch_Log.pdf`); system computes SHA-256 checksum.
  4. Add progress note explaining 2-day customs delay and submit for manager review.
  5. Respond to manager coaching feedback in **Check-Ins**.
- **Expected Result:** Record transitions `DRAFT → SUBMITTED`; evidence badge shows verified hash; provisional score updates once approved.

### Scenario 5: Performance Monitoring, Variance Analysis & Drilldown
- **Actor:** `DirectorGeneral`
- **Steps:**
  1. Open **Executive Dashboard**; spot `Internal Business Processes` below target (`79.8%` vs `85.0%`).
  2. Click `Internal →` quick-drill button to jump directly to `planning-perspectives` filtered to Internal Business Processes.
  3. Toggle chart to **Multi-Year (2016–2018 EFY)** and click **Q2** to record variance commentary: *"Port clearance bottleneck impacted lead time; mitigation via pre-shipment clearance initiated."*
  4. Click **Addis Ababa Central Hub** → click `EMP-1042` card to inspect the **Employee Scorecard Detail Modal**.
  5. Click **Export Trend PDF** to produce the board pack annex.
- **Expected Result:** Variance commentary is saved; downloadable vector PDF includes chart, commentary, and KPI attainment metrics.

### Scenario 6: Formal Evaluation, Calibration & Finalization
- **Actor:** `Manager` → `HrOfficer` → `DirectorGeneral`
- **Steps:**
  1. Confirm completeness gate reports `100%` (no `NOT_REPORTED` KPIs left unreviewed).
  2. Submit period evaluations with supervisor ratings and 360 competency scores.
  3. Open **Calibration Board** to review distribution across hubs and apply justified moderation adjustment (with audit reason).
  4. `DirectorGeneral` locks final snapshot in **Snapshots & Finalization**.
- **Expected Result:** Snapshot becomes immutable; any future adjustment requires an audited **Restatement**.

### Scenario 7: Enterprise Server Synchronization & Audit Review
- **Actor:** `SystemAdmin` / `HrOfficer` + `Auditor`
- **Steps:**
  1. Open **Administration → Integrations** (`/Admin/Integrations`).
  2. Inspect **Connectors Enabled**, **Outbox Health**, **Pending**, and **Failed** counters.
  3. Trigger a manual **HR Master-Data Sync** batch (idempotent JSON upsert via `api/v1/enterprise-sync/trigger`).
  4. Review the resulting `SyncBatchReport` row (`Accepted`, `Rejected`, `Status`).
  5. `Auditor` verifies the `INTEGRATION_TOGGLED` / `ENTERPRISE_SYNC_HR_TRIGGERED` audit records in `/Audit/ScoreTrail`.
- **Expected Result:** Connector `LastSyncAtUtc` and `LastSyncStatus` update; audit trail captures actor, timestamp, and record summary.

---

## 13. Administrator Guide: Enterprise Sync, Outbox, Jobs & Security

### Newly Scaffolded Enterprise Sync Console (`/Admin/Integrations`)
- **MVC Controller:** `EPMS.Web/Controllers/AdminController.cs` (`Integrations`, `Sync`)
- **REST API:** `EPMS.Web/Controllers/Api/ApiEnterpriseSync.cs` (`[Authorize(Policy = EpmsPolicies.IntegrationsManage)]`)
  - `GET /api/v1/enterprise-sync/status` — Returns connector registry, latest 10 `SyncBatchReports`, and `TransactionalOutboxes` queue health (`HEALTHY`, `BUSY`, `DEGRADED`).
  - `GET /api/v1/enterprise-sync/batches?take=50` — Historical batch log.
  - `POST /api/v1/enterprise-sync/connectors/{integrationId}/toggle` — Enables/disables connector with audit trail entry.
  - `POST /api/v1/enterprise-sync/trigger` — Executes `IntegrationSyncService.HrSyncAsync` or `ErpActualsAsync`, updates connector status, and logs audit event.

### Scheduled Background Jobs (`JOB-01` – `JOB-09`)
| Job Code | Name | Purpose |
| :--- | :--- | :--- |
| `JOB-01` | Enterprise Consolidation Engine | Recomputes bottom-up unit and enterprise scorecards |
| `JOB-02` | Overdue Task & SLA Escalation Sweep | Sends overdue notifications and escalation alerts |
| `JOB-03` | Evidence Integrity Verifier | Re-hashes stored files to detect tampering |
| `JOB-04` | Anomaly & Gaming Pattern Detector | Flags suspicious score spikes or mass edits |
| `JOB-05` | Auto-PIP Trigger | Opens draft PIPs for consecutive below-threshold scores |
| `JOB-06` | HR & ERP Idempotent Sync | Pulls scheduled records from enabled registries |
| `JOB-07` | Transactional Outbox Dispatcher | Publishes queued domain events with retry tracking |
| `JOB-08` | Retention & WORM Archive Sweep | Applies legal holds and archival rules |
| `JOB-09` | Report Subscription Runner | Generates and distributes scheduled reports |

---

## 14. Troubleshooting, FAQ & Implementation Accuracy Audit

### Common Troubleshooting & FAQ
- **Q: Why is the "Create KPI" button disabled in Plan Designer?**  
  A: Every KPI must belong to a valid parent Strategic Objective in the same canonical BSC perspective. Select a matching parent objective to enable creation.
- **Q: Why don't I see all Regional Hubs in the Perspective Drilldown?**  
  A: Role-based scoping is active. `BranchManager` sees only their assigned hub (`HUB` scope) and `Manager`/staff see their own unit/record (`SELF` scope).
- **Q: Why did a sync trigger return HTTP 409 Conflict?**  
  A: The selected connector is currently disabled in `IntegrationRegistries`. Toggle it to `ENABLED` first.
- **Q: Why does a finalized scorecard show `NOT_REPORTED` instead of `0%`?**  
  A: EPMS prohibits silent zero-filling to protect scoring fairness and highlight missing evidence before finalization.

### Implementation Status & Accuracy Audit (December 2026)

| Module / Capability | React Workspace | ASP.NET Core Razor (`/epms-project/`) | Status Notes |
| :--- | :---: | :---: | :--- |
| Executive Dashboard & Seamless Drilldown | Implemented | Implemented | React links Perspective & Hub buttons straight to drilldown + Employee Scorecard modal |
| BSC Perspective Validation & Duplicate Prevention | Implemented | Implemented | `perspectiveValidation.ts` & `PerspectiveClassificationValidator.cs` |
| Multi-Year Perspective Trends & Commentary | Implemented | Implemented | Recharts + `localStorage` (React); DevExtreme + `ScoreAuditTrails` (Razor) |
| Vector PDF Export with Trend Charts | Implemented | Implemented | `executiveExport.ts` (`jsPDF`) & XtraReports / client export |
| Enterprise Server Sync (`/Admin/Integrations`) | Guidance via Help | **Newly Scaffolded** | `AdminController.cs`, `ApiEnterpriseSync.cs`, `Views/Admin/Integrations.cshtml` |
| Other `/Admin/*` Razor Views (Settings, Roles, Policies, Jobs, Forms, ReportBuilder, Identity, Compliance, CrudManager, PeriodClose, Calendars, WorkflowDefs, Compensation) | Partially modeled in React Admin views | **API exists / Razor View Missing** | Linked in `_SidebarNav.cshtml`; dedicated `.cshtml` views are **not yet scaffolded** in Razor |
| Full `dotnet build` / Runtime DB Test | N/A | **Not Executed in Container** | Static brace/type checks passed; run `dotnet build` in target SDK environment |
| Live Application Screenshots | **Capture Pending** | **Capture Pending** | No Playwright/Chromium available here; checklist provided in Section 15 |

---

## 15. Screenshot Library, Annotation Guides & Capture Checklist

> **Honesty Notice:** Because no headless browser (Chromium/Playwright) is installed in this container, live pixel screenshots could not be captured automatically. **Zero fabricated screenshots are included.** Capture the exact live screens below and insert them into each numbered placeholder slot.

| ID | Target Screen / Route | Required Role | Status | Numbered Visual Annotations to Mark |
| :--- | :--- | :--- | :--- | :--- |
| **SS-01** | Executive Dashboard (`dashboard-executive` / `/Dashboard/Executive`) | `DirectorGeneral` | `[CAPTURE PENDING]` | (1) Cycle/Period selector, (2) Perspective gauge drill buttons, (3) Hub comparison drill buttons, (4) Export PDF button |
| **SS-02** | BSC Perspectives & Multi-Year Chart (`planning-perspectives` / `/Planning/Perspectives`) | `DirectorGeneral` | `[CAPTURE PENDING]` | (1) Role Scope badge, (2) Chart mode toggle (Line/Area/Bar/YoY), (3) Quarter commentary form, (4) Export Trend PDF |
| **SS-03** | Perspective → Hub → Employee Drilldown Modal (`planning-perspectives`) | `DirectorGeneral` / `BranchManager` | `[CAPTURE PENDING]` | (1) `← Executive Dashboard` button, (2) Breadcrumb trail, (3) Hub list, (4) Employee Scorecard Detail Modal |
| **SS-04** | Strategic Plan Designer (`planning-designer` / `/Planning/Designer`) | `PlanningDirector` | `[CAPTURE PENDING]` | (1) Perspective filter tabs, (2) Live duplicate warning banner, (3) Weight sum audit badge, (4) Reuse Existing button |
| **SS-05** | Cascading & Clone Workbench (`/Cascading/Workbench`) | `PlanningDirector` | `[CAPTURE PENDING]` | (1) Parent objective selector, (2) Locked canonical perspective chip, (3) Child weight roll-up indicator |
| **SS-06** | Actuals Entry & Evidence Queue (`/Execution/Actuals`, `/Execution/EvidenceQueue`) | `Employee` / `Manager` | `[CAPTURE PENDING]` | (1) Actual value field, (2) SHA-256 verified attachment badge, (3) Variance note box, (4) Approve/Return actions |
| **SS-07** | Calibration Board & Snapshot Finalization (`/People/Calibration`, `/Scoring/Snapshots`) | `HrOfficer` / `DirectorGeneral` | `[CAPTURE PENDING]` | (1) Distribution chart, (2) Moderation reason dialog, (3) Completeness gate check, (4) Lock Snapshot button |
| **SS-08** | Admin Integrations & Enterprise Sync (`/Admin/Integrations`) | `SystemAdmin` | `[CAPTURE PENDING]` | (1) Outbox Health KPI cards, (2) Connector Registry grid, (3) Sync Batch Reports grid, (4) Manual Sync modal |
| **SS-09** | Internal Auditor & Score Audit Trail (`/Audit/ScoreTrail`) | `Auditor` | `[CAPTURE PENDING]` | (1) Entity filter, (2) Before/After JSON diff, (3) Actor & UTC timestamp |
| **SS-10** | Interactive User Guide & Help Center (`help-docs` / `/Help/Index`) | Any Authenticated | `[CAPTURE PENDING]` | (1) PDF/DOCX/MD download buttons, (2) Role Guides tab, (3) Workflow Diagrams tab, (4) Accuracy Audit tab |

### Recommended Capture Settings
- Capture at **1440 × 900 px** (desktop) in light mode with crisp browser zoom at **100%**.
- Use realistic EPSS sample data (`FY2025-26-BSC` / `2018 EFY`).
- Overlay clean numbered callout circles matching the Annotation column above (`#1e3a5f` fill, white text).
- Mask or avoid capturing any real personal secrets, tokens, or production credentials.
