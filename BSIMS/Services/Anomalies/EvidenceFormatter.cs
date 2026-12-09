using System.Globalization;
using System.Text;
using System.Text.Json;
using BSIMS.ViewModels.Anomalies;
using BSIMS.ViewModels.Shared;

namespace BSIMS.Services.Anomalies;

/// <summary>
/// Turns an anomaly's evidence JSON into readable label/value lines for the details page.
/// Works the same for every rule, so a new rule type needs no change here or in the page (NFR5).
/// </summary>
public static class EvidenceFormatter
{
    // Words shown in capitals in labels ("isBtcNumber" → "Is BTC number").
    private static readonly Dictionary<string, string> Acronyms =
        new(StringComparer.OrdinalIgnoreCase) { ["btc"] = "BTC" };

    public static IReadOnlyList<EvidenceItemViewModel> Format(
        string evidenceJson,
        IReadOnlyDictionary<int, string> statusCodes,
        IReadOnlyDictionary<int, string> numberTypeNames)
    {
        try
        {
            using var document = JsonDocument.Parse(evidenceJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return [new EvidenceItemViewModel("Details", evidenceJson)];
            }

            // ToList inside the using block: the JSON elements are only valid while the document is open.
            return document.RootElement
                .EnumerateObject()
                .Select(property => FormatProperty(property, statusCodes, numberTypeNames))
                .ToList();
        }
        catch (JsonException)
        {
            // Evidence is always written as JSON by detection; if it is ever damaged, show it as it is
            // instead of failing the whole page.
            return [new EvidenceItemViewModel("Details", evidenceJson)];
        }
    }

    private static EvidenceItemViewModel FormatProperty(
        JsonProperty property,
        IReadOnlyDictionary<int, string> statusCodes,
        IReadOnlyDictionary<int, string> numberTypeNames)
    {
        var words = SplitWords(property.Name);

        // "…StatusId" and "…NumberTypeId" hold ids: show the status code / type name instead
        // and drop "id" from the label ("exitStatusId": 3 → "Exit status": UNASSIGNED).
        var lookup = FindLookup(words, statusCodes, numberTypeNames);
        if (lookup is not null)
        {
            words.Remove("id");
            var value = property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var id)
                ? lookup.GetValueOrDefault(id, $"#{id}")
                : FormatValue(property.Value);
            return new EvidenceItemViewModel(ToLabel(words), value);
        }

        return new EvidenceItemViewModel(ToLabel(words), FormatValue(property.Value));
    }

    /// <summary>Which lookup table an id key needs, or null when the key is not a status or number type id.</summary>
    private static IReadOnlyDictionary<int, string>? FindLookup(
        List<string> words,
        IReadOnlyDictionary<int, string> statusCodes,
        IReadOnlyDictionary<int, string> numberTypeNames)
    {
        var idIndex = words.IndexOf("id");
        if (idIndex >= 1 && words[idIndex - 1] == "status") return statusCodes;
        if (idIndex >= 2 && words[idIndex - 1] == "type" && words[idIndex - 2] == "number") return numberTypeNames;
        return null;
    }

    private static string FormatValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => FormatText(value.GetString()),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Array => value.GetArrayLength() == 0
            ? "–"
            : string.Join(", ", value.EnumerateArray().Select(FormatValue)),
        JsonValueKind.Object => value.GetRawText(),
        _ => "–" // null, e.g. no exit yet
    };

    /// <summary>Dates are stored as ISO 8601 UTC ("2026-02-02T09:14:00Z") and shown like every other date.</summary>
    private static string FormatText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "–";

        if (text.Length >= 19 && text[4] == '-' && text[10] == 'T'
            && DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
        {
            return UiFormat.Time(utc);
        }

        return text;
    }

    /// <summary>"exitStatusId" → ["exit", "status", "id"].</summary>
    private static List<string> SplitWords(string name)
    {
        var words = new List<string>();
        var current = new StringBuilder();

        foreach (var character in name)
        {
            if (char.IsUpper(character) && current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }
            current.Append(char.ToLowerInvariant(character));
        }

        if (current.Length > 0) words.Add(current.ToString());
        return words;
    }

    /// <summary>["is", "btc", "number"] → "Is BTC number".</summary>
    private static string ToLabel(List<string> words)
    {
        if (words.Count == 0) return string.Empty;

        var shown = words.Select(word => Acronyms.GetValueOrDefault(word, word)).ToList();
        shown[0] = char.ToUpperInvariant(shown[0][0]) + shown[0][1..];
        return string.Join(' ', shown);
    }
}