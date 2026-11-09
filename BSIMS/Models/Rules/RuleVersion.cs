using BSIMS.Models.Identity;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Models.Rules;

/// <summary>
/// An immutable snapshot of a rule's settings. Editing a rule creates a new version,
/// so every anomaly keeps a link to the exact settings that detected it.
/// </summary>
public class RuleVersion
{
    public int Id { get; set; }

    public int RuleId { get; set; }
    public Rule Rule { get; set; } = null!;

    public int VersionNumber { get; set; }

    /// <summary>Rule settings as JSON (jsonb). Shape depends on the rule's RuleType.</summary>
    public string ConfigurationJson { get; set; } = "{}";

    public Severity Severity { get; set; }
    public string? ChangeReason { get; set; }

    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}