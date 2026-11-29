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
    
    /// <summary>Shows the page with the "Run detection" button.</summary>
    [HttpGet]
    public IActionResult Index() => View();

    /// <summary>Runs detection for all numbers, then shows the result (Post/Redirect/Get).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Run()
    {
        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        long runId = await detectionService.RunManualAsync(userId);
        return RedirectToAction(nameof(Details), new { id = runId });
    }

    /// <summary>Shows the outcome of one detection run.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(long id)
    {
        var run = await dbContext.DetectionRuns
            .AsNoTracking()
            .Where(run => run.Id == id)
            .Select(run => new
            {
                run.Id, run.RunStatus, run.StartedAt, run.CompletedAt,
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
                anomaly.DetectedAt,
                anomaly.WorkflowStatus))
            .ToListAsync();


        var model = new DetectionRunDetailsViewModel(
            run.Id,
            run.RunStatus,
            run.StartedAt,
            run.CompletedAt,
            run.NumbersEvaluated,
            run.NewAnomalies,
            run.ExistingAnomalies,
            run.ErrorMessage, anomalies);

        return View(model);
    }
}