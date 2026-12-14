using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Rules;

/// <summary>Values posted by the edit form. Checks are done in the rule service.</summary>
public sealed class RuleEditInput
{
    public Severity Severity { get; set; }
    public bool IsActive { get; set; }

    // Nullable on purpose: a non-nullable string would get an automatic "required" error before the service can explain it.
    public string? SettingsJson { get; set; }
    public string? Reason { get; set; }

    /// <summary>The version shown when the page was opened; a newer saved version means a conflict.</summary>
    public int SeenVersionNumber { get; set; }
}