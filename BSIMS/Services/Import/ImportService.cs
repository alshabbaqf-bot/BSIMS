using BSIMS.Data;
using BSIMS.Models.Import;
using BSIMS.Models.Inventory;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Import;

/// <summary>
/// Imports a status-history extract: records the upload as an ImportBatch,
/// then saves the rows as StatusHistory (and new InventoryNumbers).
/// Scoped, because it uses the request's DbContext.
/// </summary>
public sealed class ImportService(AppDbContext dbContext, CsvFileReader csvFileReader) : IImportService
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

        var numbersByPhone = new Dictionary<string, InventoryNumber>();

        // Skip(1): the first row is the header. (for me) Step 6 will check it instead of skipping it.
        foreach (var textRow in csvFileReader.ReadRows(fileStream).Skip(1))
        {
            batch.TotalRows++;

            var row = StatusRowConverter.Convert(textRow);
            var number = await FindOrCreateNumberAsync(row, numbersByPhone);

            dbContext.StatusHistory.Add(new StatusHistory
            {
                SourceAuditId = row.AuditId,
                InventoryNumber = number,      // object, not Id: a new number has no Id until saved
                StatusId = row.StateId,
                NumberTypeId = row.NumberTypeId,
                CustomerId = row.CustomerId,
                PoolType = row.PoolType,
                ChangedAt = row.ChangedAtUtc,
                ImportBatchId = batch.Id,      // already saved, so its Id is real
                SourceRowNumber = row.LineNumber
            });
            batch.InsertedRows++;
        }

        batch.ImportStatus = ImportStatus.Completed;
        batch.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        return batch.Id;
    }
    
    /// <summary>
    /// Returns the InventoryNumber for the row's phone number: from this import's cache,
    /// from the database, or newly created (added to the change tracker, saved later).
    /// </summary>
    private async Task<InventoryNumber> FindOrCreateNumberAsync(
        StatusChangeRow row, Dictionary<string, InventoryNumber> numbersByPhone)
    {
        // A new number is not in the database until SaveChanges, so numbers seen
        // earlier in this file must be remembered here, or they would be created twice.
        if (numbersByPhone.TryGetValue(row.PhoneNumber, out var knownNumber))
            return knownNumber;

        var number = await dbContext.InventoryNumbers
            .FirstOrDefaultAsync(n => n.PhoneNumber == row.PhoneNumber);

        if (number is null)
        {
            number = new InventoryNumber
            {
                PhoneNumber = row.PhoneNumber,
                IsBtcNumber = row.IsBtcNumber,
                VanityCategory = row.VanityCategory,
                CreatedAt = DateTime.UtcNow
                // (for me) CurrentStatusId / LastStatusChangedAt stay null until Step 13 (cache).
            };
            dbContext.InventoryNumbers.Add(number);
        }

        numbersByPhone[row.PhoneNumber] = number;
        return number;
    }
}