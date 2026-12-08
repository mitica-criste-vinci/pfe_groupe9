using Kineline.Api.Auth;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, IGoogleAuthService googleAuthService) : ControllerBase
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

    [AllowAnonymous]
    [HttpGet("google/config")]
    public IActionResult GoogleConfig()
    {
        var clientId = googleAuthService.ClientId;
        return string.IsNullOrWhiteSpace(clientId)
            ? StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "La connexion Google n’est pas encore configurée." })
            : Ok(new GoogleClientConfigResponse(clientId));
    }

    [AllowAnonymous]
    [HttpPost("google")]
    public async Task<IActionResult> Google(GoogleAuthRequest request, CancellationToken cancellationToken)
    {
        var result = await googleAuthService.AuthenticateAsync(request, cancellationToken);
        if (result.IsNotConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "La connexion Google n’est pas encore configurée." });
        if (result.IsUnauthorized)
            return Unauthorized(new { message = "Le jeton Google est invalide ou son adresse e-mail n’est pas confirmée." });
        if (result.IsConflict)
            return Conflict(new
            {
                message = "Un compte Kineline existe déjà avec cette adresse. Connectez-vous avec votre méthode habituelle."
            });
        if (result.ValidationErrors is not null)
            return BadRequest(new ValidationProblemDetails(result.ValidationErrors));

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
