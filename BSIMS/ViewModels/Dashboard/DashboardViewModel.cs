using BSIMS.Models.Anomalies;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Dashboard;

/// <summary>Everything the dashboard shows. Read-only; built by <c>IDashboardService</c>.</summary>
/// <param name="LastUploadAtUtc">Completion time of the latest successful upload; null = nothing uploaded yet.</param>
/// <param name="OpenBySeverity">Open anomalies per severity; every severity present (0 when none).</param>
/// <param name="ByWorkflowStatus">All anomalies per workflow status; every status present (0 when none).</param>
public sealed record DashboardViewModel(
    DateTime? LastUploadAtUtc,
    int TotalAnomalies,
    int OpenAnomalies,
    int NumbersMonitored,
    int StatusChangesStored,
    IReadOnlyDictionary<Severity, int> OpenBySeverity,
    IReadOnlyDictionary<AnomalyWorkflowStatus, int> ByWorkflowStatus,
    IReadOnlyList<RuleSummaryViewModel> Rules,
    IReadOnlyList<RecentAnomalyViewModel> RecentAnomalies,
    IReadOnlyList<RecentUploadViewModel> RecentUploads,
    LastDetectionRunViewModel? LastDetectionRun)
{
    public int ClosedAnomalies => TotalAnomalies - OpenAnomalies;
    public int HighSeverityOpen => OpenBySeverity[Severity.High];
}