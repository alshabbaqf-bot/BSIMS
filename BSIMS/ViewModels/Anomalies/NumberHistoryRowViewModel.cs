namespace BSIMS.ViewModels.Anomalies;

/// <summary>One status change of the anomaly's number, as shown on the details page.</summary>
public sealed record NumberHistoryRowViewModel(
    long Id,
    DateTime ChangedAtUtc,
    string StatusCode,
    string NumberTypeName,
    string? CustomerId,
    string? PoolType,
    string FileName);