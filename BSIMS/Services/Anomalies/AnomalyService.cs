using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Audit;
using BSIMS.Services.Audit;
using BSIMS.Services.Time;
using BSIMS.ViewModels.Anomalies;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Anomalies;

/// <summary>
/// Anomaly list and investigation. Filtering, counting and paging happen in the database,
/// so only one page of rows (20) is loaded however many anomalies exist (NFR2).
/// </summary>
public sealed class AnomalyService(AppDbContext db, IAuditService auditService) : IAnomalyService
{
    private const int PageSize = 20;
    
    /// <summary>Same limits as the database columns (Reason 500, NoteText 2000).</summary>
    public const int MaxReasonLength = 500;
    public const int MaxNoteLength = 2000;

    public async Task<AnomalyListViewModel> GetListAsync(AnomalyListFilter filter)
    {
        var query = ApplyFilter(db.Anomalies.AsNoTracking(), filter);

        // Count first: a page number past the end (e.g. the last row of a page was just closed
        // and "Open" is filtered) shows the last page instead of an empty one.
        var totalCount = await query.CountAsync();
        var lastPage = Math.Max(1, (totalCount + PageSize - 1) / PageSize);
        var page = Math.Clamp(filter.Page, 1, lastPage);

        var items = await ToListItems(NewestFirst(query)
                .Skip((page - 1) * PageSize)
                .Take(PageSize))
            .ToListAsync();

        var rules = await db.Rules
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RuleOptionViewModel(r.Id, r.Name))
            .ToListAsync();

        return new AnomalyListViewModel(filter, items, totalCount, page, PageSize, rules);
    }
    
    
    public async Task<byte[]> ExportCsvAsync(AnomalyListFilter filter, string userId)
    {
        // Every matching anomaly, not one page: the file is for working outside the app (e.g. in Excel).
        var rows = await ToListItems(NewestFirst(ApplyFilter(db.Anomalies.AsNoTracking(), filter)))
            .ToListAsync();

        var content = AnomalyCsvWriter.Write(rows);

        // Exporting copies data out of the system, so it is recorded like other important actions (NFR6).
        await auditService.LogAsync(
            userId: userId,
            action: AuditActions.ExportAnomalies,
            outcome: AuditOutcome.Success,
            entityType: nameof(Anomaly),
            details: new { rows = rows.Count, filters = filter.ToRouteValues(page: 1) });

        return content;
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
                a.Version,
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
            anomaly.Notes,
            anomaly.Version);
    }
        
            public async Task<InvestigationOutcome> ChangeStatusAsync(
        long anomalyId, AnomalyWorkflowStatus newStatus, string? reason, uint seenVersion, string userId)
    {
        // Tracked (no AsNoTracking): this entity is changed and saved.
        var anomaly = await db.Anomalies.FirstOrDefaultAsync(a => a.Id == anomalyId);
        if (anomaly is null)
        {
            return InvestigationOutcome.NotFound;
        }

        // Changed by someone else since the page was opened: the user must see that change first.
        if (anomaly.Version != seenVersion)
        {
            return InvestigationOutcome.Conflict;
        }

        var oldStatus = anomaly.WorkflowStatus;
        if (!oldStatus.CanMoveTo(newStatus))
        {
            return InvestigationOutcome.NotAllowed;
        }

        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (newStatus.RequiresReason() && reason is null)
        {
            return InvestigationOutcome.ReasonRequired;
        }
        if (reason?.Length > MaxReasonLength)
        {
            return InvestigationOutcome.TooLong;
        }

        anomaly.WorkflowStatus = newStatus;
        db.AnomalyStatusHistory.Add(new AnomalyStatusHistory
        {
            AnomalyId = anomaly.Id,
            PreviousStatus = oldStatus,
            NewStatus = newStatus,
            Reason = reason,
            ChangedByUserId = userId,
            ChangedAt = DateTime.UtcNow
        });

        try
        {
            // One SaveChanges = one transaction: the new status and its history row are saved together or not at all.
            // EF adds "WHERE xmin = <version read above>" to the UPDATE, so if another user saved in the
            // few milliseconds since the check above, no row matches and nothing is overwritten.
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return InvestigationOutcome.Conflict;
        }

        // Audit after the main save (NFR6); nothing is logged when nothing was changed.
        await auditService.LogAsync(
            userId: userId,
            action: AuditActions.UpdateAnomalyStatus,
            outcome: AuditOutcome.Success,
            entityType: nameof(Anomaly),
            entityId: anomaly.Id.ToString(),
            details: new { from = oldStatus.ToString(), to = newStatus.ToString(), reason });

        return InvestigationOutcome.Saved;
    }

    public async Task<InvestigationOutcome> AddNoteAsync(long anomalyId, string? text, string userId)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return InvestigationOutcome.Empty;
        }
        if (text.Length > MaxNoteLength)
        {
            return InvestigationOutcome.TooLong;
        }
        if (!await db.Anomalies.AnyAsync(a => a.Id == anomalyId))
        {
            return InvestigationOutcome.NotFound;
        }

        // Notes are only added, never edited, and do not change the anomaly row,
        // so two people adding notes at the same time cannot overwrite each other (no version check needed).
        var note = new AnomalyNote
        {
            AnomalyId = anomalyId,
            NoteText = text,
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };
        db.AnomalyNotes.Add(note);
        await db.SaveChangesAsync();

        await auditService.LogAsync(
            userId: userId,
            action: AuditActions.AddAnomalyNote,
            outcome: AuditOutcome.Success,
            entityType: nameof(Anomaly),
            entityId: anomalyId.ToString(),
            details: new { noteId = note.Id });

        return InvestigationOutcome.Saved;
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
    
    /// <summary>
    /// Newest first; Id breaks ties because one detection run saves many anomalies at the same time.
    /// A stable order also keeps paging correct (no row on two pages).
    /// </summary>
    private static IQueryable<Anomaly> NewestFirst(IQueryable<Anomaly> query) =>
        query.OrderByDescending(a => a.DetectedAt).ThenByDescending(a => a.Id);

    /// <summary>The columns of one list row, shared by the list page and the CSV export.</summary>
    private static IQueryable<AnomalyListItemViewModel> ToListItems(IQueryable<Anomaly> query) =>
        query.Select(a => new AnomalyListItemViewModel(
            a.Id,
            a.InventoryNumber.PhoneNumber,
            a.RuleVersion.Rule.Name,
            a.RuleVersion.Severity,
            a.DetectedAt,
            a.WorkflowStatus,
            // Only changes made by a person; the first "New" entry is written by detection (no user).
            a.StatusChanges.Where(h => h.ChangedByUserId != null).Max(h => (DateTime?)h.ChangedAt),
            a.Notes.Count));
}