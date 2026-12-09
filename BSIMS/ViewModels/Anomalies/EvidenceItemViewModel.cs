namespace BSIMS.ViewModels.Anomalies;

/// <summary>One readable line of an anomaly's evidence, e.g. "Exit status" / "UNASSIGNED".</summary>
public sealed record EvidenceItemViewModel(string Label, string Value);