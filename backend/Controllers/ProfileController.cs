using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public sealed class ProfileController(IProfileService profileService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<MemberProfileResponse>> GetProfile()
    {
        var profile = await profileService.GetCurrentProfileAsync(User);
        return profile is null ? Unauthorized() : Ok(profile);
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request)
    {
        var result = await profileService.UpdateCurrentProfileAsync(User, request);
        if (result.Unauthorized) return Unauthorized();
        if (result.Conflict)
            return Conflict(new { message = "Un compte existe déjà pour cette adresse e-mail." });
        if (result.Errors is not null)
            return BadRequest(new ValidationProblemDetails(result.Errors));

        return Ok(result.Profile);
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var result = await profileService.ChangePasswordAsync(User, request);
        if (result.Unauthorized) return Unauthorized();
        if (result.Errors is not null)
            return BadRequest(new ValidationProblemDetails(result.Errors));

        return NoContent();
    }
}
