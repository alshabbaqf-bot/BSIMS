using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using BSIMS.Models.Anomalies;
using BSIMS.Services.Anomalies;
using BSIMS.Services.Time;
using BSIMS.ViewModels.Anomalies;
using BSIMS.ViewModels.Shared;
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
    
    /// <summary>
    /// Downloads every anomaly matching the list filters as a CSV file (FR8).
    /// Same filters as <see cref="Index"/>, so the file matches what the user filtered.
    /// </summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Export([FromQuery] AnomalyListFilter filter)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var content = await anomalies.ExportCsvAsync(filter, userId);

        // Bahrain time in the name, so several exports on one day can be told apart.
        var stamp = BahrainTime.FromUtc(DateTime.UtcNow).ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture);
        return File(content, "text/csv", $"bsims_anomalies_{stamp}.csv");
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
    
        /// <summary>Changes the workflow status (POST + anti-forgery), then shows the page again (Post/Redirect/Get).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(
        long id, AnomalyWorkflowStatus? newStatus, string? reason, uint version, string? returnUrl)
    {
        if (newStatus is null)
        {
            TempData["Error"] = "Please choose a new status.";
            return RedirectToAction(nameof(Details), new { id, returnUrl });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var outcome = await anomalies.ChangeStatusAsync(id, newStatus.Value, reason, version, userId);

        if (outcome == InvestigationOutcome.NotFound)
        {
            return NotFound();
        }

        if (outcome == InvestigationOutcome.Saved)
        {
            TempData["Success"] = $"Status changed to {UiBadges.Label(newStatus.Value)}.";
        }
        else
        {
            ShowProblem(outcome);
            TempData["ReasonDraft"] = reason; // the typed reason is not lost
        }

        return RedirectToAction(nameof(Details), new { id, returnUrl });
    }

    /// <summary>Adds an investigation note (POST + anti-forgery, Post/Redirect/Get).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(long id, string? text, string? returnUrl)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var outcome = await anomalies.AddNoteAsync(id, text, userId);

        if (outcome == InvestigationOutcome.NotFound)
        {
            return NotFound();
        }

        if (outcome == InvestigationOutcome.Saved)
        {
            TempData["Success"] = "Note added.";
        }
        else
        {
            ShowProblem(outcome);
            TempData["NoteDraft"] = text;
        }

        return RedirectToAction(nameof(Details), new { id, returnUrl });
    }

    /// <summary>
    /// Message for a change that was not saved. TempData keeps it for exactly one request,
    /// so it is shown once on the page the redirect opens.
    /// </summary>
    private void ShowProblem(InvestigationOutcome outcome)
    {
        if (outcome == InvestigationOutcome.Conflict)
        {
            TempData["Warning"] = "Someone else changed this anomaly while you were viewing it. " +
                                  "The page now shows the latest version — please check it and try again.";
            return;
        }

        TempData["Error"] = outcome switch
        {
            InvestigationOutcome.NotAllowed => "This status change is not allowed: statuses only move forward, and closed anomalies stay closed.",
            InvestigationOutcome.ReasonRequired => "Please give a reason when closing an anomaly (Resolved or False positive).",
            InvestigationOutcome.Empty => "Please write a note first.",
            InvestigationOutcome.TooLong => "The text is too long.",
            _ => "The change could not be saved."
        };
    }
}