using BSIMS.Models.Identity;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Models.Rules;

/// <summary>
/// A business rule. Its configurable values live in RuleVersions; the active version
/// is the one with the highest VersionNumber.
/// </summary>
public class Rule
{
    public int Id { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Selects the evaluator. A rule never changes type.</summary>
    public RuleType RuleType { get; set; }

    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<RuleVersion> Versions { get; set; } = new List<RuleVersion>();
}