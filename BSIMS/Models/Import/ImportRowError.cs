namespace BSIMS.Models.Import;

/// <summary>A CSV row that was skipped during import, with the reason it was rejected.</summary>
public class ImportRowError
{
    public long Id { get; set; }

    public long ImportBatchId { get; set; }
    public ImportBatch ImportBatch { get; set; } = null!;

    public int SourceRowNumber { get; set; }

    /// <summary>The original CSV line as read from the file.</summary>
    public string? RawData { get; set; }

    public string ErrorMessage { get; set; } = string.Empty;
}