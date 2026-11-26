using BSIMS.Models.Reference;
using BSIMS.Services.Time;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Finds numbers that left quarantine too early: the first change after QUARANTINED puts the number
/// back into circulation (UNASSIGNED or RANDOM) before the required quarantine period has passed.
/// Days are counted as Bahrain calendar days.
/// </summary>
public sealed class QuarantineEarlyExitEvaluator
{
    // First version: settings are fixed here; later they are read from the rule version.
    private const int MobileDays = 90;
    private const int FixedLineDays = 180;
    private const int NonBtcDays = 30;

    private const int QuarantinedStatusId = 3;
    private const int UnassignedStatusId = 4;
    private const int RandomStatusId = 14;

    /// <summary>Statuses that put a number back into circulation; reaching one too early is an anomaly.</summary>
    private static readonly HashSet<int> ExitStatusIds = new() { UnassignedStatusId, RandomStatusId };
    
        /// <summary>
    /// Checks one number's history and returns an anomaly candidate for every quarantine
    /// that was left too early. A number that is still in quarantine is not reported.
    /// </summary>
    /// <param name="numberHistory">The number and its status changes, oldest first.</param>
    public IEnumerable<AnomalyCandidate> Evaluate(NumberHistory numberHistory)
    {
        IReadOnlyList<HistoryEntry> entries = numberHistory.Entries;

        // Stop before the last entry: it has no next change to compare with.
        for (int index = 0; index < entries.Count - 1; index++)
        {
            HistoryEntry quarantineEntry = entries[index];
            if (quarantineEntry.StatusId != QuarantinedStatusId)
            {
                continue;
            }

            // Only the first change after quarantine counts. Other next statuses
            // (e.g. ASSIGNED, unknown statuses) are not an early exit for this rule.
            HistoryEntry nextEntry = entries[index + 1];
            if (!ExitStatusIds.Contains(nextEntry.StatusId))
            {
                continue;
            }

            int requiredDays = GetRequiredDays(quarantineEntry, numberHistory.IsBtcNumber);
            DateTime earliestAllowedExit = GetEarliestAllowedExit(quarantineEntry.ChangedAt, requiredDays);
            DateTime exitedAtBahrain = BahrainTime.FromUtc(nextEntry.ChangedAt);

            if (exitedAtBahrain >= earliestAllowedExit)
            {
                continue;
            }

            // Calendar day of the exit, counting the quarantine day as day 0.
            int daysInQuarantine = (exitedAtBahrain.Date - BahrainTime.FromUtc(quarantineEntry.ChangedAt).Date).Days;

            yield return new AnomalyCandidate(
                StartHistoryId: quarantineEntry.HistoryId,
                TriggerHistoryId: nextEntry.HistoryId,
                Evidence: new
                {
                    QuarantinedAt = quarantineEntry.ChangedAt,
                    ExitedAt = nextEntry.ChangedAt,
                    ExitStatusId = nextEntry.StatusId,
                    DaysInQuarantine = daysInQuarantine,
                    RequiredDays = requiredDays,
                    LineCategory = quarantineEntry.LineCategory.ToString(),
                    numberHistory.IsBtcNumber
                });
        }
    }
    
    /// <summary>
    /// Returns how many days a number must stay in quarantine.
    /// Non-BTC numbers always use the non-BTC period; otherwise the line category at the time of quarantine decides.
    /// </summary>
    /// <param name="quarantineEntry">The QUARANTINED change (its line category is the one that counts).</param>
    /// <param name="isBtcNumber">Whether the number is a BTC number.</param>
    private static int GetRequiredDays(HistoryEntry quarantineEntry, bool isBtcNumber)
    {
        if (!isBtcNumber)
        {
            return NonBtcDays;
        }

        return quarantineEntry.LineCategory == LineCategory.Mobile ? MobileDays : FixedLineDays;
    }

    /// <summary>
    /// Returns the first moment (Bahrain time) at which the number may leave quarantine:
    /// midnight at the start of the day after the last required day.
    /// The quarantine day itself is day 0, so a change on the last required day is still early.
    /// </summary>
    /// <param name="quarantinedAtUtc">When the number entered quarantine, in UTC.</param>
    /// <param name="requiredDays">Required quarantine period in days.</param>
    private static DateTime GetEarliestAllowedExit(DateTime quarantinedAtUtc, int requiredDays)
    {
        // .Date drops the time of day, so we count calendar days, not 24-hour periods.
        DateTime quarantineDate = BahrainTime.FromUtc(quarantinedAtUtc).Date;

        // (for me) "+ 1" = start day counts as day 0. If the mentor says the start day is day 1,
        // remove the "+ 1" here (and only here).
        return quarantineDate.AddDays(requiredDays + 1);
    }
}