using System.Text.Json;
using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Audit;
using BSIMS.Models.Reference;
using BSIMS.Models.Rules;
using BSIMS.Models.Rules.Enums;
using BSIMS.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Detection;

/// <summary>
/// The detection engine: records a run, loads number histories, passes them to the rule
/// evaluators and saves the anomalies they report.
/// </summary>
public sealed class DetectionService(
    AppDbContext dbContext,
    IEnumerable<IRuleEvaluator> evaluators,
    IAuditService auditService,
    ILogger<DetectionService> logger) : IDetectionService
{
    // Numbers per chunk: about 2,500 history rows at a time with typical histories.
    private const int ChunkSize = 500;
    
    // camelCase property names in the stored JSON (same style as the audit details).
    private static readonly JsonSerializerOptions EvidenceJsonOptions = new(JsonSerializerDefaults.Web);
    
        /// <inheritdoc />
    public Task<long> RunManualAsync(string userId)
    {
        var run = new DetectionRun
        {
            TriggerType = DetectionTriggerType.Manual,
            StartedByUserId = userId,
            StartedAt = DateTime.UtcNow,
            RunStatus = DetectionRunStatus.Running
        };

        IQueryable<long> allNumberIds = dbContext.InventoryNumbers.Select(number => number.Id);

        return ExecuteRunAsync(run, allNumberIds);
    }

    /// <inheritdoc />
    public Task<long> RunForImportAsync(long importBatchId, string userId)
    {
        var run = new DetectionRun
        {
            TriggerType = DetectionTriggerType.Import,
            ImportBatchId = importBatchId,
            StartedByUserId = userId,
            StartedAt = DateTime.UtcNow,
            RunStatus = DetectionRunStatus.Running
        };

        // Only numbers with history saved by this batch; each is still checked with its full history.
        IQueryable<long> batchNumberIds = dbContext.StatusHistory
            .Where(row => row.ImportBatchId == importBatchId)
            .Select(row => row.InventoryNumberId)
            .Distinct();

        return ExecuteRunAsync(run, batchNumberIds);
    }

    /// <summary>
    /// Saves the run, checks the numbers found by <paramref name="numberIdsQuery"/> in chunks,
    /// records the outcome (Completed or Failed) and writes an audit entry.
    /// </summary>
    /// <param name="run">The new run, already filled in by the caller.</param>
    /// <param name="numberIdsQuery">Which numbers to check; executed inside the error handling.</param>
    /// <returns>The Id of the run.</returns>
    private async Task<long> ExecuteRunAsync(DetectionRun run, IQueryable<long> numberIdsQuery)
    {
        // Save the run first, so it stays visible (as Running) even if a later step fails.
        dbContext.DetectionRuns.Add(run);
        await dbContext.SaveChangesAsync();

        try
        {
            // Loaded once per run: small and the same for every chunk.
            List<ActiveRule> activeRules = await LoadActiveRulesAsync();
            DetectionReferenceData referenceData = await LoadReferenceDataAsync();
            Dictionary<int, LineCategory> lineCategoryByNumberTypeId = await LoadLineCategoriesAsync();

            // One timestamp for the whole run, so all anomalies of a run share the same detection time.
            DateTime detectedAt = DateTime.UtcNow;

            // Only the Ids are loaded here; each chunk loads its own histories.
            List<long> numberIds = await numberIdsQuery
                .OrderBy(numberId => numberId)
                .ToListAsync();

            foreach (long[] chunk in numberIds.Chunk(ChunkSize))
            {
                await EvaluateChunkAsync(run, chunk.ToList(), activeRules, referenceData, lineCategoryByNumberTypeId, detectedAt);
            }

            run.RunStatus = DetectionRunStatus.Completed;
        }
        catch (Exception exception)
        {
            // Technical details go to the log; users only see a general message.
            logger.LogError(exception, "Detection run {RunId} failed", run.Id);

            // Forget the unsaved part of the failed chunk (it would fail again), then record the failure.
            dbContext.ChangeTracker.Clear();
            dbContext.DetectionRuns.Attach(run);
            run.RunStatus = DetectionRunStatus.Failed;
            run.ErrorMessage =
                "The detection run could not be completed. Anomalies from the finished parts were kept; you can run detection again.";
        }

        run.CompletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();

        // Written after the run is saved, like the import audit.
        await auditService.LogAsync(
            userId: run.StartedByUserId,
            action: AuditActions.RunDetection,
            outcome: run.RunStatus == DetectionRunStatus.Completed ? AuditOutcome.Success : AuditOutcome.Failure,
            entityType: nameof(DetectionRun),
            entityId: run.Id.ToString(),
            details: new { run.TriggerType, run.ImportBatchId, run.NumbersEvaluated, run.NewAnomalies, run.ExistingAnomalies });

        return run.Id;
    }
    
    /// <summary>Loads each number type's line category once per run (there are only a few types).</summary>
    private async Task<Dictionary<int, LineCategory>> LoadLineCategoriesAsync() =>
        await dbContext.NumberTypes
            .AsNoTracking()
            .ToDictionaryAsync(numberType => numberType.Id, numberType => numberType.LineCategory);

    /// <summary>
    /// Loads the given numbers with their full status history, oldest change first,
    /// as read-only snapshots for the evaluators.
    /// </summary>
    private async Task<List<NumberHistory>> LoadNumberHistoriesAsync(
        List<long> numberIds,
        Dictionary<int, LineCategory> lineCategoryByNumberTypeId)
    {
        // Sorted in the database so each number's changes are already in evaluation order.
        var historyRows = await dbContext.StatusHistory
            .AsNoTracking()
            .Where(row => numberIds.Contains(row.InventoryNumberId))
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
            .Where(number => numberIds.Contains(number.Id))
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
    
    /// <summary>
    /// Loads every active rule with its highest version, matches it to its evaluator by rule type
    /// and reads its settings once for the run. Rules without an evaluator are skipped.
    /// </summary>
    private async Task<List<ActiveRule>> LoadActiveRulesAsync()
    {
        // One evaluator per rule type (two for the same type would be a registration mistake).
        Dictionary<RuleType, IRuleEvaluator> evaluatorsByRuleType =
            evaluators.ToDictionary(evaluator => evaluator.RuleType);

        // All versions of active rules are loaded
        // and the highest version per rule is picked in memory.
        var versions = await dbContext.RuleVersions
            .AsNoTracking()
            .Where(version => version.Rule.IsActive)
            .Select(version => new
            {
                version.Id,
                version.RuleId,
                version.VersionNumber,
                version.ConfigurationJson,
                version.Rule.RuleType
            })
            .ToListAsync();

        var activeRules = new List<ActiveRule>();

        foreach (var versionsOfOneRule in versions.GroupBy(version => version.RuleId))
        {
            var activeVersion = versionsOfOneRule.MaxBy(version => version.VersionNumber)!;

            // (for me) Rule types without an evaluator yet are skipped; they are added in later steps.
            if (!evaluatorsByRuleType.TryGetValue(activeVersion.RuleType, out IRuleEvaluator? evaluator))
            {
                continue;
            }

            activeRules.Add(new ActiveRule(
                RuleId: activeVersion.RuleId,
                RuleVersionId: activeVersion.Id,
                Evaluator: evaluator,
                Settings: evaluator.ReadSettings(activeVersion.ConfigurationJson)));
        }

        return activeRules;
    }
    
    /// <summary>
    /// Loads the database data that rules need, once per run.
    /// </summary>
    private async Task<DetectionReferenceData> LoadReferenceDataAsync()
    {
        List<StatusTransition> allowedTransitions = await dbContext.AllowedTransitions
            .AsNoTracking()
            .Where(transition => transition.IsActive)
            .Select(transition => new StatusTransition(transition.FromStatusId, transition.ToStatusId))
            .ToListAsync();

        return new DetectionReferenceData(allowedTransitions.ToHashSet());
    }
    
    /// <summary>
    /// Evaluates one chunk of numbers against all active rules, saves the new anomalies,
    /// updates the run's counters and clears the change tracker.
    /// </summary>
    private async Task EvaluateChunkAsync(
        DetectionRun run,
        List<long> chunkNumberIds,
        List<ActiveRule> activeRules,
        DetectionReferenceData referenceData,
        Dictionary<int, LineCategory> lineCategoryByNumberTypeId,
        DateTime detectedAt)
    {
        List<NumberHistory> numberHistories = await LoadNumberHistoriesAsync(chunkNumberIds, lineCategoryByNumberTypeId);

        // Keys contain the number Id, so only this chunk's keys can match.
        HashSet<string> knownDeduplicationKeys = await dbContext.Anomalies
            .Where(anomaly => chunkNumberIds.Contains(anomaly.InventoryNumberId))
            .Select(anomaly => anomaly.DeduplicationKey)
            .ToHashSetAsync();

        foreach (NumberHistory numberHistory in numberHistories)
        {
            foreach (ActiveRule rule in activeRules)
            {
                foreach (AnomalyCandidate candidate in rule.Evaluator.Evaluate(numberHistory, rule.Settings, referenceData))
                {
                    // RuleId (not the version), so editing a rule does not re-report the same problem.
                    string deduplicationKey =
                        $"{rule.RuleId}:{numberHistory.InventoryNumberId}:{candidate.TriggerHistoryId ?? candidate.StartHistoryId}";

                    // Add returns false when the key is already known (stored before or found earlier in this run).
                    if (!knownDeduplicationKeys.Add(deduplicationKey))
                    {
                        run.ExistingAnomalies++;
                        continue;
                    }

                    var anomaly = new Anomaly
                    {
                        InventoryNumberId = numberHistory.InventoryNumberId,
                        RuleVersionId = rule.RuleVersionId,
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

                    run.NewAnomalies++;
                }
            }
        }

        run.NumbersEvaluated += numberHistories.Count;

        // Each chunk is saved on its own (safe: re-running turns saved anomalies into "already known").
        await dbContext.SaveChangesAsync();

        // Free memory, then re-attach the run because its counters keep changing.
        dbContext.ChangeTracker.Clear();
        dbContext.DetectionRuns.Attach(run);
    }
}