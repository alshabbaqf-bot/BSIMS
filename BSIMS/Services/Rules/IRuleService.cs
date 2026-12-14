using BSIMS.ViewModels.Rules;

namespace BSIMS.Services.Rules;

/// <summary>Lists and changes detection rules (Admin only).</summary>
public interface IRuleService
{
    /// <summary>All rules with their current version and open anomaly count.</summary>
    Task<IReadOnlyList<RuleListItemViewModel>> GetListAsync();

    /// <summary>
    /// The edit page for one rule; null if it does not exist.
    /// <paramref name="postedInput"/> keeps what the admin typed after a failed save.
    /// </summary>
    Task<RuleEditViewModel?> GetEditAsync(int ruleId, RuleEditInput? postedInput = null);

    /// <summary>
    /// Saves a change. Severity or settings → new rule version; Active only → the rule row.
    /// Settings are checked by the rule's evaluator first. Every save is audited.
    /// </summary>
    Task<RuleSaveResult> SaveAsync(int ruleId, RuleEditInput input, string userId);
}