using System.Text.Json;
using System.Text.Json.Nodes;
using BSIMS.Data;
using BSIMS.Models.Anomalies;
using BSIMS.Models.Audit;
using BSIMS.Models.Rules;
using BSIMS.Services.Audit;
using BSIMS.Services.Detection;
using BSIMS.ViewModels.Rules;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Services.Rules;

/// <summary>
/// Rule management. A change to severity or settings is saved as a new rule version and old
/// versions are never edited, so every anomaly keeps a link to the exact settings that found it.
/// </summary>
public sealed class RuleService(
    AppDbContext db,
    IEnumerable<IRuleEvaluator> evaluators,
    IAuditService auditService) : IRuleService
{
    /// <summary>Same limit as the database column RuleVersions.ChangeReason.</summary>
    public const int MaxReasonLength = 300;

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    public async Task<IReadOnlyList<RuleListItemViewModel>> GetListAsync()
    {
        // Open anomalies per rule, over all its versions (the rule is the same problem type).
        Dictionary<int, int> openByRule = await db.Anomalies
            .Where(a => a.WorkflowStatus != AnomalyWorkflowStatus.Resolved
                        && a.WorkflowStatus != AnomalyWorkflowStatus.FalsePositive)
            .GroupBy(a => a.RuleVersion.RuleId)
            .Select(g => new { RuleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RuleId, x => x.Count);

        var rules = await db.Rules
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new
            {
                r.Id, r.RuleCode, r.Name, r.IsActive,
                Current = r.Versions
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => new { v.VersionNumber, v.Severity, v.CreatedAt, ChangedBy = v.CreatedByUser.FullName })
                    .First()
            })
            .ToListAsync();

        // (for me) "Last change" = when the current version was saved; switching Active only is in the audit log.
        return rules
            .Select(r => new RuleListItemViewModel(
                r.Id, r.RuleCode, r.Name, r.Current.Severity, r.IsActive, r.Current.VersionNumber,
                r.Current.CreatedAt, r.Current.ChangedBy, openByRule.GetValueOrDefault(r.Id)))
            .ToList();
    }

    public async Task<RuleEditViewModel?> GetEditAsync(int ruleId, RuleEditInput? postedInput = null)
    {
        var rule = await db.Rules
            .AsNoTracking()
            .Where(r => r.Id == ruleId)
            .Select(r => new { r.Id, r.RuleCode, r.Name, r.Description, r.RuleType, r.IsActive })
            .FirstOrDefaultAsync();

        if (rule is null)
        {
            return null;
        }

        List<RuleVersionViewModel> versions = await db.RuleVersions
            .AsNoTracking()
            .Where(v => v.RuleId == ruleId)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new RuleVersionViewModel(
                v.VersionNumber, v.Severity, v.ConfigurationJson, v.ChangeReason, v.CreatedByUser.FullName, v.CreatedAt))
            .ToListAsync();

        RuleVersionViewModel current = versions[0];

        // After a failed save the form shows what the admin typed, not the saved values.
        RuleEditInput input = postedInput ?? new RuleEditInput
        {
            Severity = current.Severity,
            IsActive = rule.IsActive,
            SettingsJson = Indent(current.SettingsJson),
            SeenVersionNumber = current.VersionNumber
        };

        return new RuleEditViewModel(
            rule.Id, rule.RuleCode, rule.Name, rule.Description, current.Severity, rule.IsActive,
            current.VersionNumber, RuleSettingsHints.For(rule.RuleType), versions, input);
    }

    public async Task<RuleSaveResult> SaveAsync(int ruleId, RuleEditInput input, string userId)
    {
        Rule? rule = await db.Rules.FirstOrDefaultAsync(r => r.Id == ruleId);
        if (rule is null)
        {
            return new RuleSaveResult(RuleSaveOutcome.NotFound);
        }

        RuleVersion current = await db.RuleVersions
            .AsNoTracking()
            .Where(v => v.RuleId == ruleId)
            .OrderByDescending(v => v.VersionNumber)
            .FirstAsync();

        if (current.VersionNumber != input.SeenVersionNumber)
        {
            return new RuleSaveResult(RuleSaveOutcome.Conflict);
        }

        string reason = input.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0)
        {
            return Invalid("Enter a reason for the change.");
        }
        if (reason.Length > MaxReasonLength)
        {
            return Invalid($"The reason can have at most {MaxReasonLength} characters.");
        }

        // Settings are checked by the same evaluator the detection engine uses,
        // so a saved version can always run (bad settings never reach a detection run).
        IRuleEvaluator? evaluator = evaluators.FirstOrDefault(e => e.RuleType == rule.RuleType);
        if (evaluator is null)
        {
            return Invalid("This rule type has no checker yet, so it cannot be changed.");
        }

        JsonNode? newSettings;
        try
        {
            newSettings = JsonNode.Parse(input.SettingsJson ?? string.Empty);
            if (newSettings is not JsonObject)
            {
                return Invalid("The settings must be one JSON object: { ... }.");
            }
            evaluator.ReadSettings(newSettings.ToJsonString());
        }
        catch (JsonException)
        {
            return Invalid("The settings are not valid JSON, or a value has the wrong type (for example text instead of a number).");
        }
        catch (InvalidOperationException ex)
        {
            // The evaluator's own messages are written for the user ("... greater than zero").
            return Invalid(ex.Message);
        }

        bool settingsChanged = !JsonNode.DeepEquals(JsonNode.Parse(current.ConfigurationJson), newSettings);
        bool severityChanged = input.Severity != current.Severity;
        bool activeChanged = input.IsActive != rule.IsActive;

        if (!settingsChanged && !severityChanged && !activeChanged)
        {
            return new RuleSaveResult(RuleSaveOutcome.NothingChanged, VersionNumber: current.VersionNumber);
        }

        bool wasActive = rule.IsActive;
        bool newVersion = settingsChanged || severityChanged;
        int versionNumber = newVersion ? current.VersionNumber + 1 : current.VersionNumber;

        if (newVersion)
        {
            db.RuleVersions.Add(new RuleVersion
            {
                RuleId = rule.Id,
                VersionNumber = versionNumber,
                ConfigurationJson = newSettings.ToJsonString(),
                Severity = input.Severity,
                ChangeReason = reason,
                CreatedByUserId = userId,
                CreatedAt = DateTime.UtcNow
            });
        }

        // Active is on the rule, not the version: switching a rule off does not change its settings.
        rule.IsActive = input.IsActive;

        try
        {
            // One SaveChanges = one transaction: the new version and the active flag are saved together.
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // The unique index (RuleId, VersionNumber) stops two admins saving the same version at the same moment.
            return new RuleSaveResult(RuleSaveOutcome.Conflict);
        }

        await auditService.LogAsync(
            userId: userId,
            action: AuditActions.UpdateRule,
            outcome: AuditOutcome.Success,
            entityType: nameof(Rule),
            entityId: rule.Id.ToString(),
            details: new
            {
                ruleCode = rule.RuleCode,
                fromVersion = current.VersionNumber,
                toVersion = versionNumber,
                fromSeverity = current.Severity.ToString(),
                toSeverity = input.Severity.ToString(),
                settingsChanged,
                wasActive,
                isActive = rule.IsActive,
                reason
            });

        return new RuleSaveResult(RuleSaveOutcome.Saved, VersionNumber: versionNumber, NewVersionCreated: newVersion);
    }

    private static RuleSaveResult Invalid(string message) => new(RuleSaveOutcome.Invalid, message);

    /// <summary>Pretty-prints stored JSON so it is easy to edit in the form.</summary>
    private static string Indent(string json) => JsonNode.Parse(json)?.ToJsonString(IndentedJson) ?? json;
}