using BSIMS.Data;
using BSIMS.Models.Import;
using BSIMS.Models.Inventory;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using BSIMS.Models.Audit;
using BSIMS.Services.Audit;

namespace BSIMS.Services.Import;

/// <summary>
/// Imports a status-history extract: records the upload as an ImportBatch,
/// then saves the rows as StatusHistory (and new InventoryNumbers).
/// Scoped, because it uses the request's DbContext.
/// </summary>
public sealed class ImportService(
    AppDbContext dbContext, 
    IEnumerable<ITabularFileReader> fileReaders,
    IAuditService auditService,
    ILogger<ImportService> logger) : IImportService
{
    // Matches the length of ImportBatches.ErrorMessage (varchar(1000)).
    private const int ErrorMessageMaxLength = 1000;
    
    // Matches the length of ImportRowErrors.ErrorMessage (varchar(500)).
    private const int RowErrorMessageMaxLength = 500;
    
    // Rows saved per round trip: big enough to save queries, small enough to keep memory low.
    private const int ChunkSize = 1000;

    /// <inheritdoc />
    public async Task<ImportResult> ImportAsync(Stream fileStream, string fileName, string userId)
    {
        // Fingerprint of the content, not the name: a renamed copy is recognized, a new file with the same name is not.
        var fileHash = await ComputeHashAsync(fileStream);

        // Only successful imports block; a Failed file can be corrected and uploaded again.
        var earlierBatchId = await dbContext.ImportBatches
            .Where(earlier => earlier.FileHash == fileHash &&
                              (earlier.ImportStatus == ImportStatus.Completed ||
                               earlier.ImportStatus == ImportStatus.CompletedWithErrors))
            .Select(earlier => (long?)earlier.Id)
            .FirstOrDefaultAsync();

        if (earlierBatchId is not null)
        {
            await auditService.LogAsync(
                userId: userId,
                action: AuditActions.ImportFile,
                outcome: AuditOutcome.Failure,
                entityType: nameof(ImportBatch),
                entityId: earlierBatchId.Value.ToString(),
                details: new { fileName, reason = "AlreadyImported" });
            return ImportResult.AlreadyImported(earlierBatchId.Value);
        }
        
        // Save the batch first: history rows need its Id, and a crash
        // later still leaves a visible "Processing" record of the attempt.
        var batch = new ImportBatch
        {
            FileName = fileName,
            FileHash = fileHash,
            ImportedByUserId = userId,
            StartedAt = DateTime.UtcNow,
            ImportStatus = ImportStatus.Processing
        };
        dbContext.ImportBatches.Add(batch);
        await dbContext.SaveChangesAsync(); // the database generates batch.Id here
        
        // Valid lookup codes, loaded once per import; HashSet answers "is it known?" instantly.
        var knownStatusIds = (await dbContext.Statuses.Select(status => status.Id).ToListAsync()).ToHashSet();
        var knownNumberTypeIds = (await dbContext.NumberTypes.Select(type => type.Id).ToListAsync()).ToHashSet();

        // AUDIT_IDs seen in this file (the database cannot see rows that are not saved yet).
        var seenAuditIds = new HashSet<long>();
        var chunk = new List<ParsedRow>(ChunkSize);

        try
        {
            IReadOnlyDictionary<string, int>? positions = null;
            var reader = GetReader(fileName);

            foreach (var textRow in reader.ReadRows(fileStream))
            {
                // The first row is the header: check it once and remember each column's position.
                if (positions is null)
                {
                    positions = StatusRowConverter.ReadHeader(textRow);
                    continue;
                }

                // Every 1,000 data rows: save what was collected and empty the change tracker.
                if (batch.TotalRows > 0 && batch.TotalRows % ChunkSize == 0)
                    await SaveChunkAsync(chunk, batch);

                batch.TotalRows++;

                if (!StatusRowConverter.TryConvert(textRow, positions, out var row, out var error))
                {
                    AddRowError(batch, textRow, error);
                    continue;
                }
                
                // Repeated inside this file: the first occurrence is kept.
                // (Rows already stored by earlier imports are found per chunk in SaveChunkAsync.)
                if (!seenAuditIds.Add(row.AuditId))
                {
                    batch.DuplicateRows++;
                    continue;
                }

                // Unknown codes would break the foreign keys and make the whole save fail,
                // so they are caught here and fail only their own row.
                var unknownCodes = FindUnknownCodes(row, knownStatusIds, knownNumberTypeIds);
                if (unknownCodes is not null)
                {
                    AddRowError(batch, textRow, unknownCodes);
                    continue;
                }

                chunk.Add(row);
            }

            // The loop never ran: not even a header row.
            if (positions is null)
                throw new InvalidImportFileException("The file is empty.");

            await SaveChunkAsync(chunk, batch);   // the last, partly filled chunk
            
            // Duplicates are accepted rows too: their data is already stored from an earlier import.
            var acceptedRows = batch.InsertedRows + batch.DuplicateRows;
            
            if (batch.FailedRows == 0)
            {
                batch.ImportStatus = ImportStatus.Completed;
            }
            else if (acceptedRows > 0)
            {
                batch.ImportStatus = ImportStatus.CompletedWithErrors;
            }
            else
            {
                // Nothing usable was imported; Failed also allows the corrected file to be uploaded again.
                batch.ImportStatus = ImportStatus.Failed;
                batch.ErrorMessage = "None of the rows could be imported. See the row errors for the reasons.";
            }
        }
        catch (InvalidImportFileException exception)
        {
            // Whole-file problem the user can fix: record why, so the result page can show it.
            // Other exceptions are technical and are deliberately not caught here.
            batch.ImportStatus = ImportStatus.Failed;
            batch.ErrorMessage = Shorten(exception.Message, ErrorMessageMaxLength);
        }
        catch (Exception exception)
        {
            // Technical problem (bug, database error): full details go to the log for the developer,
            // the user only sees a general message. Must come after the specific catch above.
            logger.LogError(exception, "Import of batch {BatchId} ({FileName}) failed", batch.Id, fileName);

            // If SaveChanges failed, the rejected objects are still tracked and would fail again: forget them.
            dbContext.ChangeTracker.Clear();
            dbContext.ImportBatches.Attach(batch);

            batch.ImportStatus = ImportStatus.Failed;
            batch.ErrorMessage = "The import stopped because of a technical problem. " +
                                 "Rows saved before the problem are kept; importing the file again is safe. " +
                                 "If it happens again, please contact the administrator.";
        }

        batch.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        
        // Audit after the main save, so the audit write does not commit unrelated pending changes.
        await auditService.LogAsync(
            userId: userId,
            action: AuditActions.ImportFile,
            outcome: batch.ImportStatus == ImportStatus.Failed ? AuditOutcome.Failure : AuditOutcome.Success,
            entityType: nameof(ImportBatch),
            entityId: batch.Id.ToString(),
            details: new
            {
                fileName,
                status = batch.ImportStatus.ToString(),
                batch.TotalRows, batch.InsertedRows, batch.DuplicateRows, batch.FailedRows
            });

        return ImportResult.Imported(batch.Id);
    }

    /// <summary>
    /// Saves one chunk of valid rows with two queries and one save: skips AUDIT_IDs already stored,
    /// finds or creates the numbers, adds the history and updates each number's current status.
    /// Afterward the change tracker is emptied, so large files do not fill memory.
    /// </summary>
    private async Task SaveChunkAsync(List<ParsedRow> chunk, ImportBatch batch)
    {
        if (chunk.Count > 0)
        {
            // Query 1: which AUDIT_IDs of this chunk were stored by earlier imports? (one query, WHERE … = ANY)
            var auditIds = chunk.Select(row => row.AuditId).ToList();
            var storedAuditIds = (await dbContext.StatusHistory
                    .Where(history => auditIds.Contains(history.SourceAuditId))
                    .Select(history => history.SourceAuditId)
                    .ToListAsync())
                .ToHashSet();

            var newRows = chunk.Where(row => !storedAuditIds.Contains(row.AuditId)).ToList();
            batch.DuplicateRows += chunk.Count - newRows.Count;
            
            // Query 2: the numbers of this chunk that already exist; missing ones are created below.
            var phoneNumbers = newRows.Select(row => row.PhoneNumber).Distinct().ToList();
            var numbersByPhone = await dbContext.InventoryNumbers
                .Where(number => phoneNumbers.Contains(number.PhoneNumber))
                .ToDictionaryAsync(number => number.PhoneNumber);

            // Oldest first, so the newest change of a number ends up in its current-status cache.
            foreach (var row in newRows.OrderBy(row => row.ChangedAtUtc).ThenBy(row => row.AuditId))
            {
                if (!numbersByPhone.TryGetValue(row.PhoneNumber, out var number))
                {
                    number = new InventoryNumber
                    {
                        PhoneNumber = row.PhoneNumber,
                        IsBtcNumber = row.IsBtcNumber,
                        VanityCategory = row.VanityCategory,
                        CreatedAt = DateTime.UtcNow
                    };
                    dbContext.InventoryNumbers.Add(number);
                    numbersByPhone[row.PhoneNumber] = number;   // later rows of the same number reuse this object
                }

                dbContext.StatusHistory.Add(new StatusHistory
                {
                    SourceAuditId = row.AuditId,
                    InventoryNumber = number,      // object, not Id: a new number has no Id until saved
                    StatusId = row.StateId,
                    NumberTypeId = row.NumberTypeId,
                    CustomerId = row.CustomerId,
                    PoolType = row.PoolType,
                    ChangedAt = row.ChangedAtUtc,
                    ImportBatchId = batch.Id,
                    SourceRowNumber = row.LineNumber
                });

                UpdateCurrentStatus(number, row);
                batch.InsertedRows++;
            }
        }

        // Saves the chunk, any row errors collected meanwhile, and the batch counters (progress is visible).
        await dbContext.SaveChangesAsync();

        // Forget the saved objects to keep memory and change detection small;
        // the batch is attached again because its counters keep changing.
        dbContext.ChangeTracker.Clear();
        dbContext.ImportBatches.Attach(batch);
        chunk.Clear();
    }

    /// <summary>
    /// Updates the number's cached current status, but only with a change at least as new as the cached one,
    /// so importing an older file never moves a number "back in time".
    /// </summary>
    private static void UpdateCurrentStatus(InventoryNumber number, ParsedRow row)
    {
        if (number.LastStatusChangedAt is null || row.ChangedAtUtc >= number.LastStatusChangedAt)
        {
            number.CurrentStatusId = row.StateId;
            number.LastStatusChangedAt = row.ChangedAtUtc;
        }
    }
    
    /// <summary>Stores a row that could not be imported (line, original text, reason) and counts it.</summary>
    private void AddRowError(ImportBatch batch, TextRow textRow, string error)
    {
        dbContext.ImportRowErrors.Add(new ImportRowError
        {
            ImportBatchId = batch.Id,
            SourceRowNumber = textRow.LineNumber,
            RawData = textRow.RawLine,
            ErrorMessage = Shorten(error, RowErrorMessageMaxLength)
        });
        batch.FailedRows++;
    }

    /// <summary>Returns the unknown lookup codes of a row, or null when both are known.</summary>
    private static string? FindUnknownCodes(
        ParsedRow row, HashSet<int> knownStatusIds, HashSet<int> knownNumberTypeIds)
    {
        var problems = new List<string>();

        if (!knownStatusIds.Contains(row.StateId))
            problems.Add($"{StatusHistoryFileColumns.StateId} {row.StateId} is not a known status");

        if (!knownNumberTypeIds.Contains(row.NumberTypeId))
            problems.Add($"{StatusHistoryFileColumns.NumberType} {row.NumberTypeId} is not a known number type");

        return problems.Count == 0 ? null : string.Join("; ", problems);
    }
    
    /// <summary>Returns the reader for the file's extension; an unsupported type is a whole-file problem.</summary>
    private ITabularFileReader GetReader(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        return fileReaders.FirstOrDefault(reader => reader.Extensions.Contains(extension))
               ?? throw new InvalidImportFileException(
                   $"Files of type \"{extension}\" cannot be imported. " +
                   $"Supported types: {string.Join(", ", fileReaders.SelectMany(reader => reader.Extensions))}");
    }
    
    /// <summary>SHA-256 of the file content as 64 lowercase hex characters (fits ImportBatches.FileHash).</summary>
    private static async Task<string> ComputeHashAsync(Stream stream)
    {
        var hash = await SHA256.HashDataAsync(stream);

        // Hashing read the stream to the end; the rows are read from the same stream next.
        stream.Position = 0;

        return Convert.ToHexString(hash).ToLowerInvariant();
    }
    
    /// <summary>Cuts a message to the database column length, so saving never fails on a long text.</summary>
    private static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength];
}