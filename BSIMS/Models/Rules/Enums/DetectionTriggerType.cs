namespace BSIMS.Models.Rules.Enums;

/// <summary>What started a detection run.</summary>
public enum DetectionTriggerType
{
    /// <summary>Runs automatically after an import, for the numbers in that batch only.</summary>
    Import,

    /// <summary>Started by a user, for all numbers.</summary>
    Manual
}