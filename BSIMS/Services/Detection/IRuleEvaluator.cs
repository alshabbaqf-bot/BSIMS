using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Detection;

/// <summary>
/// Checks one kind of rule (one <see cref="Models.Rules.Enums.RuleType"/>) against a number's history.
/// Implementations must be pure: no database access and no changes to their input,
/// so the same history and settings always give the same result.
/// A new kind of rule = one new class implementing this interface + one registration.
/// </summary>
public interface IRuleEvaluator
{
    /// <summary>The kind of rule this evaluator handles; the engine uses it to match rules to evaluators.</summary>
    RuleType RuleType { get; }

    /// <summary>
    /// Reads and checks the rule's JSON settings. Called once per run for each active rule.
    /// </summary>
    /// <param name="configurationJson">The <c>ConfigurationJson</c> of the active rule version.</param>
    /// <returns>The settings object that is later passed back in <see cref="ActiveRule.Settings"/>.</returns>
    object ReadSettings(string configurationJson);

    /// <summary>
    /// Checks one number's full history and returns every problem found (none if all is fine).
    /// </summary>
    IEnumerable<AnomalyCandidate> Evaluate(
        NumberHistory numberHistory,
        ActiveRule rule,
        DetectionReferenceData referenceData);
}

// (for me) Settings is "object" for now, so each evaluator would need a cast.
// Step 4 adds a small generic base class that does the cast once, in one place.