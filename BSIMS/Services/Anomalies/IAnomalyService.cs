using BSIMS.Models.Anomalies;
using BSIMS.ViewModels.Anomalies;

namespace BSIMS.Services.Anomalies;

/// <summary>Reads and updates anomalies for the investigation pages.</summary>
public interface IAnomalyService
{
    /// <summary>One page of anomalies matching the filters, newest first.</summary>
    Task<AnomalyListViewModel> GetListAsync(AnomalyListFilter filter);
    
    /// <summary>The anomaly with its evidence, the number's history, workflow history and notes; null if it does not exist.</summary>
    Task<AnomalyDetailsViewModel?> GetDetailsAsync(long id);
    
    /// <summary>
    /// Moves the anomaly to a new workflow status and records who, when and why.
    /// <paramref name="seenVersion"/> is the version the user saw; a newer one means a conflict.
    /// </summary>
    Task<InvestigationOutcome> ChangeStatusAsync(
        long anomalyId, AnomalyWorkflowStatus newStatus, string? reason, uint seenVersion, string userId);

    /// <summary>Adds an investigation note (also allowed on closed anomalies).</summary>
    Task<InvestigationOutcome> AddNoteAsync(long anomalyId, string? text, string userId);
}