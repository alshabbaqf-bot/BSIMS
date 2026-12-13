using BSIMS.ViewModels.Anomalies;

namespace BSIMS.ViewModels.Shared;

/// <summary>Data for the shared status-history table (_NumberHistoryTable).</summary>
/// <param name="StartHistoryId">Row marked "Start"; null when nothing is marked.</param>
/// <param name="TriggerHistoryId">Row marked "Trigger"; null when nothing is marked.</param>
public sealed record NumberHistoryTableViewModel(
    IReadOnlyList<NumberHistoryRowViewModel> Rows,
    long? StartHistoryId = null,
    long? TriggerHistoryId = null);