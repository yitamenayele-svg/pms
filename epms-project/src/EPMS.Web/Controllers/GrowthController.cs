using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EPMS.Web.Controllers;

[Authorize]
public sealed class GrowthController : Controller
{
    public IActionResult Risks() => View();
}
