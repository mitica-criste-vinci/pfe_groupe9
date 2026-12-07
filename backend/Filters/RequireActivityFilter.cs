using Kineline.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Filters;

public sealed class RequireActivityFilter(ApplicationDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        if (!context.ActionArguments.TryGetValue("activityId", out var value)
            || value is not int activityId)
            throw new InvalidOperationException(
                "RequireActivityFilter requires an int action parameter named activityId.");

        var exists = await db.Activities.AnyAsync(
            activity => activity.Id == activityId,
            context.HttpContext.RequestAborted);

        if (!exists)
        {
            context.Result = new NotFoundObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "L’activité indiquée n’existe pas."
            });
            return;
        }

        await next();
    }
}