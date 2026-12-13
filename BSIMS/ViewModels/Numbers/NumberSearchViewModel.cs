namespace BSIMS.ViewModels.Numbers;

/// <summary>The number search page: what was typed and what was found.</summary>
/// <param name="Query">The text as typed (shown again in the field).</param>
/// <param name="PhoneNumber">The query as an 8-digit number; null when it is empty or not a valid number.</param>
/// <param name="Number">The number's data; null when it is not in the uploaded data.</param>
public sealed record NumberSearchViewModel(string? Query, string? PhoneNumber, NumberDetailsViewModel? Number)
{
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);
}