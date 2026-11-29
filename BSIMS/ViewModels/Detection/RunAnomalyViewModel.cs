using BSIMS.Models.Anomalies;

namespace BSIMS.ViewModels.Detection;

/// <summary>One anomaly found by a detection run, as listed on the run's result page.</summary>
public sealed record RunAnomalyViewModel(
    long Id,
    string PhoneNumber,
    string RuleName,
    DateTime DetectedAt,
    AnomalyWorkflowStatus WorkflowStatus);