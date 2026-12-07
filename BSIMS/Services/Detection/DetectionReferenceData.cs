namespace BSIMS.Services.Detection;

/// <summary>
/// Data from the database that rules need, loaded once per detection run by the engine,
/// so evaluators never query the database themselves.
/// </summary>
/// <param name="AllowedTransitions">The active allowed status steps of the lifecycle.</param>
/// <param name="EvaluatedAtUtc">The run time; rules that check "still in a status" compare with it, so every number in a run uses the same "today".</param>
public sealed record DetectionReferenceData(
    IReadOnlySet<StatusTransition> AllowedTransitions,
    DateTime EvaluatedAtUtc);