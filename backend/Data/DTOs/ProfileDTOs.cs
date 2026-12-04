using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed class UpdateProfileRequest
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

    [Phone, StringLength(32)]
    [RegularExpression(@"^\+32(?:[\s().-]*\d){8,9}$", ErrorMessage = "Le numéro doit commencer par +32, par exemple +32 4XX XX XX XX.")]
    public string? PhoneNumber { get; init; }

    public bool SmsContactConsent { get; init; }
}

public sealed class ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; init; } = "";

    [Required, StringLength(100, MinimumLength = 12)]
    public string NewPassword { get; init; } = "";

    [Required, Compare(nameof(NewPassword), ErrorMessage = "La confirmation du nouveau mot de passe ne correspond pas.")]
    public string ConfirmNewPassword { get; init; } = "";
}

public sealed record MemberProfileResponse(
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string Address,
    string Email,
    string? PhoneNumber,
    bool SmsContactConsent);

public sealed record ProfileOperationResult(
    MemberProfileResponse? Profile = null,
    Dictionary<string, string[]>? Errors = null,
    bool Conflict = false,
    bool Unauthorized = false,
    bool Succeeded = false);
