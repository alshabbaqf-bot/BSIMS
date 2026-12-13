namespace BSIMS.ViewModels.Anomalies;

/// <summary>One investigation note.</summary>
public sealed record NoteViewModel(string Text, string AuthorName, DateTime CreatedAtUtc);