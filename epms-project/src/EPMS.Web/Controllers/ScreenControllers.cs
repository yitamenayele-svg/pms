using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Controllers;

// Thin MVC screen controllers (Spec §23-26): each action renders its Razor View; data flows through
// the JSON data-source endpoints (/api/data/* for dxDataGrid server mode, /api/v1/* for commands).

[Authorize]
public sealed class OrgController : Controller
{
    public IActionResult Setup() => View();            // Phase 1 Guided 5-Step Organizational Setup Wizard
    public IActionResult Units() => View();            // SCR-09 dxTreeList
    public IActionResult UnitDetail() => View();       // SCR-10
    public IActionResult Employees() => View();        // SCR-11 dxDataGrid master-detail
    public IActionResult EmployeeDetail() => View();   // SCR-12
    public IActionResult Assignments() => View();      // SCR-13
    public IActionResult Positions() => View();        // SCR-14
}

[Authorize]
public sealed class PlanningController : Controller
{
    public IActionResult Index() => RedirectToAction(nameof(Strategy));
    public IActionResult Strategy() => View();         // Unified Strategy Planning & KPI Cascading workspace (default route)
    public IActionResult Designer() => View();         // SCR-15A Strategic Plan Designer
    public IActionResult Cycles() => View();           // SCR-15
    public IActionResult Perspectives() => View();     // SCR-16
    public IActionResult Objectives() => View();       // SCR-17 tree+grid
    public IActionResult ObjectiveDetail() => View();  // SCR-18 KPI designer
    public IActionResult KpiDetail() => View();        // SCR-19 formula versions
    public IActionResult KpiCatalogue() => View();     // SCR-20
    public IActionResult Schedule() => View();         // v2.1 dxScheduler — periods, deadlines, SLA & expiry calendar
}

[Authorize]
public sealed class CascadingController : Controller
{
    public IActionResult Workbench() => View();        // SCR-21 7-level dxTreeList
    public IActionResult Drafts() => View();           // Dedicated Saved Drafts & Submission Queue
    public IActionResult Completeness() => View();     // SCR-22/23 Unified Completeness & Reconciliation Gate
    public IActionResult Reconciliation() => Redirect("/Cascading/Completeness?tab=reconciliation");
}

[Authorize]
public sealed class ExecutionController : Controller
{
    public IActionResult AnnualPlan() => View();       // SCR-24
    public IActionResult Tasks() => View();            // SCR-25 board
    public IActionResult Unplanned() => View();        // SCR-26 quick capture
    public IActionResult TaskDetail() => View();       // SCR-27
    public IActionResult Actuals() => View();          // SCR-28 batch entry
    public IActionResult EvidenceQueue() => View();    // SCR-29 verification queue
    public IActionResult EvidenceDetail() => View();   // SCR-30 custody viewer
}

[Authorize]
public sealed class ScoringController : Controller
{
    public IActionResult Preview() => View();              // SCR-31 sandbox
    public IActionResult UnitScorecard() => View();        // SCR-32 live
    public IActionResult EmployeeScorecard() => View();    // SCR-33 performance contract
    public IActionResult Evaluations() => View();          // SCR-34 formal period evaluation
    public IActionResult Snapshots() => View();            // SCR-38 finalization & viewer
    public IActionResult Restatements() => View();         // SCR-39
}

[Authorize]
public sealed class PeopleController : Controller
{
    public IActionResult Competency() => View();   // SCR-35 360 assessment
    public IActionResult Calibration() => View();  // SCR-36 board
    public IActionResult Pips() => View();         // SCR-37
}

[Authorize]
public sealed class ReportsController : Controller
{
    public IActionResult Centre() => View();               // SCR-40 WebDocumentViewer host
    public IActionResult Explorer() => View();             // SCR-41 analytics explorer
    public IActionResult ExecutiveScorecards() => View();  // Phase 5 DevExpress charts & executive scorecards hub
}

[Authorize]
public sealed class WorkflowController : Controller
{
    public IActionResult Inbox() => View();          // SCR-42 approvals
    public IActionResult Delegations() => View();   // SCR-43
    public IActionResult Notifications() => View(); // SCR-44
    public IActionResult Alerts() => View();        // Phase 6 KPI variance alerts & escalation console
}

[Authorize]
public sealed class AuditController : Controller
{
    public IActionResult ScoreTrail() => View(); // SCR-45 hash-chained audit viewer
}

[Authorize]
public sealed class HelpController : Controller
{
    public IActionResult Index() => View(); // SCR-52 help, shortcuts & about
}

public sealed class HomeController : Controller
{
    [Authorize]
    public IActionResult Shell() => View(); // SCR-02 application shell anatomy

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(); // SCR-53 error pages host
}
