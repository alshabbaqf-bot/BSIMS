using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Services.Time;
using BSIMS.ViewModels.Anomalies;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Anomalies;

/// <summary>
/// Anomaly list and investigation. Filtering, counting and paging happen in the database,
/// so only one page of rows (20) is loaded however many anomalies exist (NFR2).
/// </summary>
public sealed class AnomalyService(AppDbContext db) : IAnomalyService
{
    private const int PageSize = 20;

    public async Task<AnomalyListViewModel> GetListAsync(AnomalyListFilter filter)
    {
        var query = ApplyFilter(db.Anomalies.AsNoTracking(), filter);

        // Count first: a page number past the end (e.g. the last row of a page was just closed
        // and "Open" is filtered) shows the last page instead of an empty one.
        var totalCount = await query.CountAsync();
        var lastPage = Math.Max(1, (totalCount + PageSize - 1) / PageSize);
        var page = Math.Clamp(filter.Page, 1, lastPage);

        // Newest first; Id breaks ties because one detection run saves many anomalies at the same time.
        // A stable order also keeps paging correct (no row on two pages).
        var items = await query
            .OrderByDescending(a => a.DetectedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(a => new AnomalyListItemViewModel(
                a.Id,
                a.InventoryNumber.PhoneNumber,
                a.RuleVersion.Rule.Name,
                a.RuleVersion.Severity,
                a.DetectedAt,
                a.WorkflowStatus,
                // Only changes made by a person; the first "New" entry is written by detection (no user).
                a.StatusChanges.Where(h => h.ChangedByUserId != null).Max(h => (DateTime?)h.ChangedAt),
                a.Notes.Count))
            .ToListAsync();

        var rules = await db.Rules
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RuleOptionViewModel(r.Id, r.Name))
            .ToListAsync();

        return new AnomalyListViewModel(filter, items, totalCount, page, PageSize, rules);
    }
    
        public async Task<AnomalyDetailsViewModel?> GetDetailsAsync(long id)
    {
        // The anomaly with its rule, workflow history and notes in one projection.
        // AsSplitQuery: the two lists are loaded with separate SQL queries, instead of one join
        // that would repeat every note once per workflow entry.
        var anomaly = await db.Anomalies
            .AsNoTracking()
            .AsSplitQuery()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                a.Id,
                a.InventoryNumberId,
                a.InventoryNumber.PhoneNumber,
                RuleName = a.RuleVersion.Rule.Name,
                RuleDescription = a.RuleVersion.Rule.Description,
                a.RuleVersion.VersionNumber,
                a.RuleVersion.Severity,
                a.WorkflowStatus,
                a.DetectedAt,
                a.DetectionRunId,
                a.EvidenceJson,
                a.StartHistoryId,
                a.TriggerHistoryId,
                // Newest first: the current state is at the top.
                Workflow = a.StatusChanges
                    .OrderByDescending(h => h.ChangedAt)
                    .ThenByDescending(h => h.Id)
                    .Select(h => new WorkflowEntryViewModel(
                        h.PreviousStatus,
                        h.NewStatus,
                        h.Reason,
                        h.ChangedByUser != null ? h.ChangedByUser.FullName : null,
                        h.ChangedAt))
                    .ToList(),
                Notes = a.Notes
                    .OrderByDescending(n => n.CreatedAt)
                    .ThenByDescending(n => n.Id)
                    .Select(n => new NoteViewModel(n.NoteText, n.CreatedByUser.FullName, n.CreatedAt))
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (anomaly is null)
        {
            return null;
        }

        // The number's full history in the same order the rules read it (ChangedAt, then SourceAuditId).
        var history = await db.StatusHistory
            .AsNoTracking()
            .Where(h => h.InventoryNumberId == anomaly.InventoryNumberId)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.SourceAuditId)
            .Select(h => new NumberHistoryRowViewModel(
                h.Id,
                h.ChangedAt,
                h.Status.Code,
                h.NumberType.Name,
                h.CustomerId,
                h.PoolType,
                h.ImportBatch.FileName))
            .ToListAsync();

        // Small lookup tables (a few rows each) so ids in the evidence are shown as codes and names.
        var statusCodes = await db.Statuses.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Code);
        var numberTypeNames = await db.NumberTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name);

        return new AnomalyDetailsViewModel(
            anomaly.Id,
            anomaly.PhoneNumber,
            anomaly.RuleName,
            anomaly.RuleDescription,
            anomaly.VersionNumber,
            anomaly.Severity,
            anomaly.WorkflowStatus,
            anomaly.DetectedAt,
            anomaly.DetectionRunId,
            EvidenceFormatter.Format(anomaly.EvidenceJson, statusCodes, numberTypeNames),
            anomaly.StartHistoryId,
            anomaly.TriggerHistoryId,
            history,
            anomaly.Workflow,
            anomaly.Notes);
    }

    /// <summary>Adds a WHERE condition for every filter that is set.</summary>
    private static IQueryable<Anomaly> ApplyFilter(IQueryable<Anomaly> query, AnomalyListFilter filter)
    {
        if (filter.RuleId is { } ruleId)
            query = query.Where(a => a.RuleVersion.RuleId == ruleId);

        // Severity of the version that found the anomaly (same basis as "Open by severity" on the dashboard).
        if (filter.Severity is { } severity)
            query = query.Where(a => a.RuleVersion.Severity == severity);

        if (filter.SingleStatus is { } status)
        {
            query = query.Where(a => a.WorkflowStatus == status);
        }
        else if (filter.ShowsOpenOnly)
        {
            // Same meaning as IsOpen(), written out because EF cannot translate our own methods to SQL.
            query = query.Where(a => a.WorkflowStatus == AnomalyWorkflowStatus.New
                                     || a.WorkflowStatus == AnomalyWorkflowStatus.Acknowledged
                                     || a.WorkflowStatus == AnomalyWorkflowStatus.Investigating);
        }

        // The dates are Bahrain calendar days; DetectedAt is stored in UTC.
        if (filter.From is { } from)
        {
            var fromUtc = BahrainTime.StartOfDayUtc(from);
            query = query.Where(a => a.DetectedAt >= fromUtc);
        }

        if (filter.To is { } to)
        {
            // "To" includes the whole day: everything before the start of the next day.
            var endUtc = BahrainTime.StartOfDayUtc(to.AddDays(1));
            query = query.Where(a => a.DetectedAt < endUtc);
        }

        return query;
    }
}