using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Kineline.Api.Auth;
using Kineline.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Kineline.Api.Services;

public sealed class AuthService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    JwtTokenService tokens) : IAuthService
{
    public async Task<AuthOperationResult<AuthResponse>> RegisterAsync(RegisterRequest request)
    {
        var errors = Validate(request);
        if (request.Password != request.ConfirmPassword)
            errors["confirmPassword"] = ["La confirmation du mot de passe ne correspond pas."];
        if (request.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow))
            errors["birthDate"] = ["La date de naissance ne peut pas être dans le futur."];
        if (errors.Count > 0) return new AuthOperationResult<AuthResponse>(ValidationErrors: errors);

        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            BirthDate = request.BirthDate!.Value,
            Address = request.Address.Trim()
        };

        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail"))
                return new AuthOperationResult<AuthResponse>(IsConflict: true);

            var identityErrors = result.Errors
                .GroupBy(error => string.IsNullOrWhiteSpace(error.Code) ? "account" : error.Code)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
            return new AuthOperationResult<AuthResponse>(ValidationErrors: identityErrors);
        }

        await users.AddToRoleAsync(user, nameof(AppRole.Client));
        return new AuthOperationResult<AuthResponse>(await tokens.CreateAsync(user));
    }

    public async Task<AuthOperationResult<AuthResponse>> LoginAsync(LoginRequest request)
    {
        var errors = Validate(request);
        if (errors.Count > 0) return new AuthOperationResult<AuthResponse>(ValidationErrors: errors);

        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return new AuthOperationResult<AuthResponse>(IsUnauthorized: true);

        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded) return new AuthOperationResult<AuthResponse>(IsUnauthorized: true);

        return new AuthOperationResult<AuthResponse>(await tokens.CreateAsync(user));
    }

    public async Task<AuthUserDto?> GetCurrentUserAsync(ClaimsPrincipal principal)
    {
        var userId = users.GetUserId(principal);
        var user = userId is null ? null : await users.FindByIdAsync(userId);
        if (user is null) return null;

        var roles = await users.GetRolesAsync(user);
        return new AuthUserDto(user.Id, user.FirstName, user.LastName,
            user.Email ?? "", roles.ToArray());
    }

    private static Dictionary<string, string[]> Validate(object value)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);
        return results
            .SelectMany(result => result.MemberNames.Select(member => new { Member = member, result.ErrorMessage }))
            .GroupBy(result => string.IsNullOrEmpty(result.Member) ? "request" :
                char.ToLowerInvariant(result.Member[0]) + result.Member[1..])
            .ToDictionary(group => group.Key,
                group => group.Select(result => result.ErrorMessage ?? "Valeur invalide.").ToArray());
    }
}
