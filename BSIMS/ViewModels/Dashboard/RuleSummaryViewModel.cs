using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Dashboard;

/// <summary>One row of "Anomalies by rule". Severity = the rule's active version.</summary>
public sealed record RuleSummaryViewModel(int RuleId, string Name, Severity Severity, int Open, int Total);