using System.Diagnostics;
using BSIMS.Services.Anomalies;
using BSIMS.ViewModels.Anomalies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Anomaly list and investigation (FR5). Open to every signed-in user: investigating anomalies
/// is the daily work of both roles.
/// </summary>
[Authorize]
public sealed class AnomaliesController(IAnomalyService anomalies, ILogger<AnomaliesController> logger) : Controller
{
    /// <summary>Filtered, paged list. GET only: filtering never changes data.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromQuery] AnomalyListFilter filter)
    {
        // Load time in the server log as evidence for NFR2 (the page shows no timings).
        var stopwatch = Stopwatch.StartNew();
        var model = await anomalies.GetListAsync(filter);
        stopwatch.Stop();

        logger.LogInformation(
            "Anomaly list loaded in {ElapsedMs} ms ({TotalCount} matching, page {Page})",
            stopwatch.ElapsedMilliseconds, model.TotalCount, model.Page);

        return View(model);
    }
    
    /// <summary>One anomaly with everything needed to investigate it.</summary>
    /// <param name="returnUrl">The list address it was opened from, so "Back" keeps the filters.</param>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Details(long id, string? returnUrl)
    {
        var model = await anomalies.GetDetailsAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        // Only addresses inside this app are used, so a crafted link cannot send users to another
        // site (open redirect); anything else goes back to the default list.
        var backUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index));
        return View(model with { BackUrl = backUrl });
    }
}