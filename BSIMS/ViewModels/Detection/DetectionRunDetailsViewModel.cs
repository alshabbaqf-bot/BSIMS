using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Detection;

/// <summary>Read-only data for the detection run result page.</summary>
public sealed record DetectionRunDetailsViewModel(
    long Id,
    DetectionRunStatus RunStatus,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int NumbersEvaluated,
    int NewAnomalies,
    int ExistingAnomalies,
    string? ErrorMessage,
    IReadOnlyList<RunAnomalyViewModel> Anomalies);