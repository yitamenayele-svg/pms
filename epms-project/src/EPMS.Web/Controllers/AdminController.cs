using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Controllers;

/// <summary>
/// Enterprise administration screen host focusing on server synchronization and integration registry operations.
/// </summary>
[Authorize]
public sealed class AdminController : Controller
{
    public IActionResult Integrations() => View();

    [Authorize(Roles = "SystemAdmin,PlanningDirector,Auditor,DirectorGeneral")]
    public IActionResult Readiness() => View();

    public IActionResult Sync() => RedirectToAction(nameof(Integrations));
}
