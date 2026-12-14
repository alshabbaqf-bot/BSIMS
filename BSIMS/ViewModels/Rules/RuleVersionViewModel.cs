using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Rules;

/// <summary>One entry of a rule's version history.</summary>
public sealed record RuleVersionViewModel(
    int VersionNumber,
    Severity Severity,
    string SettingsJson,
    string? ChangeReason,
    string CreatedBy,
    DateTime CreatedAt);