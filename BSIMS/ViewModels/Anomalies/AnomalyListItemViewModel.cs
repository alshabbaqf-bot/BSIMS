using BSIMS.Models.Anomalies;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Anomalies;

/// <summary>One row of the anomaly list.</summary>
/// <param name="LastChangedAtUtc">Last status change made by a user; null while nobody has changed it.</param>
public sealed record AnomalyListItemViewModel(
    long Id,
    string PhoneNumber,
    string RuleName,
    Severity Severity,
    DateTime DetectedAtUtc,
    AnomalyWorkflowStatus Status,
    DateTime? LastChangedAtUtc,
    int NoteCount);