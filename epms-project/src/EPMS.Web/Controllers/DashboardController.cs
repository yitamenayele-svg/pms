using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Controllers;

/// <summary>Dashboards SCR-03..SCR-08. Charts render client-side (dxChart) from /api/v1/dashboards/*.</summary>
[Authorize]
public sealed class DashboardController : Controller
{
    public IActionResult Mine() => View();       // SCR-04 employee home (default route)
    public IActionResult Executive() => View();  // SCR-03 DG / Deputy DG
    public IActionResult Manager() => View();    // SCR-05 team leader → branch manager
    public IActionResult Branch() => View();     // SCR-06 branch
    public IActionResult Planning() => View();   // SCR-07 planning directorate
    public IActionResult Auditor() => View();    // SCR-08 internal auditor
}
