using System.ComponentModel.DataAnnotations;

namespace BSIMS.ViewModels.Import;

/// <summary>Form data for the file upload page.</summary>
public sealed class UploadViewModel
{
    /// <summary>The uploaded extract (bound from the multipart form by name).</summary>
    [Required(ErrorMessage = "Choose a file to import.")]
    [Display(Name = "Inventory extract")]
    public IFormFile? File { get; set; }
    
    /// <summary>Set when exactly this file was already imported; the page links to that import.</summary>
    public long? AlreadyImportedBatchId { get; set; }
}