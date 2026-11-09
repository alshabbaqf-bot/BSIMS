using BSIMS.Models.Reference;

namespace BSIMS.Models.Inventory;

/// <summary>
/// A telephone number. Holds attributes that do not change over the lifecycle,
/// plus a cached copy of the latest status for fast dashboard queries.
/// </summary>
public class InventoryNumber
{
    public long Id { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public bool IsBtcNumber { get; set; }

    /// <summary>Vanity category (1–6). Null for non-vanity numbers.</summary>
    public int? VanityCategory { get; set; }

    /// <summary>Cached latest status. Updated on import only when the incoming change is newer.</summary>
    public int? CurrentStatusId { get; set; }
    public Status? CurrentStatus { get; set; }
    public DateTime? LastStatusChangedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<StatusHistory> History { get; set; } = new List<StatusHistory>();
}