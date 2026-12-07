namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Settings of the quarantine early exit rule, read from the active rule version's JSON.
/// </summary>
/// <param name="MobileDays">Required quarantine days for BTC mobile numbers.</param>
/// <param name="FixedLineDays">Required quarantine days for BTC fixed-line numbers.</param>
/// <param name="NonBtcDays">Required quarantine days for non-BTC numbers (any line category).</param>
public sealed record QuarantineEarlyExitSettings(int MobileDays, int FixedLineDays, int NonBtcDays);