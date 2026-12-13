using System.Diagnostics;
using BSIMS.Services.Numbers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BSIMS.Controllers;

/// <summary>Number search and history (FR4). Open to every signed-in user.</summary>
[Authorize]
public sealed class NumbersController(INumberService numbers, ILogger<NumbersController> logger) : Controller
{
    /// <summary>Search form and result. GET: searching changes nothing, and a result can be linked.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? number)
    {
        var stopwatch = Stopwatch.StartNew();
        var model = await numbers.SearchAsync(number);
        stopwatch.Stop();

        if (model.HasQuery)
        {
            logger.LogInformation("Number search took {ElapsedMs} ms (found: {Found})",
                stopwatch.ElapsedMilliseconds, model.Number is not null);
        }

        return View(model);
    }
}