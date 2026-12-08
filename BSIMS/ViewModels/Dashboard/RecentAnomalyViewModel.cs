using BSIMS.Models.Anomalies;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Dashboard;

/// <summary>One row of "Recent anomalies".</summary>
public sealed record RecentAnomalyViewModel(
    long Id,
    string PhoneNumber,
    string RuleName,
    Severity Severity,
    DateTime DetectedAtUtc,
    AnomalyWorkflowStatus Status);