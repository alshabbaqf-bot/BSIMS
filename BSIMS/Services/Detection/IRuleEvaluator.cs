using BSIMS.Models.Rules;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Detection;

/// <summary>
/// Checks one kind of rule against a number's history. The engine calls every rule through this
/// contract, so a new kind of rule needs one new class and one registration, and no engine change.
/// Implementations must be pure: no database access and no changes to their input.
/// </summary>
public interface IRuleEvaluator
{
    /// <summary>The kind of rule this evaluator handles; rules are matched to evaluators by it.</summary>
    RuleType RuleType { get; }

    /// <summary>
    /// Reads and checks the rule's settings from the active version's JSON. Called once per run.
    /// </summary>
    /// <param name="configurationJson">The configuration JSON of the active rule version.</param>
    /// <returns>The settings, later passed back to <see cref="Evaluate"/>.</returns>
    object ReadSettings(string configurationJson);

    /// <summary>
    /// Checks one number's full history and returns every problem found (none if all is fine).
    /// </summary>
    /// <param name="numberHistory">The number and its status changes, oldest first.</param>
    /// <param name="settings">The object returned by <see cref="ReadSettings"/> for this run.</param>
    /// <param name="referenceData">Database data shared by all rules, loaded once per run.</param>
    IEnumerable<AnomalyCandidate> Evaluate(
        NumberHistory numberHistory,
        object settings,
        DetectionReferenceData referenceData);
}