using BSIMS.Models.Reference;

namespace BSIMS.Services.Detection;

/// <summary>
/// One status change of a number, as the rule evaluators see it.
/// A read-only copy of a <c>StatusHistory</c> row plus the line category of its number type,
/// so evaluators never need to query the database.
/// </summary>
/// <param name="HistoryId">Id of the <c>StatusHistory</c> row; stored on an anomaly as its start or trigger.</param>
/// <param name="SourceAuditId">Id of the change in the imported file; second sort key when two changes share <paramref name="ChangedAt"/>.</param>
/// <param name="StatusId">Status after this change.</param>
/// <param name="NumberTypeId">Number type at this change.</param>
/// <param name="LineCategory">Mobile or FixedLine, copied from <c>NumberTypes</c>; can change over a number's life.</param>
/// <param name="CustomerId">Customer at this change; null when not assigned.</param>
/// <param name="PoolType">Pool at this change, e.g. Web or Consumer; null when unknown.</param>
/// <param name="ChangedAt">When the change happened, in UTC.</param>
public sealed record HistoryEntry(
    long HistoryId,
    long SourceAuditId,
    int StatusId,
    int NumberTypeId,
    LineCategory LineCategory,
    string? CustomerId,
    string? PoolType,
    DateTime ChangedAt);