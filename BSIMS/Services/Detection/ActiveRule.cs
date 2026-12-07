namespace BSIMS.Services.Detection;

/// <summary>
/// A rule prepared for one detection run: its active version, the evaluator that checks it
/// and its settings, already read.
/// </summary>
/// <param name="RuleId">Id of the rule; part of the deduplication key (the same for all versions).</param>
/// <param name="RuleVersionId">Id of the active version; stored on each new anomaly.</param>
/// <param name="Evaluator">The evaluator for the rule's type.</param>
/// <param name="Settings">The rule's settings, read once for the run.</param>
public sealed record ActiveRule(
    int RuleId,
    int RuleVersionId,
    IRuleEvaluator Evaluator,
    object Settings);