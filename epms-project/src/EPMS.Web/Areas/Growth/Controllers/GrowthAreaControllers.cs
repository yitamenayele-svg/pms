using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Areas.Growth.Controllers;

// ASP.NET Core Area "Growth" — continuous performance & talent features that complement the
// formal BSC evaluation cycle (URLs: /Growth/{Controller}). Enterprise gap-closure v1.1.

[Area("Growth")]
[Authorize]
public sealed class CheckInsController : Controller { public IActionResult Index() => View(); }        // Unified Continuous Performance Hub (Check-ins, Feedback, Recognition, OKRs)

[Area("Growth")]
[Authorize]
public sealed class FeedbackController : Controller { public IActionResult Index() => Redirect("/Growth/CheckIns?tab=feedback"); }

[Area("Growth")]
[Authorize]
public sealed class SurveysController : Controller { public IActionResult Index() => Redirect("/Growth/Development?tab=surveys"); }

[Area("Growth")]
[Authorize]
public sealed class RecognitionController : Controller { public IActionResult Index() => Redirect("/Growth/CheckIns?tab=recognition"); }

[Area("Growth")]
[Authorize]
public sealed class OkrsController : Controller { public IActionResult Index() => Redirect("/Growth/CheckIns?tab=okrs"); }

[Area("Growth")]
[Authorize]
public sealed class StrategyMapController : Controller { public IActionResult Index() => View(); }    // visual BSC strategy map

[Area("Growth")]
[Authorize]
public sealed class NineBoxController : Controller { public IActionResult Index() => View(); }        // Unified Talent, Succession & Analytics Hub

[Area("Growth")]
[Authorize]
public sealed class SuccessionController : Controller { public IActionResult Index() => Redirect("/Growth/NineBox?tab=succession"); }

[Area("Growth")]
[Authorize]
public sealed class ProbationController : Controller { public IActionResult Index() => Redirect("/Growth/NineBox?tab=probation"); }

[Area("Growth")]
[Authorize]
public sealed class AiAssistController : Controller { public IActionResult Index() => Redirect("/Growth/Development?tab=aiassist"); }

[Area("Growth")]
[Authorize(Roles = "SystemAdmin,PlanningDirector,DirectorGeneral,Auditor")]
public sealed class AnalyticsController : Controller { public IActionResult Index() => Redirect("/Growth/NineBox?tab=analytics"); }

[Area("Growth")]
[Authorize]
public sealed class InitiativesController : Controller { public IActionResult Index() => View(); }    // v2.0 themes + initiatives portfolio

[Area("Growth")]
[Authorize]
public sealed class ActionPlansController : Controller { public IActionResult Index() => View(); }    // v2.0 action plans & items

[Area("Growth")]
[Authorize]
public sealed class RisksController : Controller { public IActionResult Index() => View(); }          // v2.0 risks / assumptions / hypotheses

[Area("Growth")]
[Authorize]
public sealed class MetricsController : Controller { public IActionResult Index() => View(); }        // v2.0 metric governance, scenarios, forecasts, data quality

[Area("Growth")]
[Authorize]
public sealed class DevelopmentController : Controller { public IActionResult Index() => View(); }    // v2.0 IDP, learning assignments, certifications

[Area("Growth")]
[Authorize]
public sealed class DeliveryController : Controller { public IActionResult Index() => View(); }        // v2.1 dxGantt delivery timeline (initiatives/milestones/action plans)
