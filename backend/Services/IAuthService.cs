using System.Security.Claims;
using Kineline.Api.Auth;

namespace Kineline.Api.Services;

public interface IAuthService
{
    Task<AuthOperationResult<AuthResponse>> RegisterAsync(RegisterRequest request);
    Task<AuthOperationResult<AuthResponse>> LoginAsync(LoginRequest request);
    Task<AuthUserDto?> GetCurrentUserAsync(ClaimsPrincipal principal);
}

public sealed record AuthOperationResult<T>(
    T? Value = default,
    Dictionary<string, string[]>? ValidationErrors = null,
    bool IsConflict = false,
    bool IsUnauthorized = false);
