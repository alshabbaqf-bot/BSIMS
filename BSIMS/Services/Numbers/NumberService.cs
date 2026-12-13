using BSIMS.Data;
using BSIMS.Services.Anomalies;
using BSIMS.Services.Inventory;
using BSIMS.ViewModels.Anomalies;
using BSIMS.ViewModels.Numbers;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Numbers;

/// <summary>
/// Number search: exact match on the 8-digit number (unique index), so the search is fast
/// however many numbers are stored. The typed text is cleaned the same way as on import.
/// </summary>
public sealed class NumberService(AppDbContext db) : INumberService
{
    public async Task<NumberSearchViewModel> SearchAsync(string? query)
    {
        var phoneNumber = PhoneNumberNormalizer.Normalize(query);
        if (phoneNumber is null)
        {
            return new NumberSearchViewModel(query, null, null); // nothing typed, or not a valid number
        }

        var number = await db.InventoryNumbers
            .AsNoTracking()
            .Where(n => n.PhoneNumber == phoneNumber)
            .Select(n => new
            {
                n.Id,
                n.IsBtcNumber,
                n.VanityCategory,
                StatusCode = n.CurrentStatus != null ? n.CurrentStatus.Code : null,
                n.LastStatusChangedAt
            })
            .FirstOrDefaultAsync();

        if (number is null)
        {
            return new NumberSearchViewModel(query, phoneNumber, null);
        }

        var history = await HistoryRows(db, number.Id).ToListAsync();

        // All anomalies of this number (open and closed), same columns and order as the anomaly list.
        var anomalies = await AnomalyService
            .ToListItems(AnomalyService.NewestFirst(
                db.Anomalies.AsNoTracking().Where(a => a.InventoryNumberId == number.Id)))
            .ToListAsync();

        return new NumberSearchViewModel(query, phoneNumber, new NumberDetailsViewModel(
            phoneNumber, number.IsBtcNumber, number.VanityCategory,
            number.StatusCode, number.LastStatusChangedAt, history, anomalies));
    }

    /// <summary>
    /// A number's full history, newest first (the current state at the top).
    /// Same tie-break as the rules (SourceAuditId) so the order is always stable.
    /// </summary>
    internal static IQueryable<NumberHistoryRowViewModel> HistoryRows(AppDbContext db, long inventoryNumberId) =>
        db.StatusHistory
            .AsNoTracking()
            .Where(h => h.InventoryNumberId == inventoryNumberId)
            .OrderByDescending(h => h.ChangedAt)
            .ThenByDescending(h => h.SourceAuditId)
            .Select(h => new NumberHistoryRowViewModel(
                h.Id,
                h.ChangedAt,
                h.Status.Code,
                h.NumberType.Name,
                h.CustomerId,
                h.PoolType,
                h.ImportBatch.FileName));
}