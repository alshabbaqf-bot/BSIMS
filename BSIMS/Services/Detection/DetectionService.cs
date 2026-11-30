using System.Text.Json;
using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Reference;
using BSIMS.Models.Rules;
using BSIMS.Models.Rules.Enums;
using BSIMS.Services.Detection.Evaluators;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Detection;

/// <summary>
/// The detection engine: records a run, loads number histories, passes them to the rule
/// evaluators and saves the anomalies they report.
/// </summary>
public sealed class DetectionService(
    AppDbContext dbContext,
    QuarantineEarlyExitEvaluator quarantineEvaluator) : IDetectionService
{
    // First version: only the quarantine rule runs; later all active rules run.
    private const string QuarantineRuleCode = "QUARANTINE_EARLY_EXIT";

    // camelCase property names in the stored JSON (same style as the audit details).
    private static readonly JsonSerializerOptions EvidenceJsonOptions = new(JsonSerializerDefaults.Web);
    /// <inheritdoc />
    public async Task<long> RunManualAsync(string userId)
    {
        // Save the run first, so it stays visible (as Running) even if a later step fails.
        var run = new DetectionRun
        {
            TriggerType = DetectionTriggerType.Manual,
            StartedByUserId = userId,
            StartedAt = DateTime.UtcNow,
            RunStatus = DetectionRunStatus.Running
        };
        dbContext.DetectionRuns.Add(run);
        await dbContext.SaveChangesAsync();

        List<NumberHistory> numberHistories = await LoadNumberHistoriesAsync();

        // Active version = highest version number; its JSON holds the rule's settings.
        int quarantineRuleId = await dbContext.Rules
            .Where(rule => rule.RuleCode == QuarantineRuleCode)
            .Select(rule => rule.Id)
            .SingleAsync();
        
        var quarantineRuleVersion = await dbContext.RuleVersions
            .Where(version => version.RuleId == quarantineRuleId)
            .OrderByDescending(version => version.VersionNumber)
            .Select(version => new { version.Id, version.ConfigurationJson })
            .FirstAsync();

        // Read once per run, not once per number.
        QuarantineEarlyExitSettings quarantineSettings =
            quarantineEvaluator.ReadSettings(quarantineRuleVersion.ConfigurationJson);
        
        // Keys of anomalies already stored: a problem found again is counted, not saved twice.
        HashSet<string> knownDeduplicationKeys = await dbContext.Anomalies
            .Select(anomaly => anomaly.DeduplicationKey)
            .ToHashSetAsync();
        
        // One timestamp for the whole run, so all anomalies of a run share the same detection time.
        DateTime detectedAt = DateTime.UtcNow;
        int newAnomalies = 0;
        int existingAnomalies = 0;

        foreach (NumberHistory numberHistory in numberHistories)
        {
            foreach (AnomalyCandidate candidate in quarantineEvaluator.Evaluate(numberHistory, quarantineSettings))
            {
                // RuleId (not the version), so editing a rule does not re-report the same problem.
                string deduplicationKey =
                    $"{quarantineRuleId}:{numberHistory.InventoryNumberId}:{candidate.TriggerHistoryId ?? candidate.StartHistoryId}";

                // Add returns false when the key is already known (stored before or found earlier in this run).
                if (!knownDeduplicationKeys.Add(deduplicationKey))
                {
                    existingAnomalies++;
                    continue;
                }
                
                var anomaly = new Anomaly
                {
                    InventoryNumberId = numberHistory.InventoryNumberId,
                    RuleVersionId = quarantineRuleVersion.Id,
                    DetectionRunId = run.Id,
                    StartHistoryId = candidate.StartHistoryId,
                    TriggerHistoryId = candidate.TriggerHistoryId,
                    EvidenceJson = JsonSerializer.Serialize(candidate.Evidence, EvidenceJsonOptions),
                    DetectedAt = detectedAt,
                    WorkflowStatus = AnomalyWorkflowStatus.New,
                    DeduplicationKey = deduplicationKey
                };
                dbContext.Anomalies.Add(anomaly);

                // First workflow entry, created by the system (no user).
                dbContext.AnomalyStatusHistory.Add(new AnomalyStatusHistory
                {
                    Anomaly = anomaly,
                    PreviousStatus = null,
                    NewStatus = AnomalyWorkflowStatus.New,
                    ChangedByUserId = null,
                    ChangedAt = detectedAt
                });

                newAnomalies++;
            }
        }

        run.NewAnomalies = newAnomalies;
        run.ExistingAnomalies = existingAnomalies;

        run.NumbersEvaluated = numberHistories.Count;
        run.RunStatus = DetectionRunStatus.Completed;
        run.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        return run.Id;
    }

    /// <summary>
    /// Loads every number with its full status history, oldest change first,
    /// as read-only snapshots for the evaluators.
    /// </summary>
    private async Task<List<NumberHistory>> LoadNumberHistoriesAsync()
    {
        // Only a few number types exist, so they are loaded once and looked up in memory.
        Dictionary<int, LineCategory> lineCategoryByNumberTypeId = await dbContext.NumberTypes
            .AsNoTracking()
            .ToDictionaryAsync(numberType => numberType.Id, numberType => numberType.LineCategory);

        // Sorted in the database so each number's changes are already in evaluation order.
        var historyRows = await dbContext.StatusHistory
            .AsNoTracking()
            .OrderBy(row => row.InventoryNumberId)
            .ThenBy(row => row.ChangedAt)
            .ThenBy(row => row.SourceAuditId)
            .Select(row => new
            {
                row.Id,
                row.InventoryNumberId,
                row.SourceAuditId,
                row.StatusId,
                row.NumberTypeId,
                row.CustomerId,
                row.PoolType,
                row.ChangedAt
            })
            .ToListAsync();

        // GroupBy keeps the sorted order inside each group.
        Dictionary<long, List<HistoryEntry>> entriesByNumberId = historyRows
            .GroupBy(row => row.InventoryNumberId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => new HistoryEntry(
                    HistoryId: row.Id,
                    SourceAuditId: row.SourceAuditId,
                    StatusId: row.StatusId,
                    NumberTypeId: row.NumberTypeId,
                    LineCategory: lineCategoryByNumberTypeId[row.NumberTypeId],
                    CustomerId: row.CustomerId,
                    PoolType: row.PoolType,
                    ChangedAt: row.ChangedAt)).ToList());

        var numbers = await dbContext.InventoryNumbers
            .AsNoTracking()
            .Select(number => new { number.Id, number.IsBtcNumber, number.VanityCategory })
            .ToListAsync();

        // Every imported number has history; the check only guards against an empty number.
        return numbers
            .Where(number => entriesByNumberId.ContainsKey(number.Id))
            .Select(number => new NumberHistory(
                InventoryNumberId: number.Id,
                IsBtcNumber: number.IsBtcNumber,
                VanityCategory: number.VanityCategory,
                Entries: entriesByNumberId[number.Id]))
            .ToList();
    }
}