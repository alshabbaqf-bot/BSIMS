using BSIMS.Models.Import;

namespace BSIMS.ViewModels.Import;

/// <summary>Read-only summary of one import, shown after an upload.</summary>
public sealed record ImportDetailsViewModel(
    long Id,
    string FileName,
    ImportStatus Status,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int TotalRows,
    int InsertedRows,
    int DuplicateRows,
    int FailedRows,
    string? ErrorMessage,
    IReadOnlyList<RowErrorViewModel> RowErrors)
{
    /// <summary>The latest detection run for this upload; null when detection did not run.</summary>
    public ImportDetectionViewModel? Detection { get; init; }
}