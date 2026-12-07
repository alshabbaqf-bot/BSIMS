using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Finds numbers that went from QUARANTINED straight to ASSIGNED for a different customer.
/// Going back to the same customer is a reconnection and is allowed at any time.
/// </summary>
public sealed class QuarantineOwnerMismatchEvaluator : IRuleEvaluator
{
    private const int QuarantinedStatusId = 3;
    private const int AssignedStatusId = 2;
    
    // This rule has no settings, so ReadSettings returns this placeholder.
    private static readonly object NoSettings = new();

    /// <inheritdoc />
    public RuleType RuleType => RuleType.QuarantineReassignOwner;

    /// <summary>This rule has no settings (its configuration JSON is <c>{}</c>), so there is nothing to read.</summary>
    public object ReadSettings(string configurationJson) => NoSettings;

    /// <summary>
    /// Checks one number's history and returns an anomaly candidate for every quarantine
    /// that was followed by an assignment to another customer.
    /// </summary>
    /// <param name="numberHistory">The number and its status changes, oldest first.</param>
    public IEnumerable<AnomalyCandidate> Evaluate(NumberHistory numberHistory, object settings, DetectionReferenceData referenceData)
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

            // Only a direct reassignment matters; other next statuses are checked by other rules.
            HistoryEntry nextEntry = entries[index + 1];
            if (nextEntry.StatusId != AssignedStatusId)
            {
                continue;
            }

            // Without both customers the owner cannot be compared, so nothing is reported.
            if (string.IsNullOrEmpty(quarantineEntry.CustomerId) || string.IsNullOrEmpty(nextEntry.CustomerId))
            {
                continue;
            }

            // Customer IDs are codes: compared exactly, character by character.
            if (string.Equals(quarantineEntry.CustomerId, nextEntry.CustomerId, StringComparison.Ordinal))
            {
                continue;
            }

            yield return new AnomalyCandidate(
                StartHistoryId: quarantineEntry.HistoryId,
                TriggerHistoryId: nextEntry.HistoryId,
                Evidence: new
                {
                    QuarantinedAt = quarantineEntry.ChangedAt,
                    ReassignedAt = nextEntry.ChangedAt,
                    PreviousCustomerId = quarantineEntry.CustomerId,
                    NewCustomerId = nextEntry.CustomerId
                });
        }
    }
}