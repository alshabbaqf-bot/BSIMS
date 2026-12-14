using System.Diagnostics;
using System.Security.Claims;
using BSIMS.Models.Identity;
using BSIMS.Services.Rules;
using BSIMS.ViewModels.Rules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Rule management (FR7). Admin only: rules decide what every user sees as an anomaly,
/// so only an admin may change them (NFR4). Other roles get the Access denied page.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public sealed class RulesController(IRuleService rules, ILogger<RulesController> logger) : Controller
{
    /// <summary>All rules with their current version.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index()
    {
        // Load time in the server log as evidence for NFR2 (the page shows no timings).
        var stopwatch = Stopwatch.StartNew();
        var model = await rules.GetListAsync();
        stopwatch.Stop();

        logger.LogInformation("Rule list loaded in {ElapsedMs} ms ({Count} rules)",
            stopwatch.ElapsedMilliseconds, model.Count);

        return View(model);
    }

    /// <summary>The edit form with the rule's version history.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await rules.GetEditAsync(id);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>
    /// Saves the change. Success → back to the list (Post/Redirect/Get).
    /// Invalid settings → the form is shown again with what the admin typed, so nothing is lost.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RuleEditInput input)
    {
        if (!ModelState.IsValid)
        {
            // Only happens with a changed form (for example an unknown severity value).
            ViewData["Error"] = "The form values are not valid. Please check them and try again.";
            return View(await rules.GetEditAsync(id, input));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await rules.SaveAsync(id, input, userId);

        switch (result.Outcome)
        {
            case RuleSaveOutcome.NotFound:
                return NotFound();

            case RuleSaveOutcome.Saved:
                TempData["Success"] = result.NewVersionCreated
                    ? $"The rule was saved as version {result.VersionNumber}. Run detection again to apply the change to the existing data."
                    : $"The rule is now {(input.IsActive ? "active" : "inactive")}. The next detection run will {(input.IsActive ? "use" : "skip")} it.";
                return RedirectToAction(nameof(Index));

            case RuleSaveOutcome.NothingChanged:
                TempData["Warning"] = "Nothing was changed, so no new version was saved.";
                return RedirectToAction(nameof(Edit), new { id });

            case RuleSaveOutcome.Conflict:
                TempData["Warning"] = "Another admin saved this rule while you were editing it. " +
                                      "The page now shows the latest version — please check it and try again.";
                return RedirectToAction(nameof(Edit), new { id });

            default: // Invalid
                ViewData["Error"] = result.ErrorMessage;
                return View(await rules.GetEditAsync(id, input));
        }
    }
}