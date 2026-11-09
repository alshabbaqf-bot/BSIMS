namespace BSIMS.Models.Rules.Enums;

/// <summary>
/// Kind of check a rule performs. Each value has one evaluator class and one configuration record.
/// Adding a rule type needs code only; the database stores the name as text.
/// </summary>
public enum RuleType
{
    InvalidTransition,
    QuarantineDuration,
    MaxDaysInStatus,
    PostQuarantineTransition,
    QuarantineReassignOwner
}