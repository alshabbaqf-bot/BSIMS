using BSIMS.Models.Rules.Enums;

namespace BSIMS.ViewModels.Dashboard;

/// <summary>The latest detection run (after an upload or started by hand).</summary>
public sealed record LastDetectionRunViewModel(long Id, DateTime StartedAtUtc, DetectionRunStatus Status);