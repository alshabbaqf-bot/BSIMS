using BSIMS.Models.Identity;

namespace BSIMS.Models.Import;

/// <summary>One uploaded extract file and the outcome of importing it.</summary>
public class ImportBatch
{
    public long Id { get; set; }
    public string FileName { get; set; } = string.Empty;

    /// <summary>SHA-256 of the file content. Blocks re-importing a file that already completed.</summary>
    public string FileHash { get; set; } = string.Empty;

    public string ImportedByUserId { get; set; } = string.Empty;
    public ApplicationUser ImportedByUser { get; set; } = null!;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public ImportStatus ImportStatus { get; set; } = ImportStatus.Processing;

    public int TotalRows { get; set; }
    public int InsertedRows { get; set; }
    public int DuplicateRows { get; set; }
    public int FailedRows { get; set; }

    /// <summary>Reason the whole file failed (e.g. wrong headers). Row-level problems go to ImportRowErrors.</summary>
    public string? ErrorMessage { get; set; }

    public ICollection<ImportRowError> RowErrors { get; set; } = new List<ImportRowError>();
}