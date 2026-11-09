namespace BSIMS.Models.Reference;

/// <summary>A permitted status change in the number lifecycle. Used by the InvalidTransition rule.</summary>
public class AllowedTransition
{
    public int Id { get; set; }

    public int FromStatusId { get; set; }
    public Status FromStatus { get; set; } = null!;

    public int ToStatusId { get; set; }
    public Status ToStatus { get; set; } = null!;

    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}