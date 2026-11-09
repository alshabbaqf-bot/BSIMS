namespace BSIMS.Models.Import;

/// <summary>Processing state of an import batch.</summary>
public enum ImportStatus
{
    Processing,
    Completed,
    CompletedWithErrors,
    Failed
}