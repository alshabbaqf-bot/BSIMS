using System.Diagnostics;
using BSIMS.Services.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Home page after sign-in: overview of anomalies, rules, workflow and recent uploads (FR3).
/// Open to every signed-in role (Admin, BSSUser).
/// </summary>
[Authorize]
public class DashboardController(IDashboardService dashboardService, ILogger<DashboardController> logger)
    : Controller
{
    /// <summary>Shows the dashboard.</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        // NFR2 (dashboard under 5 s): the time to load the data is written to the log
        // so it can be checked with large data sets.
        var stopwatch = Stopwatch.StartNew();
        var model = await dashboardService.GetDashboardAsync();
        stopwatch.Stop();

        logger.LogInformation(
            "Dashboard data loaded in {ElapsedMs} ms ({TotalAnomalies} anomalies, {StatusChanges} status changes)",
            stopwatch.ElapsedMilliseconds, model.TotalAnomalies, model.StatusChangesStored);

        return View(model);
    }
}