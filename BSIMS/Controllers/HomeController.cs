using System.Diagnostics;
using BSIMS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>
/// Error pages. Anonymous, so they can also be shown before sign-in (e.g. an error on the login page).
/// </summary>
[AllowAnonymous]
public class HomeController : Controller
{
    /// <summary>Shows the generic error page.</summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
    
    /// <summary>Friendly page for error status codes (e.g. 404); the original status code is kept.</summary>
    public IActionResult HttpStatus(int id) => View(id);
}