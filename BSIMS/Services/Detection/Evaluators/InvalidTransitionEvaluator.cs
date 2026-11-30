using System.Text.Json;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Finds status steps that the lifecycle does not allow (not in the allowed transitions list).
/// Steps from or to excluded statuses, and rows that repeat the same status, are not checked.
/// </summary>
public sealed class InvalidTransitionEvaluator : IRuleEvaluator
{
    // Matches camelCase JSON names ("excludedStatusIds") to the record's properties.
    private static readonly JsonSerializerOptions SettingsJsonOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public RuleType RuleType => RuleType.InvalidTransition;

    /// <summary>
    /// Reads the excluded statuses once per run and returns them as a set for fast lookups.
    /// </summary>
    /// <param name="configurationJson">The configuration JSON of the active rule version.</param>
    /// <exception cref="InvalidOperationException">The list of excluded statuses is missing.</exception>
    public object ReadSettings(string configurationJson)
    {
        InvalidTransitionSettings? settings =
            JsonSerializer.Deserialize<InvalidTransitionSettings>(configurationJson, SettingsJsonOptions);

        // An empty list is valid (nothing excluded); a missing list is a configuration mistake.
        if (settings?.ExcludedStatusIds is null)
        {
            throw new InvalidOperationException(
                "The invalid transition settings are invalid: the list of excluded statuses is missing.");
        }

        return new HashSet<int>(settings.ExcludedStatusIds);
    }

    /// <summary>
    /// Checks every step between two neighbouring changes against the allowed transitions.
    /// </summary>
    /// <param name="numberHistory">The number and its status changes, oldest first.</param>
    /// <param name="settings">The excluded statuses (from <see cref="ReadSettings"/>).</param>
    /// <param name="referenceData">Holds the allowed transitions.</param>
    public IEnumerable<AnomalyCandidate> Evaluate(
        NumberHistory numberHistory,
        object settings,
        DetectionReferenceData referenceData)
    {
        // This evaluator created the set in ReadSettings, so the cast is safe.
        var excludedStatusIds = (HashSet<int>)settings;
        IReadOnlyList<HistoryEntry> entries = numberHistory.Entries;

        // Start at the second entry: the first has no earlier change in the history to compare with.
        for (int index = 1; index < entries.Count; index++)
        {
            HistoryEntry previousEntry = entries[index - 1];
            HistoryEntry currentEntry = entries[index];

            // Same status again = another field changed, not a status step.
            if (previousEntry.StatusId == currentEntry.StatusId)
            {
                continue;
            }

            // Statuses with unknown meaning cannot be judged.
            if (excludedStatusIds.Contains(previousEntry.StatusId) || excludedStatusIds.Contains(currentEntry.StatusId))
            {
                continue;
            }

            var step = new StatusTransition(previousEntry.StatusId, currentEntry.StatusId);
            if (referenceData.AllowedTransitions.Contains(step))
            {
                continue;
            }

            yield return new AnomalyCandidate(
                StartHistoryId: previousEntry.HistoryId,
                TriggerHistoryId: currentEntry.HistoryId,
                Evidence: new
                {
                    FromStatusId = previousEntry.StatusId,
                    ToStatusId = currentEntry.StatusId,
                    FromChangedAt = previousEntry.ChangedAt,
                    ToChangedAt = currentEntry.ChangedAt
                });
        }
    }
}