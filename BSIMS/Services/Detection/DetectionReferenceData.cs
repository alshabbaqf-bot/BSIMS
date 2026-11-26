namespace BSIMS.Services.Detection;

/// <summary>
/// Reference data loaded from the database once per detection run and shared by all evaluators,
/// so evaluators never query the database themselves.
/// </summary>
/// <param name="AllowedTransitions">Active allowed status pairs (from <c>AllowedTransitions</c>).</param>
public sealed record DetectionReferenceData(
    IReadOnlySet<StatusTransition> AllowedTransitions);