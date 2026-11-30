using System.Text.Json;
using BSIMS.Models.Reference;
using BSIMS.Models.Rules.Enums;
using BSIMS.Services.Time;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// Finds numbers that left quarantine too early: the first change after QUARANTINED puts the number
/// back into circulation (UNASSIGNED or RANDOM) before the required quarantine period has passed.
/// Days are counted as Bahrain calendar days.
/// </summary>
public sealed class QuarantineEarlyExitEvaluator : IRuleEvaluator
{
    // Matches camelCase JSON names ("mobileDays") to the record's properties.
    private static readonly JsonSerializerOptions SettingsJsonOptions = new(JsonSerializerDefaults.Web);

    private const int QuarantinedStatusId = 3;
    private const int UnassignedStatusId = 4;
    private const int RandomStatusId = 14;
    
    /// <inheritdoc />
    public RuleType RuleType => RuleType.QuarantineDuration;

    /// <summary>Statuses that put a number back into circulation; reaching one too early is an anomaly.</summary>
    private static readonly HashSet<int> ExitStatusIds = [UnassignedStatusId, RandomStatusId];
    
    /// <summary>
    /// Reads and checks the rule's settings. Called once per detection run.
    /// </summary>
    /// <param name="configurationJson">The configuration JSON of the active rule version.</param>
    /// <exception cref="InvalidOperationException">The settings are missing or not positive.</exception>
    public object ReadSettings(string configurationJson)
    {
        QuarantineEarlyExitSettings? settings =
            JsonSerializer.Deserialize<QuarantineEarlyExitSettings>(configurationJson, SettingsJsonOptions);

        // A missing value would become 0 and silently hide every early exit.
        if (settings is null || settings.MobileDays <= 0 || settings.FixedLineDays <= 0 || settings.NonBtcDays <= 0)
        {
            throw new InvalidOperationException(
                "The quarantine early exit settings are invalid: every period must be a positive number of days.");
        }

        return settings;
    }
    
    /// <summary>
    /// Checks one number's history and returns an anomaly candidate for every quarantine
    /// that was left too early. A number that is still in quarantine is not reported.
    /// </summary>
    /// <param name="numberHistory">The number and its status changes, oldest first.</param>
    /// <param name="settings">The rule's settings for this run (from <see cref="ReadSettings"/>).</param>
    public IEnumerable<AnomalyCandidate> Evaluate(NumberHistory numberHistory, object settings, DetectionReferenceData referenceData)
    {
        // This evaluator created the settings in ReadSettings, so the cast is safe.
        var quarantineSettings = (QuarantineEarlyExitSettings)settings;
        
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

            int requiredDays = GetRequiredDays(quarantineEntry, numberHistory.IsBtcNumber, quarantineSettings);
            DateTime earliestAllowedExit = GetEarliestAllowedExit(quarantineEntry.ChangedAt, requiredDays);
            DateTime exitedAtBahrain = BahrainTime.FromUtc(nextEntry.ChangedAt);

            if (exitedAtBahrain >= earliestAllowedExit)
            {
                continue;
            }

            // Calendar day of the exit, counting the quarantine day as day 1.
            int exitDay = (exitedAtBahrain.Date - BahrainTime.FromUtc(quarantineEntry.ChangedAt).Date).Days + 1;
            
            yield return new AnomalyCandidate(
                StartHistoryId: quarantineEntry.HistoryId,
                TriggerHistoryId: nextEntry.HistoryId,
                Evidence: new
                {
                    QuarantinedAt = quarantineEntry.ChangedAt,
                    ExitedAt = nextEntry.ChangedAt,
                    ExitStatusId = nextEntry.StatusId,
                    ExitDay = exitDay,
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
    /// <param name="settings">The rule's settings for this run.</param>
    private static int GetRequiredDays(
        HistoryEntry quarantineEntry,
        bool isBtcNumber,
        QuarantineEarlyExitSettings settings)
    {
        if (!isBtcNumber)
        {
            return settings.NonBtcDays;
        }

        return quarantineEntry.LineCategory == LineCategory.Mobile ? settings.MobileDays : settings.FixedLineDays;
    }

    /// <summary>
    /// Returns the first moment (Bahrain time) at which the number may leave quarantine:
    /// midnight at the start of the day after the last required day.
    /// The quarantine day itself is day 1, so with 90 required days the number may leave from day 91.
    /// </summary>
    /// <param name="quarantinedAtUtc">When the number entered quarantine, in UTC.</param>
    /// <param name="requiredDays">Required quarantine period in days.</param>
    private static DateTime GetEarliestAllowedExit(DateTime quarantinedAtUtc, int requiredDays)
    {
        // .Date drops the time of day, so we count calendar days, not 24-hour periods.
        DateTime quarantineDate = BahrainTime.FromUtc(quarantinedAtUtc).Date;

        // Day 1 is the quarantine date, so day (requiredDays + 1) starts requiredDays days later.
        return quarantineDate.AddDays(requiredDays);
    }
}