using System.Security.Claims;
using BSIMS.Data;
using BSIMS.Services.Detection;
using BSIMS.ViewModels.Detection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Controllers;

/// <summary>
/// Manual detection runs and their results. Open to every signed-in user:
/// a run only reads history and adds anomalies, so it is safe to repeat.
/// </summary>
public sealed class DetectionController(
    IDetectionService detectionService,
    AppDbContext dbContext) : Controller
{
    // The page shows the first anomalies only; the full list belongs to the anomaly list page.
    private const int MaxAnomaliesShown = 200;

    /// <summary>Runs detection for all numbers, then shows the result (Post/Redirect/Get).</summary>
    /// <param name="returnUrl">The page the run was started from (Dashboard or Rules), for the Back button.</param>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Run(string? returnUrl)
    {
        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        long runId = await detectionService.RunManualAsync(userId);
        return RedirectToAction(nameof(Details), new { id = runId, returnUrl });
    }

    /// <summary>Shows the outcome of one detection run.</summary>
    /// <param name="returnUrl">The page this one was opened from; only local addresses are used (no open redirect).</param>
    [HttpGet]
    public async Task<IActionResult> Details(long id, string? returnUrl)
    {
        var run = await dbContext.DetectionRuns
            .AsNoTracking()
            .Where(run => run.Id == id)
            .Select(run => new
            {
                run.Id, run.RunStatus, run.TriggerType, run.ImportBatchId,
                StartedBy = run.StartedByUser.FullName,
                run.StartedAt, run.CompletedAt,
                run.NumbersEvaluated, run.NewAnomalies, run.ExistingAnomalies, run.ErrorMessage
            })
            .FirstOrDefaultAsync();

        if (run is null)
        {
            return NotFound();
        }

        // Only the anomalies this run found new; known ones belong to the run that first found them.
        List<RunAnomalyViewModel> anomalies = await dbContext.Anomalies
            .AsNoTracking()
            .Where(anomaly => anomaly.DetectionRunId == id)
            .OrderBy(anomaly => anomaly.InventoryNumber.PhoneNumber)
            .Take(MaxAnomaliesShown)
            .Select(anomaly => new RunAnomalyViewModel(
                anomaly.Id,
                anomaly.InventoryNumber.PhoneNumber,
                anomaly.RuleVersion.Rule.Name,
                anomaly.RuleVersion.Severity,
                anomaly.DetectedAt,
                anomaly.WorkflowStatus))
            .ToListAsync();

        // Without a known origin: a run after an upload goes back to that upload, a manual run to the dashboard.
        string? backUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : run.ImportBatchId is { } batchId
                ? Url.Action("Details", "Import", new { id = batchId })
                : Url.Action("Index", "Dashboard");

        var model = new DetectionRunDetailsViewModel(
            run.Id,
            run.RunStatus,
            run.TriggerType,
            run.ImportBatchId,
            run.StartedBy,
            run.StartedAt,
            run.CompletedAt,
            run.NumbersEvaluated,
            run.NewAnomalies,
            run.ExistingAnomalies,
            run.ErrorMessage,
            anomalies)
        {
            BackUrl = backUrl
        };

        return View(model);
    }
}