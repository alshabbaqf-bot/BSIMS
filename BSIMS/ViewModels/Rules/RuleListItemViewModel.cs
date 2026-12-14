using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Rules;

/// <summary>One row of the rules page; severity and version come from the current (highest) version.</summary>
public sealed record RuleListItemViewModel(
    int Id,
    string RuleCode,
    string Name,
    Severity Severity,
    bool IsActive,
    int VersionNumber,
    DateTime LastChangedAt,
    string LastChangedBy,
    int OpenAnomalies);