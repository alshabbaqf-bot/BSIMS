namespace BSIMS.Services.Import;

/// <summary>
/// Column names of the status-history extract (one row per status change).
/// Kept in one place so the reader, the header check and error messages
/// always use the same spelling.
/// </summary>
public static class StatusHistoryFileColumns
{
    public const string AuditId = "AUDIT_ID";
    public const string PhoneNumber = "PHONE_NUMBER";
    public const string StateId = "STATE_ID";
    public const string ModifiedTime = "MOD_T";
    public const string NumberType = "BTC_NUM_TYPE";
    public const string CustomerId = "BTC_CUSTOMER_ID";
    public const string PoolType = "POOL_TYPE";
    public const string IsBtcNumber = "IS_BTC_NUMBER";
    public const string VanityCategory = "VANITY_CATEGORY";

    /// <summary>All expected columns, in extract order.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        AuditId, PhoneNumber, StateId, ModifiedTime, NumberType,
        CustomerId, PoolType, IsBtcNumber, VanityCategory
    ];
}