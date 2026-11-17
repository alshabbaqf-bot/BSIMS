namespace BSIMS.Services.Import;

/// <summary>
/// One valid row of the extract, converted from text to typed values.
/// Immutable: once a row has been validated it cannot be changed.
/// </summary>
/// <param name="LineNumber">Line in the source file (header = 1); saved as SourceRowNumber for tracing.</param>
/// <param name="AuditId">Source poid_id0; becomes StatusHistory.SourceAuditId.</param>
/// <param name="PhoneNumber">Normalised to 8 digits.</param>
/// <param name="StateId">Source state_id; becomes StatusHistory.StatusId.</param>
/// <param name="ChangedAtUtc">MOD_T converted from Unix seconds to UTC.</param>
/// <param name="NumberTypeId">Source BTC_NUM_TYPE.</param>
/// <param name="CustomerId">Null when the number has no customer.</param>
/// <param name="PoolType">Null when empty in the file.</param>
/// <param name="IsBtcNumber">1 = Batelco number, 0 = ported-in/other.</param>
/// <param name="VanityCategory">Null = non-vanity number.</param>
public sealed record StatusChangeRow(
    int LineNumber,
    long AuditId,
    string PhoneNumber,
    int StateId,
    DateTime ChangedAtUtc,
    int NumberTypeId,
    string? CustomerId,
    string? PoolType,
    bool IsBtcNumber,
    int? VanityCategory);