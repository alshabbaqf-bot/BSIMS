namespace BSIMS.Services.Detection;

/// <summary>
/// Everything a rule evaluator needs about one number: its fixed facts and its full status history.
/// Built by the detection engine from one query; evaluators only read it.
/// </summary>
/// <param name="InventoryNumberId">Id of the <c>InventoryNumbers</c> row; part of the deduplication key.</param>
/// <param name="IsBtcNumber">False for non-BTC numbers (shorter quarantine period).</param>
/// <param name="VanityCategory">Vanity level 1–6; null for non-vanity numbers (used by the post-quarantine rule).</param>
/// <param name="Entries">
/// All status changes, oldest first: by <c>ChangedAt</c>, then <c>SourceAuditId</c>.
/// Evaluators rely on this order.
/// </param>
public sealed record NumberHistory(
    long InventoryNumberId,
    bool IsBtcNumber,
    int? VanityCategory,
    IReadOnlyList<HistoryEntry> Entries);

// (for me) No PhoneNumber here on purpose (YAGNI): anomalies link to the number by Id,
// and no rule looks at the digits. Add it later only if a rule really needs it.