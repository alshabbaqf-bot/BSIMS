using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Detection;

/// <summary>Read-only data for the detection run result page.</summary>
public sealed record DetectionRunDetailsViewModel(
    long Id,
    DetectionRunStatus RunStatus,
    DetectionTriggerType TriggerType,
    long? ImportBatchId,
    string StartedBy,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int NumbersEvaluated,
    int NewAnomalies,
    int ExistingAnomalies,
    string? ErrorMessage,
    IReadOnlyList<RunAnomalyViewModel> Anomalies)
{
    /// <summary>Where "Back" goes: the page the run was started or opened from. Set by the controller.</summary>
    public string? BackUrl { get; init; }
}