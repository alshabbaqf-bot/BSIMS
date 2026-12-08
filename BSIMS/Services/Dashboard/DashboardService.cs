using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Import;
using BSIMS.Models.Rules.Enums;
using BSIMS.ViewModels.Dashboard;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Dashboard;

/// <summary>
/// Builds the dashboard with a few small queries. Counting and grouping happen in the
/// database, and only the columns the page needs are selected (projections), so the page
/// stays fast with large data (NFR2: under 5 seconds).
/// </summary>
/// <remarks>
/// <c>AsNoTracking</c>: the page only reads, so EF must not keep copies of entities to watch
/// for changes. Projections into new types are not tracked anyway; it is still written on
/// every query to make the read-only intent clear.
/// Queries run one after another because a DbContext cannot run two queries at once.
/// </remarks>
public sealed class DashboardService(AppDbContext db) : IDashboardService
{
    private const int RecentAnomalyCount = 8;
    private const int RecentUploadCount = 5;

    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        // 1. One grouped count for every (rule, severity, workflow status) combination.
        //    At most rules x 3 x 5 rows come back, however many anomalies exist,
        //    and every figure about anomaly counts is worked out from them in memory.
        var counts = await db.Anomalies
            .AsNoTracking()
            .GroupBy(a => new { a.RuleVersion.RuleId, a.RuleVersion.Severity, a.WorkflowStatus })
            .Select(g => new AnomalyCount(g.Key.RuleId, g.Key.Severity, g.Key.WorkflowStatus, g.Count()))
            .ToListAsync();

        var openBySeverity = Enum.GetValues<Severity>().ToDictionary(
            severity => severity,
            severity => counts.Where(c => c.Severity == severity && c.Status.IsOpen()).Sum(c => c.Count));

        var byWorkflowStatus = Enum.GetValues<AnomalyWorkflowStatus>().ToDictionary(
            status => status,
            status => counts.Where(c => c.Status == status).Sum(c => c.Count));

        var totalAnomalies = counts.Sum(c => c.Count);
        var openAnomalies = counts.Where(c => c.Status.IsOpen()).Sum(c => c.Count);

        var rules = await LoadRuleSummariesAsync(counts);

        // 2. Latest anomalies, newest first (Id breaks ties: one run saves many at the same time).
        var recentAnomalies = await db.Anomalies
            .AsNoTracking()
            .OrderByDescending(a => a.DetectedAt)
            .ThenByDescending(a => a.Id)
            .Take(RecentAnomalyCount)
            .Select(a => new RecentAnomalyViewModel(
                a.Id,
                a.InventoryNumber.PhoneNumber,
                a.RuleVersion.Rule.Name,
                a.RuleVersion.Severity,
                a.DetectedAt,
                a.WorkflowStatus))
            .ToListAsync();

        // 3. Latest uploads. New anomalies come from the upload's completed detection run
        //    (after a Retry the failed run is ignored); null when there is none.
        var recentUploads = await db.ImportBatches
            .AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .Take(RecentUploadCount)
            .Select(b => new RecentUploadViewModel(
                b.Id,
                b.FileName,
                b.StartedAt,
                b.CompletedAt,
                b.ImportStatus,
                b.TotalRows,
                db.DetectionRuns
                    .Where(r => r.ImportBatchId == b.Id && r.RunStatus == DetectionRunStatus.Completed)
                    .OrderByDescending(r => r.Id)
                    .Select(r => (int?)r.NewAnomalies)
                    .FirstOrDefault()))
            .ToListAsync();

        // 4. Latest detection run of any kind.
        var lastRun = await db.DetectionRuns
            .AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new LastDetectionRunViewModel(r.Id, r.StartedAt, r.RunStatus))
            .FirstOrDefaultAsync();

        // 5. "Last upload" time in the page header: latest upload whose rows were saved.
        var lastUploadAt = await db.ImportBatches
            .AsNoTracking()
            .Where(b => b.ImportStatus == ImportStatus.Completed
                        || b.ImportStatus == ImportStatus.CompletedWithErrors)
            .MaxAsync(b => (DateTime?)b.CompletedAt);

        // 6. Size of the data being monitored.
        var numbersMonitored = await db.InventoryNumbers.AsNoTracking().CountAsync();
        var statusChangesStored = await db.StatusHistory.AsNoTracking().CountAsync();

        return new DashboardViewModel(
            lastUploadAt,
            totalAnomalies,
            openAnomalies,
            numbersMonitored,
            statusChangesStored,
            openBySeverity,
            byWorkflowStatus,
            rules,
            recentAnomalies,
            recentUploads,
            lastRun);
    }

    /// <summary>
    /// One row per active rule (also when it has found nothing yet) plus any inactive rule that
    /// still has anomalies. Name and severity come from the rule's active (highest) version.
    /// Sorted by open anomalies, most first.
    /// </summary>
    private async Task<IReadOnlyList<RuleSummaryViewModel>> LoadRuleSummariesAsync(List<AnomalyCount> counts)
    {
        // Only a few versions per rule exist, so loading all of them and picking the highest
        // in memory is simpler than a "latest row per group" query.
        var versions = await db.RuleVersions
            .AsNoTracking()
            .Select(v => new { v.RuleId, v.VersionNumber, v.Severity, RuleName = v.Rule.Name, v.Rule.IsActive })
            .ToListAsync();

        var countsByRule = counts
            .GroupBy(c => c.RuleId)
            .ToDictionary(
                g => g.Key,
                g => (Open: g.Where(c => c.Status.IsOpen()).Sum(c => c.Count), Total: g.Sum(c => c.Count)));

        return versions
            .GroupBy(v => v.RuleId)
            .Select(g => g.MaxBy(v => v.VersionNumber)!)
            .Where(v => v.IsActive || countsByRule.ContainsKey(v.RuleId))
            .Select(v =>
            {
                // A rule with no anomalies yet is not in the dictionary: (0, 0).
                countsByRule.TryGetValue(v.RuleId, out var ruleCounts);
                return new RuleSummaryViewModel(v.RuleId, v.RuleName, v.Severity, ruleCounts.Open, ruleCounts.Total);
            })
            .OrderByDescending(r => r.Open)
            .ThenByDescending(r => r.Total)
            .ThenBy(r => r.Name)
            .ToList();
    }

    /// <summary>One row of the grouped count (query 1).</summary>
    private sealed record AnomalyCount(int RuleId, Severity Severity, AnomalyWorkflowStatus Status, int Count);
}