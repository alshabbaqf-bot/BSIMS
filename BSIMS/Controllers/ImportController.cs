using BSIMS.Data;
using BSIMS.Models.Identity;
using BSIMS.Models.Import;
using BSIMS.Services.Detection;
using BSIMS.Services.Import;
using BSIMS.ViewModels.Import;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Controllers;

/// <summary>
/// Upload of status-history extracts and the result of each import.
/// Open to every signed-in role (fallback policy).
/// </summary>
public sealed class ImportController(
    IImportService importService,
    UserManager<ApplicationUser> userManager,
    AppDbContext dbContext,
    IDetectionService detectionService) : Controller
{
    // Enough to fix a file; all row errors stay stored in the database.
    private const int MaxRowErrorsShown = 200;
    
    // 100 MB ≈ 1.4 million CSV rows; larger than one monthly extract and than Excel's row limit.
    private const long MaxUploadBytes = 100L * 1024 * 1024;
    
    [HttpGet]
    public IActionResult Upload() => View(new UploadViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Upload(UploadViewModel model)
    {
        if (!ModelState.IsValid || model.File is null)
            return View(model);

        // Signed-in is guaranteed by the fallback policy, so the user Id is never null here.
        var userId = userManager.GetUserId(User)!;

        // Some browsers send the full client path; keep only the file name.
        var fileName = Path.GetFileName(model.File.FileName);

        // The controller opens the stream, so the controller closes it (using).
        using var stream = model.File.OpenReadStream();
        var result = await importService.ImportAsync(stream, fileName, userId);

        if (result.AlreadyImportedBatchId is not null)
        {
            // Nothing was imported: show the form again with a link to the earlier import.
            model.AlreadyImportedBatchId = result.AlreadyImportedBatchId;
            return View(model);
        }
        
        // Past the "already imported" case, the import created a batch, so the Id is never null here.
        long batchId = result.BatchId!.Value;
        
        // Check the numbers of this upload straight away (only if new history was saved).
        if (await ShouldRunDetectionAsync(batchId))
        {
            await detectionService.RunForImportAsync(batchId, userId);
        }
        
        // Post/Redirect/Get: refreshing the result page must not import the file again.
        return RedirectToAction(nameof(Details), new { id = result.BatchId });
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id)
    {
        // Read-only page: project only the shown columns (no change tracking).
        var model = await dbContext.ImportBatches
            .Where(batch => batch.Id == id)
            .Select(batch => new ImportDetailsViewModel(
                batch.Id,
                batch.FileName,
                batch.ImportStatus,
                batch.StartedAt,
                batch.CompletedAt,
                batch.TotalRows,
                batch.InsertedRows,
                batch.DuplicateRows,
                batch.FailedRows,
                batch.ErrorMessage,
                batch.RowErrors
                    .OrderBy(error => error.SourceRowNumber)
                    .Take(MaxRowErrorsShown)
                    .Select(error => new RowErrorViewModel(error.SourceRowNumber, error.RawData, error.ErrorMessage))
                    .ToList()))
            .FirstOrDefaultAsync();
        
        if (model is null)
        {
            return NotFound();
        }
        
        model = model with { Detection = await LoadDetectionSummaryAsync(id) };
        
        return View(model);
    }
    
    /// <summary>
    /// Runs detection again for one upload's numbers (for example after a failed run),
    /// then shows the upload result again.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryDetection(long id)
    {
        // Only uploads that saved new rows have anything to check.
        if (!await ShouldRunDetectionAsync(id))
        {
            return NotFound();
        }

        var userId = userManager.GetUserId(User)!;
        await detectionService.RunForImportAsync(id, userId);

        return RedirectToAction(nameof(Details), new { id });
    }
    
    /// <summary>
    /// Detection runs only after an import that saved at least one new status change.
    /// </summary>
    private Task<bool> ShouldRunDetectionAsync(long batchId) =>
        dbContext.ImportBatches.AnyAsync(batch =>
            batch.Id == batchId
            && batch.InsertedRows > 0
            && (batch.ImportStatus == ImportStatus.Completed || batch.ImportStatus == ImportStatus.CompletedWithErrors));

    /// <summary>
    /// Loads the latest detection run for an upload (a retry creates a newer run) with its new anomalies per rule.
    /// </summary>
    private async Task<ImportDetectionViewModel?> LoadDetectionSummaryAsync(long batchId)
    {
        var run = await dbContext.DetectionRuns
            .AsNoTracking()
            .Where(run => run.ImportBatchId == batchId)
            .OrderByDescending(run => run.Id)
            .Select(run => new
            {
                run.Id, run.RunStatus, run.NumbersEvaluated, run.NewAnomalies, run.ExistingAnomalies, run.ErrorMessage
            })
            .FirstOrDefaultAsync();

        if (run is null)
        {
            return null;
        }

        List<RuleAnomalyCountViewModel> newAnomaliesByRule = await dbContext.Anomalies
            .AsNoTracking()
            .Where(anomaly => anomaly.DetectionRunId == run.Id)
            .GroupBy(anomaly => anomaly.RuleVersion.Rule.Name)
            .OrderByDescending(group => group.Count())
            .Select(group => new RuleAnomalyCountViewModel(group.Key, group.Count()))
            .ToListAsync();

        return new ImportDetectionViewModel(
            run.Id, run.RunStatus, run.NumbersEvaluated, run.NewAnomalies, run.ExistingAnomalies,
            run.ErrorMessage, newAnomaliesByRule);
    }
}