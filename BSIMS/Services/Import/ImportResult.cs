namespace BSIMS.Services.Import;

/// <summary>
/// Outcome of an upload: the new import batch, or the earlier successful import
/// that already contains exactly the same file (nothing was imported).
/// </summary>
public sealed record ImportResult(long? BatchId, long? AlreadyImportedBatchId)
{
    public static ImportResult Imported(long batchId) => new(batchId, null);

    public static ImportResult AlreadyImported(long earlierBatchId) => new(null, earlierBatchId);
}