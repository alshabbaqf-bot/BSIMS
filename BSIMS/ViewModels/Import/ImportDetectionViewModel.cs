using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Import;

/// <summary>The detection result shown on an upload's result page (the latest run for that upload).</summary>
public sealed record ImportDetectionViewModel(
    long RunId,
    DetectionRunStatus RunStatus,
    int NumbersEvaluated,
    int NewAnomalies,
    int ExistingAnomalies,
    string? ErrorMessage,
    IReadOnlyList<RuleAnomalyCountViewModel> NewAnomaliesByRule);

/// <summary>How many new anomalies one rule found in a run.</summary>
public sealed record RuleAnomalyCountViewModel(string RuleName, int Count);