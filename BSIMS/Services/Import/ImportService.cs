using BSIMS.Data;
using BSIMS.Models.Import;

namespace BSIMS.Services.Import;

/// <summary>
/// Imports a status-history extract: records the upload as an ImportBatch,
/// then saves the rows as StatusHistory (and new InventoryNumbers).
/// Scoped, because it uses the request's DbContext.
/// </summary>
public sealed class ImportService(AppDbContext dbContext) : IImportService
{
    /// <inheritdoc />
    public async Task<long> ImportAsync(Stream fileStream, string fileName, string userId)
    {
        // Save the batch first: history rows need its Id, and a crash
        // later still leaves a visible "Processing" record of the attempt.
        var batch = new ImportBatch
        {
            FileName = fileName,
            FileHash = string.Empty,   // (for me) temporary: the SHA-256 hash comes in Step 11
            ImportedByUserId = userId,
            StartedAt = DateTime.UtcNow,
            ImportStatus = ImportStatus.Processing
        };
        dbContext.ImportBatches.Add(batch);
        await dbContext.SaveChangesAsync();   // the database generates batch.Id here

        // (for me) Step 4b: read the rows and save numbers + history here.

        batch.ImportStatus = ImportStatus.Completed;
        batch.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        return batch.Id;
    }
}