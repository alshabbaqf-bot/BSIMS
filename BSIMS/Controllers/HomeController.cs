using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using BSIMS.Models;
using BSIMS.ViewModels;
using Microsoft.AspNetCore.Authorization;

namespace BSIMS.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    /// <summary>Shows the generic error page.</summary>
    /// <remarks>Anonymous, so an error during sign-in can still be displayed.</remarks>
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
    
    /// <summary>Friendly page for error status codes (e.g. 404); the original status code is kept.</summary>
    public IActionResult HttpStatus(int id) => View(id);
}