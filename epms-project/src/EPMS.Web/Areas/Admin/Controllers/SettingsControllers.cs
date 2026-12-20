using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Areas.Admin.Controllers;

/// <summary>General Settings &amp; System Configuration Center (Master §2) — SCR-GS.</summary>
[Area("Admin")]
[Authorize]
public sealed class SettingsController : Controller { public IActionResult Index() => View(); }

/// <summary>Universal Entity Manager — full CRUD for every manageable entity (Master §1) — SCR-CRUD.</summary>
[Area("Admin")]
[Authorize]
public sealed class CrudManagerController : Controller { public IActionResult Index() => View(); }
