using System.Security.Claims;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Microsoft.AspNetCore.Identity;

namespace Kineline.Api.Services;

public sealed class ProfileService(UserManager<ApplicationUser> users) : IProfileService
{
    public async Task<MemberProfileResponse?> GetCurrentProfileAsync(ClaimsPrincipal principal)
    {
        var user = await users.GetUserAsync(principal);
        return user is null ? null : ToResponse(user);
    }

    public async Task<ProfileOperationResult> UpdateCurrentProfileAsync(
        ClaimsPrincipal principal,
        UpdateProfileRequest request)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return new ProfileOperationResult(Unauthorized: true);

        if (request.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return new ProfileOperationResult(Errors: new Dictionary<string, string[]>
            {
                ["birthDate"] = ["La date de naissance ne peut pas être dans le futur."]
            });
        }

        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? null
            : request.PhoneNumber.Trim();
        if (request.SmsContactConsent && phoneNumber is null)
        {
            return new ProfileOperationResult(Errors: new Dictionary<string, string[]>
            {
                ["phoneNumber"] = ["Un numéro de téléphone est requis pour accepter un contact par SMS."]
            });
        }

        var email = request.Email.Trim();
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        var existingEmailUser = await users.FindByEmailAsync(email);
        if (existingEmailUser is not null && existingEmailUser.Id != user.Id)
            return new ProfileOperationResult(Conflict: true);

        var existingUserName = await users.FindByNameAsync(email);
        if (existingUserName is not null && existingUserName.Id != user.Id)
            return new ProfileOperationResult(Conflict: true);

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.BirthDate = request.BirthDate!.Value;
        user.Address = request.Address.Trim();
        user.Email = email;
        user.UserName = email;
        if (emailChanged) user.EmailConfirmed = false;
        user.SmsContactConsent = request.SmsContactConsent;
        if (!string.Equals(user.PhoneNumber, phoneNumber, StringComparison.Ordinal))
        {
            user.PhoneNumber = phoneNumber;
            user.PhoneNumberConfirmed = false;
        }

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                return new ProfileOperationResult(Conflict: true);

            var errors = result.Errors
                .GroupBy(error => string.IsNullOrWhiteSpace(error.Code) ? "profile" : error.Code)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
            return new ProfileOperationResult(Errors: errors);
        }

        return new ProfileOperationResult(Profile: ToResponse(user), Succeeded: true);
    }

    public async Task<ProfileOperationResult> ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return new ProfileOperationResult(Unauthorized: true);

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Succeeded) return new ProfileOperationResult(Succeeded: true);

        var errors = result.Errors
            .GroupBy(error => error.Code == "PasswordMismatch" ? "currentPassword" : "newPassword")
            .ToDictionary(group => group.Key, group => group
                .Select(error => error.Code == "PasswordMismatch"
                    ? "Le mot de passe actuel est incorrect."
                    : error.Description)
                .ToArray());
        return new ProfileOperationResult(Errors: errors);
    }

    private static MemberProfileResponse ToResponse(ApplicationUser user) => new(
        user.FirstName,
        user.LastName,
        user.BirthDate,
        user.Address,
        user.Email ?? "",
        user.PhoneNumber,
        user.SmsContactConsent);
}
