using System.Security.Claims;
using Kineline.Api.Data.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

internal static class BillingResults
{
    public static IActionResult ToActionResult<T>(this ControllerBase controller, BillingResult<T> result)
    {
        if (result.Error is null) return controller.Ok(result.Value);
        var body = new { message = result.Error.Message };
        return result.Error.Code switch
        {
            BillingErrorCode.NotFound => controller.NotFound(body),
            BillingErrorCode.Conflict => controller.Conflict(body),
            BillingErrorCode.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, body),
            _ => controller.BadRequest(body)
        };
    }

    public static string? UserId(this ControllerBase controller) => controller.User.FindFirstValue(ClaimTypes.NameIdentifier);
}
