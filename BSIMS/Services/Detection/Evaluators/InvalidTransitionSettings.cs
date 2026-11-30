namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Settings of the invalid transition rule, read from the active rule version's JSON.
/// </summary>
/// <param name="ExcludedStatusIds">Statuses with unknown meaning; steps from or to them are not checked.</param>
public sealed record InvalidTransitionSettings(int[]? ExcludedStatusIds);