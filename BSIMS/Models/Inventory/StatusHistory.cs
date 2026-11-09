using BSIMS.Models.Import;
using BSIMS.Models.Reference;

namespace BSIMS.Models.Inventory;

/// <summary>
/// One status change of a number, imported from the source audit extract.
/// History is always ordered by ChangedAt, then SourceAuditId.
/// </summary>
public class StatusHistory
{
    public long Id { get; set; }

    /// <summary>Source audit row id (poid_id0). Unique; used to skip duplicates on re-import.</summary>
    public long SourceAuditId { get; set; }

    public long InventoryNumberId { get; set; }
    public InventoryNumber InventoryNumber { get; set; } = null!;

    public int StatusId { get; set; }
    public Status Status { get; set; } = null!;

    public int NumberTypeId { get; set; }
    public NumberType NumberType { get; set; } = null!;

    /// <summary>Owning customer at the time of the change. Null when unassigned.</summary>
    public string? CustomerId { get; set; }

    public string? PoolType { get; set; }

    /// <summary>Time of the change in the source system, stored in UTC.</summary>
    public DateTime ChangedAt { get; set; }

    public long ImportBatchId { get; set; }
    public ImportBatch ImportBatch { get; set; } = null!;

    /// <summary>Line number in the imported CSV, for tracing a record back to its source file.</summary>
    public int SourceRowNumber { get; set; }
}