using BSIMS.Data;
using BSIMS.Models.Import;
using BSIMS.Models.Inventory;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace BSIMS.Services.Import;

/// <summary>
/// Imports a status-history extract: records the upload as an ImportBatch,
/// then saves the rows as StatusHistory (and new InventoryNumbers).
/// Scoped, because it uses the request's DbContext.
/// </summary>
public sealed class ImportService(AppDbContext dbContext, IEnumerable<ITabularFileReader> fileReaders) : IImportService
{
    // Matches the length of ImportBatches.ErrorMessage (varchar(1000)).
    private const int ErrorMessageMaxLength = 1000;
    
    // Matches the length of ImportRowErrors.ErrorMessage (varchar(500)).
    private const int RowErrorMessageMaxLength = 500;

    /// <inheritdoc />
    public async Task<ImportResult> ImportAsync(Stream fileStream, string fileName, string userId)
    {
        // Fingerprint of the content, not the name: a renamed copy is recognised, a new file with the same name is not.
        var fileHash = await ComputeHashAsync(fileStream);

        // Only successful imports block; a Failed file can be corrected and uploaded again.
        var earlierBatchId = await dbContext.ImportBatches
            .Where(earlier => earlier.FileHash == fileHash &&
                              (earlier.ImportStatus == ImportStatus.Completed ||
                               earlier.ImportStatus == ImportStatus.CompletedWithErrors))
            .Select(earlier => (long?)earlier.Id)
            .FirstOrDefaultAsync();

        if (earlierBatchId is not null)
            return ImportResult.AlreadyImported(earlierBatchId.Value);
        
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

        var numbersByPhone = new Dictionary<string, InventoryNumber>();
        
        var seenAuditIds = new HashSet<long>();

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

                batch.TotalRows++;

                if (!StatusRowConverter.TryConvert(textRow, positions, out var row, out var error))
                {
                    AddRowError(batch, textRow, error);
                    continue;
                }
                
                // Same AUDIT_ID earlier in this file, or already stored by an earlier import:
                // the change is already known, so it is counted, not stored again (overlaps and retries are safe).
                if (!seenAuditIds.Add(row.AuditId) ||
                    await dbContext.StatusHistory.AnyAsync(history => history.SourceAuditId == row.AuditId))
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
                
                var number = await FindOrCreateNumberAsync(row, numbersByPhone);

                dbContext.StatusHistory.Add(new StatusHistory
                {
                    SourceAuditId = row.AuditId,
                    InventoryNumber = number, // object, not Id: a new number has no Id until saved
                    StatusId = row.StateId,
                    NumberTypeId = row.NumberTypeId,
                    CustomerId = row.CustomerId,
                    PoolType = row.PoolType,
                    ChangedAt = row.ChangedAtUtc,
                    ImportBatchId = batch.Id, // already saved, so its Id is real
                    SourceRowNumber = row.LineNumber
                });
                batch.InsertedRows++;
            }

            // The loop never ran: not even a header row.
            if (positions is null)
                throw new InvalidImportFileException("The file is empty.");

            if (batch.FailedRows == 0)
            {
                batch.ImportStatus = ImportStatus.Completed;
            }
            else if (batch.InsertedRows > 0)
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

        batch.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        return ImportResult.Imported(batch.Id);
    }

    /// <summary>
    /// Returns the InventoryNumber for the row's phone number: from this import's cache,
    /// from the database, or newly created (added to the change tracker, saved later).
    /// </summary>
    private async Task<InventoryNumber> FindOrCreateNumberAsync(
        ParsedRow row, Dictionary<string, InventoryNumber> numbersByPhone)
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