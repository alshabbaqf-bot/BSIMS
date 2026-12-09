using BSIMS.Models.Anomalies;

namespace BSIMS.ViewModels.Anomalies;

/// <summary>One workflow status change of an anomaly.</summary>
/// <param name="ChangedByName">Full name of the user; null for the first entry written by detection.</param>
public sealed record WorkflowEntryViewModel(
    AnomalyWorkflowStatus? PreviousStatus,
    AnomalyWorkflowStatus NewStatus,
    string? Reason,
    string? ChangedByName,
    DateTime ChangedAtUtc);