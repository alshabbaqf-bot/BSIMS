using System.Text.Json;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Detection.Evaluators;

/// <summary>
/// One row of the post-quarantine table: which numbers it applies to and what should happen to them.
/// </summary>
/// <param name="Pool">Pool at quarantine time, or "Rest" for any pool not listed in the known pools.</param>
/// <param name="NumberTypeIds">Service types the row applies to.</param>
/// <param name="VanityCategories">Vanity categories the row applies to; missing = any (including non-vanity).</param>
/// <param name="ExpectedStatusId">The state the number must move to after quarantine.</param>
/// <param name="ExpectedNumberTypeId">The new service type, when the row changes it.</param>
/// <param name="ExpectedPoolType">The new pool, when the row changes it.</param>
public sealed record PostQuarantineMapping(
    string Pool,
    int[] NumberTypeIds,
    int[]? VanityCategories,
    int ExpectedStatusId,
    int? ExpectedNumberTypeId,
    string? ExpectedPoolType);

/// <summary>Settings of the post-quarantine rule, read from the rule version's JSON.</summary>
/// <param name="KnownPools">Pools with their own rows; any other pool counts as "Rest".</param>
/// <param name="Mappings">Table rows, checked in order; the first match wins.</param>
public sealed record PostQuarantineSettings(string[] KnownPools, PostQuarantineMapping[] Mappings);

/// <summary>
/// Checks where a number goes after quarantine: its new state, and where the table says so,
/// its new pool and service type, based on its pool, service type and vanity at quarantine time.
/// </summary>
/// <remarks>
/// Only the first change after QUARANTINED is checked, and only when it goes to a state used in the
/// table (RANDOM or UNASSIGNED). ASSIGNED is checked by the owner rule and any other state by the
/// invalid transition rule (one problem = one rule). Numbers with no matching row (for example the
/// Admin pool) or without a pool are skipped, because the expected result is not known.
/// </remarks>
public sealed class PostQuarantineStateEvaluator : IRuleEvaluator
{
    private const int QuarantinedStatusId = 3;
    private const string RestPool = "Rest";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public RuleType RuleType => RuleType.PostQuarantineTransition;

    /// <summary>Reads and checks the table once per run; an incomplete table stops the run instead of finding nothing.</summary>
    public object ReadSettings(string configurationJson)
    {
        var settings = JsonSerializer.Deserialize<PostQuarantineSettings>(configurationJson, JsonOptions)
            ?? throw new InvalidOperationException("The rule settings are empty.");

        if (settings.KnownPools is null || settings.Mappings is null || settings.Mappings.Length == 0)
        {
            throw new InvalidOperationException("The rule needs a list of known pools and at least one mapping.");
        }

        foreach (var mapping in settings.Mappings)
        {
            if (string.IsNullOrWhiteSpace(mapping.Pool)
                || mapping.NumberTypeIds is null
                || mapping.NumberTypeIds.Length == 0
                || mapping.ExpectedStatusId <= 0)
            {
                throw new InvalidOperationException("Every mapping needs a pool, at least one number type and an expected status.");
            }
        }

        return settings;
    }

    public IEnumerable<AnomalyCandidate> Evaluate(
        NumberHistory numberHistory,
        object settings,
        DetectionReferenceData referenceData)
    {
        var ruleSettings = (PostQuarantineSettings)settings;
        var entries = numberHistory.Entries;

        // The states the table talks about (RANDOM, UNASSIGNED); other next states belong to other rules.
        var checkedStatusIds = ruleSettings.Mappings.Select(mapping => mapping.ExpectedStatusId).ToHashSet();

        for (var index = 0; index < entries.Count; index++)
        {
            var quarantine = entries[index];

            if (quarantine.StatusId != QuarantinedStatusId)
            {
                continue;
            }

            // A repeated QUARANTINED row is the same quarantine, not a new one.
            if (index > 0 && entries[index - 1].StatusId == QuarantinedStatusId)
            {
                continue;
            }

            var exit = FindExit(entries, index);

            if (exit is null || !checkedStatusIds.Contains(exit.StatusId))
            {
                continue;
            }

            var mapping = FindMapping(ruleSettings, quarantine, numberHistory.VanityCategory);

            if (mapping is null)
            {
                continue;
            }

            // Every difference is listed, so one anomaly explains everything that went wrong in this step.
            var mismatches = new List<string>();

            if (exit.StatusId != mapping.ExpectedStatusId)
            {
                mismatches.Add("Status");
            }

            if (mapping.ExpectedPoolType is not null
                && !string.Equals(exit.PoolType, mapping.ExpectedPoolType, StringComparison.OrdinalIgnoreCase))
            {
                mismatches.Add("Pool");
            }

            if (mapping.ExpectedNumberTypeId is not null && exit.NumberTypeId != mapping.ExpectedNumberTypeId)
            {
                mismatches.Add("NumberType");
            }

            if (mismatches.Count == 0)
            {
                continue;
            }

            yield return new AnomalyCandidate(
                StartHistoryId: quarantine.HistoryId,
                TriggerHistoryId: exit.HistoryId,
                Evidence: new
                {
                    QuarantinedAt = quarantine.ChangedAt,
                    ChangedAt = exit.ChangedAt,
                    PoolAtQuarantine = quarantine.PoolType,
                    NumberTypeIdAtQuarantine = quarantine.NumberTypeId,
                    numberHistory.VanityCategory,
                    Mismatches = mismatches,
                    mapping.ExpectedStatusId,
                    ActualStatusId = exit.StatusId,
                    mapping.ExpectedPoolType,
                    ActualPoolType = exit.PoolType,
                    mapping.ExpectedNumberTypeId,
                    ActualNumberTypeId = exit.NumberTypeId
                });
        }
    }

    /// <summary>The first later change to a different status, or null when the number is still quarantined.</summary>
    private static HistoryEntry? FindExit(IReadOnlyList<HistoryEntry> entries, int quarantineIndex)
    {
        for (var index = quarantineIndex + 1; index < entries.Count; index++)
        {
            if (entries[index].StatusId != QuarantinedStatusId)
            {
                return entries[index];
            }
        }

        return null;
    }

    /// <summary>
    /// The first table row that fits the number at quarantine time, or null when none fits
    /// (no pool, or a known pool without a row for this service type, such as Admin).
    /// </summary>
    private static PostQuarantineMapping? FindMapping(
        PostQuarantineSettings settings,
        HistoryEntry quarantine,
        int? vanityCategory)
    {
        if (string.IsNullOrWhiteSpace(quarantine.PoolType))
        {
            return null;
        }

        var isKnownPool = settings.KnownPools.Contains(quarantine.PoolType, StringComparer.OrdinalIgnoreCase);
        var poolForTable = isKnownPool ? quarantine.PoolType : RestPool;

        // (for me) FirstOrDefault keeps the JSON order, so the specific vanity rows are tried before the general ones.
        return settings.Mappings.FirstOrDefault(mapping =>
            string.Equals(mapping.Pool, poolForTable, StringComparison.OrdinalIgnoreCase)
            && mapping.NumberTypeIds.Contains(quarantine.NumberTypeId)
            && (mapping.VanityCategories is null
                || (vanityCategory is not null && mapping.VanityCategories.Contains(vanityCategory.Value))));
    }
}