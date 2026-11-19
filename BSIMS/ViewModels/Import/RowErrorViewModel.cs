namespace BSIMS.ViewModels.Import;

/// <summary>One failed row shown on the import result page.</summary>
public sealed record RowErrorViewModel(int LineNumber, string? RawData, string ErrorMessage);