using BSIMS.Models.Import;

namespace BSIMS.ViewModels.Dashboard;

/// <summary>One row of "Last uploads".</summary>
/// <param name="NewAnomalies">New anomalies from this upload's completed detection run; null = no completed run.</param>
public sealed record RecentUploadViewModel(
    long Id,
    string FileName,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    ImportStatus Status,
    int TotalRows,
    int? NewAnomalies);