namespace BSIMS.Services.Inventory;

/// <summary>
/// Converts Bahraini phone numbers to one standard form: the 8-digit local number.
/// Used by the import and by number search, so the same number is always stored
/// and searched in the same way.
/// </summary>
public static class PhoneNumberNormalizer
{
    private const int LocalNumberLength = 8;
    private const string CountryCode = "973";
    private const string PlusPrefix = "+973";
    private const string InternationalPrefix = "00973";

    /// <summary>
    /// Returns the 8-digit local number, or <c>null</c> if the value is not a valid Bahraini number.
    /// </summary>
    /// <example>"+973 3312-3456" → "33123456"; "3312345" → null</example>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // Remove formatting characters that people and systems often add.
        var number = value
            .Replace(" ", "")
            .Replace("-", "")
            .Replace("(", "")
            .Replace(")", "");

        // Remove the country code in its usual forms.
        if (number.StartsWith(PlusPrefix))
            number = number[PlusPrefix.Length..];
        else if (number.StartsWith(InternationalPrefix))
            number = number[InternationalPrefix.Length..];
        else if (number.Length == CountryCode.Length + LocalNumberLength && number.StartsWith(CountryCode))
            // Only when 11 digits long: an 8-digit local number may itself start with "973".
            number = number[CountryCode.Length..];

        // IsAsciiDigit (not IsDigit): rejects Arabic-Indic digits, which would not match stored numbers.
        return number.Length == LocalNumberLength && number.All(char.IsAsciiDigit)
            ? number
            : null;
    }
}