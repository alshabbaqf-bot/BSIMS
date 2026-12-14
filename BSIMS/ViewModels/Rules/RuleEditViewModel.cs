using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Rules;

/// <summary>Everything the edit page shows: the rule, its current version, the form values and the history.</summary>
public sealed record RuleEditViewModel(
    int Id,
    string RuleCode,
    string Name,
    string? Description,
    Severity Severity,
    bool IsActive,
    int VersionNumber,
    string SettingsHint,
    IReadOnlyList<RuleVersionViewModel> Versions,
    RuleEditInput Input);