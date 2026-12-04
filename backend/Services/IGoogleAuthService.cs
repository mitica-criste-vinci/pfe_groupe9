using Kineline.Api.Auth;

namespace Kineline.Api.Services;

public interface IGoogleAuthService
{
    string? ClientId { get; }
    Task<GoogleAuthOperationResult> AuthenticateAsync(GoogleAuthRequest request, CancellationToken cancellationToken);
}

public sealed record GoogleAuthOperationResult(
    GoogleAuthResponse? Value = null,
    Dictionary<string, string[]>? ValidationErrors = null,
    bool IsConflict = false,
    bool IsUnauthorized = false,
    bool IsNotConfigured = false);
