namespace BSIMS.Services.Detection;

/// <summary>
/// One allowed lifecycle step from one status to another.
/// A record compares by value, so it can be looked up in a <see cref="HashSet{T}"/>.
/// </summary>
/// <param name="FromStatusId">Status before the change.</param>
/// <param name="ToStatusId">Status after the change.</param>
public sealed record StatusTransition(int FromStatusId, int ToStatusId);