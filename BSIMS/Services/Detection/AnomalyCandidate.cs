namespace BSIMS.Services.Detection;

/// <summary>
/// A possible anomaly reported by a rule evaluator for one number.
/// The detection engine adds the number, rule version and run, builds the deduplication key
/// and decides whether it is new or already exists.
/// </summary>
/// <param name="StartHistoryId">
/// The status change where the problem started (e.g. the QUARANTINED change); null if not applicable.
/// </param>
/// <param name="TriggerHistoryId">
/// The status change that broke the rule (e.g. the early UNASSIGNED change); null while the problem is still open.
/// At least one of the two Ids must be set, because the deduplication key uses
/// <c>TriggerHistoryId ?? StartHistoryId</c>.
/// </param>
/// <param name="Evidence">
/// Rule-specific facts that explain the anomaly (usually an anonymous object).
/// Serialized to <c>Anomalies.EvidenceJson</c> by the engine; also used to build the description shown to users.
/// </param>
public sealed record AnomalyCandidate(
    long? StartHistoryId,
    long? TriggerHistoryId,
    object Evidence);

// (for me) No InventoryNumberId / RuleVersionId here: the engine already knows them
// (it called the evaluator), so returning them again could only create mismatches.