using BSIMS.ViewModels.Anomalies;

namespace BSIMS.Services.Anomalies;

/// <summary>Reads and updates anomalies for the investigation pages.</summary>
public interface IAnomalyService
{
    /// <summary>One page of anomalies matching the filters, newest first.</summary>
    Task<AnomalyListViewModel> GetListAsync(AnomalyListFilter filter);
}