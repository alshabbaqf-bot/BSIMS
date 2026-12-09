using System.Globalization;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Anomalies;

/// <summary>
/// Filters of the anomaly list, read from the query string (GET form). The filtered list therefore
/// has its own address: it can be bookmarked, opened from the dashboard and restored with Back.
/// </summary>
/// <remarks>
/// A class with setters (not a record) because model binding fills it property by property;
/// anything missing from the address keeps the default below.
/// </remarks>
public sealed class AnomalyListFilter
{
    /// <summary>Status value for New, Acknowledged and Investigating together (the default).</summary>
    public const string OpenStatuses = "Open";

    /// <summary>Status value for "no status filter".</summary>
    public const string AllStatuses = "All";

    public int? RuleId { get; set; }

    /// <summary>Severity of the rule version that found the anomaly.</summary>
    public Severity? Severity { get; set; }

    /// <summary>"Open", "All" or the name of one workflow status, e.g. "Investigating".</summary>
    public string? Status { get; set; } = OpenStatuses;

    /// <summary>First and last detection day as Bahrain calendar days (both included).</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    public int Page { get; set; } = 1;

    /// <summary>The one workflow status chosen, or null for "Open" / "All".</summary>
    public AnomalyWorkflowStatus? SingleStatus =>
        Enum.TryParse<AnomalyWorkflowStatus>(Status, ignoreCase: true, out var status) && Enum.IsDefined(status)
            ? status
            : null;

    public bool ShowsAllStatuses => string.Equals(Status, AllStatuses, StringComparison.OrdinalIgnoreCase);

    /// <summary>Any value that is not "All" or a real status counts as the default (open).</summary>
    public bool ShowsOpenOnly => !ShowsAllStatuses && SingleStatus is null;
    
    /// <summary>True when any filter differs from the default (open anomalies, no other filter).</summary>
    public bool HasFilters =>
        RuleId is not null || Severity is not null || !ShowsOpenOnly || From is not null || To is not null;

    public bool HasDateRangeError => From is { } from && To is { } to && from > to;

    /// <summary>
    /// The filters as query-string values for links (paging, Back from the details page).
    /// Only values that differ from the defaults are included, so the addresses stay short.
    /// </summary>
    public Dictionary<string, string> ToRouteValues(int page)
    {
        var values = new Dictionary<string, string>();

        if (RuleId is { } ruleId) values["ruleId"] = ruleId.ToString(CultureInfo.InvariantCulture);
        if (Severity is { } severity) values["severity"] = severity.ToString();
        if (!ShowsOpenOnly) values["status"] = ShowsAllStatuses ? AllStatuses : SingleStatus!.Value.ToString();
        if (From is { } from) values["from"] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (To is { } to) values["to"] = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (page > 1) values["page"] = page.ToString(CultureInfo.InvariantCulture);

        return values;
    }
}