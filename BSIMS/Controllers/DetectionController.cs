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
        DetectionRunDetailsViewModel? model = await dbContext.DetectionRuns
            .AsNoTracking()
            .Where(run => run.Id == id)
            .Select(run => new DetectionRunDetailsViewModel(
                run.Id,
                run.RunStatus,
                run.StartedAt,
                run.CompletedAt,
                run.NumbersEvaluated,
                run.NewAnomalies,
                run.ExistingAnomalies,
                run.ErrorMessage))
            .FirstOrDefaultAsync();

        return model is null ? NotFound() : View(model);
    }
}