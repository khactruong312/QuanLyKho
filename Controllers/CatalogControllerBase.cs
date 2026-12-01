using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

public abstract class CatalogControllerBase : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Forbid();
        }
    }

    protected void ShowErrors(CatalogResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        if (result.Conflict)
        {
            Response.StatusCode = StatusCodes.Status409Conflict;
            ViewData["Conflict"] = true;
        }
    }
}
