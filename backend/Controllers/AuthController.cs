using Kineline.Api.Auth;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var result = await authService.RegisterAsync(request);
        if (result.ValidationErrors is not null)
            return BadRequest(new ValidationProblemDetails(result.ValidationErrors));
        if (result.IsConflict)
            return Conflict(new { message = "Un compte existe déjà pour cette adresse e-mail." });

        return Created("/api/auth/me", result.Value);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await authService.LoginAsync(request);
        if (result.ValidationErrors is not null)
            return BadRequest(new ValidationProblemDetails(result.ValidationErrors));
        if (result.IsUnauthorized) return Unauthorized();

        return Ok(result.Value);
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await authService.GetCurrentUserAsync(User);
        return user is null ? Unauthorized() : Ok(user);
    }
}
