using BSIMS.Models.Anomalies;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Anomalies;

/// <summary>Everything the anomaly details page shows.</summary>
/// <param name="StartHistoryId">History row where the checked period began (highlighted).</param>
/// <param name="TriggerHistoryId">History row that broke the rule (highlighted).</param>
/// <param name="Version">Row version (xmin) when the page was loaded; sent back with a status change.</param>
public sealed record AnomalyDetailsViewModel(
    long Id,
    string PhoneNumber,
    string RuleName,
    string? RuleDescription,
    int RuleVersionNumber,
    Severity Severity,
    AnomalyWorkflowStatus Status,
    DateTime DetectedAtUtc,
    long DetectionRunId,
    IReadOnlyList<EvidenceItemViewModel> Evidence,
    long? StartHistoryId,
    long? TriggerHistoryId,
    IReadOnlyList<NumberHistoryRowViewModel> NumberHistory,
    IReadOnlyList<WorkflowEntryViewModel> WorkflowHistory,
    IReadOnlyList<NoteViewModel> Notes,
    uint Version)
{
    /// <summary>Address of "Back to anomalies": the list with the filters it was opened from. Set by the controller.</summary>
    public string? BackUrl { get; init; }
}