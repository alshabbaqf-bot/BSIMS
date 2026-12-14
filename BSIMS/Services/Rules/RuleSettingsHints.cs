using BSIMS.Models.Rules.Enums;

namespace BSIMS.Services.Rules;

/// <summary>Short help text under the settings box, one per rule type.</summary>
public static class RuleSettingsHints
{
    public static string For(RuleType ruleType) => ruleType switch
    {
        RuleType.QuarantineDuration =>
            "mobileDays, fixedLineDays, nonBtcDays: minimum days in quarantine for each group (whole numbers above 0).",
        RuleType.QuarantineReassignOwner =>
            "This rule has no settings: keep {}. Use Severity and Active to change it.",
        RuleType.InvalidTransition =>
            "excludedStatusIds: statuses whose steps are not checked, for example [6, 7, 8, 16].",
        RuleType.MaxDaysInStatus =>
            "statusId: the status to watch; maxDays: days allowed in it (above 0). expectedNextStatusId is for reference only.",
        RuleType.PostQuarantineTransition =>
            "knownPools: pools with their own rows; mappings: rows checked in order, the first match wins.",
        _ => "Settings as a JSON object."
    };
}