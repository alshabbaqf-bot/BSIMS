using BSIMS.ViewModels.Numbers;

namespace BSIMS.Services.Numbers;

/// <summary>Number search and history (FR4).</summary>
public interface INumberService
{
    /// <summary>Finds one number by exact match after normalising the typed text.</summary>
    Task<NumberSearchViewModel> SearchAsync(string? query);
}