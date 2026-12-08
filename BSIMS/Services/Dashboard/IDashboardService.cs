using BSIMS.ViewModels.Dashboard;

namespace BSIMS.Services.Dashboard;

/// <summary>Reads the figures for the dashboard (FR3). Read-only: never changes data.</summary>
public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync();
}