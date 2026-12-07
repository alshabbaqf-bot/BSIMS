using System.Text.Json;
using BSIMS.Models.Rules.Enums;
using BSIMS.Services.Time;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Settings of a "maximum days in a status" rule, read from the rule version's JSON
/// (for example <c>{ "statusId": 14, "maxDays": 20, "expectedNextStatusId": 4 }</c>).
/// </summary>
/// <remarks>
/// <c>expectedNextStatusId</c> is not read here on purpose: a wrong next status is already
/// reported by the invalid transition rule (one problem = one rule). Extra JSON properties are ignored.
/// </remarks>
public sealed record MaxDaysInStatusSettings(int StatusId, int MaxDays);

/// <summary>
/// Finds numbers that stayed in one status (RANDOM) longer than allowed,
/// either because they left it too late or because they are still in it.
/// </summary>
/// <remarks>
/// Days are Bahrain calendar days and the day the number entered the status is day 1,
/// the same convention as the quarantine rule: with 20 allowed days, leaving on day 21 is still on time.
/// </remarks>
public sealed class MaxDaysInStatusEvaluator : IRuleEvaluator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public RuleType RuleType => RuleType.MaxDaysInStatus;

    /// <summary>Reads and checks the settings once per run; bad settings stop the run instead of finding nothing.</summary>
    public object ReadSettings(string configurationJson)
    {
        var settings = JsonSerializer.Deserialize<MaxDaysInStatusSettings>(configurationJson, JsonOptions)
            ?? throw new InvalidOperationException("The rule settings are empty.");

        if (settings.StatusId <= 0 || settings.MaxDays <= 0)
        {
            throw new InvalidOperationException("The rule needs a status and a maximum number of days greater than zero.");
        }

        return settings;
    }

    public IEnumerable<AnomalyCandidate> Evaluate(
        NumberHistory numberHistory,
        object settings,
        DetectionReferenceData referenceData)
    {
        var ruleSettings = (MaxDaysInStatusSettings)settings;
        var entries = numberHistory.Entries;

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];

            if (entry.StatusId != ruleSettings.StatusId)
            {
                continue;
            }

            // A repeated row with the same status (another field changed) is the same stay, not a new one.
            if (index > 0 && entries[index - 1].StatusId == ruleSettings.StatusId)
            {
                continue;
            }

            var exit = FindExit(entries, index, ruleSettings.StatusId);
            var enteredDate = BahrainTime.FromUtc(entry.ChangedAt).Date;
            var lastAllowedExitDate = enteredDate.AddDays(ruleSettings.MaxDays);

            // Still in the status → compare with the run time (from the engine, so the evaluator stays pure).
            var endDate = BahrainTime.FromUtc(exit?.ChangedAt ?? referenceData.EvaluatedAtUtc).Date;

            if (endDate <= lastAllowedExitDate)
            {
                continue;
            }

            // (for me) Start and trigger are both the row that entered the status, so the deduplication key
            // stays the same when a "still in RANDOM" problem later gets its exit row → not reported twice.
            yield return new AnomalyCandidate(
                StartHistoryId: entry.HistoryId,
                TriggerHistoryId: entry.HistoryId,
                Evidence: new
                {
                    EnteredAt = entry.ChangedAt,
                    ExitedAt = exit?.ChangedAt,
                    ExitStatusId = exit?.StatusId,
                    StillInStatus = exit is null,
                    DayNumber = (endDate - enteredDate).Days + 1,
                    ruleSettings.MaxDays
                });
        }
    }

    /// <summary>The first later change to a different status, or null when the number is still in the status.</summary>
    private static HistoryEntry? FindExit(IReadOnlyList<HistoryEntry> entries, int startIndex, int statusId)
    {
        for (var index = startIndex + 1; index < entries.Count; index++)
        {
            if (entries[index].StatusId != statusId)
            {
                return entries[index];
            }
        }

        return null;
    }
}