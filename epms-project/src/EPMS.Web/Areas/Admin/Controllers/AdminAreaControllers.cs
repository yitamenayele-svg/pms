using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Areas.Admin.Controllers;

// ASP.NET Core Area "Admin" — all system-administration features live here (URLs: /Admin/{Controller}).
// migrated screens keep their SCR numbers; new enterprise-admin features added in v1.1.

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class RolesController : Controller { public IActionResult Index() => View(); }          // SCR-46

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class PeriodCloseController : Controller { public IActionResult Index() => View(); }    // SCR-47

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class CalendarsController : Controller { public IActionResult Index() => View(); }      // SCR-48

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class IntegrationsController : Controller { public IActionResult Index() => View(); }  // SCR-49 (+IFMIS/payroll feeds)

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class JobsController : Controller { public IActionResult Index() => View(); }          // SCR-50

[Area("Admin")]
[Authorize(Roles = "SystemAdmin")]
public sealed class PoliciesController : Controller { public IActionResult Index() => View(); }      // SCR-51

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class CompensationController : Controller { public IActionResult Index() => View(); }  // bands, merit/bonus matrix

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class PayrollController : Controller { public IActionResult Index() => Redirect("/Admin/Compensation?tab=payroll"); } // Consolidated into /Admin/Compensation

[Area("Admin")]
[Authorize(Roles = "SystemAdmin")]
public sealed class IdentityController : Controller { public IActionResult Index() => View(); }      // SSO OIDC/SAML + SCIM settings

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,Auditor")]
public sealed class ComplianceController : Controller { public IActionResult Index() => View(); }    // DSAR + SIEM export

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class FormsController : Controller { public IActionResult Index() => View(); }         // form template designer

[Area("Admin")]
[Authorize]
public sealed class ReportBuilderController : Controller { public IActionResult Index() => View(); } // self-service report builder

[Area("Admin")]
[Authorize]
public sealed class EnterpriseReportsController : Controller { public IActionResult Index() => Redirect("/Reports/Centre?tab=exports"); } // Consolidated into /Reports/Centre

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class PayEquityController : Controller { public IActionResult Index() => Redirect("/Admin/Compensation?tab=equity"); } // Consolidated into /Admin/Compensation

[Area("Admin")]
[Authorize(Roles = "SystemAdmin")]
public sealed class JobRunsController : Controller { public IActionResult Index() => Redirect("/Admin/Jobs?tab=logs"); } // Consolidated into /Admin/Jobs

[Area("Admin")]
[Authorize(Roles = "SystemAdmin,PlanningDirector")]
public sealed class WorkflowDefsController : Controller { public IActionResult Index() => View(); }       // v2.0 workflow definitions + start tester
