using BSIMS.ViewModels.Anomalies;

namespace BSIMS.ViewModels.Numbers;

/// <summary>Everything stored for one number: current state, full history and its anomalies.</summary>
/// <param name="CurrentStatusSinceUtc">When the number entered its current status.</param>
public sealed record NumberDetailsViewModel(
    string PhoneNumber,
    bool IsBtcNumber,
    int? VanityCategory,
    string? CurrentStatusCode,
    DateTime? CurrentStatusSinceUtc,
    IReadOnlyList<NumberHistoryRowViewModel> History,
    IReadOnlyList<AnomalyListItemViewModel> Anomalies)
{
    /// <summary>Newest status change: gives the current number type and customer.</summary>
    public NumberHistoryRowViewModel? Latest => History.Count > 0 ? History[^1] : null;
}