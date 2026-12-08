using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Home page after sign-in: overview of anomalies, rules, workflow and recent uploads (FR3).
/// Open to every signed-in role (Admin, BSSUser).
/// </summary>
[Authorize]
public class DashboardController : Controller
{
    // (for me) Temporary: only shows the page frame. The figures come with the dashboard service.

    /// <summary>Shows the dashboard.</summary>
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}