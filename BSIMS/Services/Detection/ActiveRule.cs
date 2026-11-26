namespace BSIMS.Services.Detection;

/// <summary>
/// A rule as the detection engine uses it during one run: the active (highest) version,
/// with its settings already read from JSON.
/// </summary>
/// <param name="RuleId">Id of the rule; part of the deduplication key (stays the same across versions).</param>
/// <param name="RuleVersionId">Id of the version that is active for this run; stored on each new anomaly.</param>
/// <param name="RuleCode">Readable code, e.g. QUARANTINE_EARLY_EXIT; used in log and error messages.</param>
/// <param name="Settings">The rule's settings, created once per run by <see cref="IRuleEvaluator.ReadSettings"/>.</param>
public sealed record ActiveRule(
    int RuleId,
    int RuleVersionId,
    string RuleCode,
    object Settings);