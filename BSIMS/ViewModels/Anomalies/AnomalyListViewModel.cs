namespace BSIMS.ViewModels.Anomalies;

/// <summary>One page of the anomaly list plus what the filter form needs.</summary>
/// <param name="Filter">The filters as requested (shown again in the form).</param>
/// <param name="Page">The page actually shown (a page past the end becomes the last page).</param>
public sealed record AnomalyListViewModel(
    AnomalyListFilter Filter,
    IReadOnlyList<AnomalyListItemViewModel> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<RuleOptionViewModel> Rules)
{
    public int TotalPages => Math.Max(1, (TotalCount + PageSize - 1) / PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    /// <summary>Position of the first and last row on this page, e.g. "21–40 of 95".</summary>
    public int FirstItem => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItem => (Page - 1) * PageSize + Items.Count;
}