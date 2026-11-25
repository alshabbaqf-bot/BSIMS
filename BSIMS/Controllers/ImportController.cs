using BSIMS.Data;
using BSIMS.Models.Identity;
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
    AppDbContext dbContext) : Controller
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

        return model is null ? NotFound() : View(model);
    }
}