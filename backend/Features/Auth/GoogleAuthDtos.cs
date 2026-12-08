using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Auth;

public sealed class GoogleAuthRequest
{
    [Required, StringLength(10000)]
    public string IdToken { get; init; } = "";

    [StringLength(100)]
    public string? FirstName { get; init; }

    [StringLength(100)]
    public string? LastName { get; init; }

    public DateOnly? BirthDate { get; init; }

    [StringLength(300)]
    public string? Address { get; init; }
}

public sealed record GoogleClientConfigResponse(string ClientId);

public sealed record GoogleProfileCompletionDto(string Email, string? FirstName, string? LastName);

public sealed record GoogleAuthResponse(
    bool RequiresProfileCompletion,
    AuthResponse? Authentication = null,
    GoogleProfileCompletionDto? Profile = null);
