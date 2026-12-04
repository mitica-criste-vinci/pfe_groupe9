using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Auth;

public sealed class RegisterRequest
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string FirstName { get; init; } = "";

    [Required, StringLength(100, MinimumLength = 1)]
    public string LastName { get; init; } = "";

    [Required]
    public DateOnly? BirthDate { get; init; }

    [Required, StringLength(300, MinimumLength = 5)]
    public string Address { get; init; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Required, StringLength(100, MinimumLength = 12)]
    public string Password { get; init; } = "";

    [Required]
    public string ConfirmPassword { get; init; } = "";
}

public sealed class LoginRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = "";

    [Required]
    public string Password { get; init; } = "";
}

public sealed record AuthUserDto(string Id, string FirstName, string LastName, string Email, IReadOnlyList<string> Roles);
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, AuthUserDto User);
