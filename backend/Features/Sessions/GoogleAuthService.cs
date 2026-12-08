using System.ComponentModel.DataAnnotations;
using Kineline.Api.Auth;
using Kineline.Api.Data;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public sealed class GoogleAuthService(
    IConfiguration configuration,
    UserManager<ApplicationUser> users,
    ApplicationDbContext database,
    JwtTokenService tokens) : IGoogleAuthService
{
    private const string Provider = "Google";

    public string? ClientId => configuration["Google:ClientId"];

    public async Task<GoogleAuthOperationResult> AuthenticateAsync(
        GoogleAuthRequest request,
        CancellationToken cancellationToken)
    {
        var clientId = ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
            return new GoogleAuthOperationResult(IsNotConfigured: true);

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(
                request.IdToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
        }
        catch (InvalidJwtException)
        {
            return new GoogleAuthOperationResult(IsUnauthorized: true);
        }

        if (string.IsNullOrWhiteSpace(payload.Subject) ||
            string.IsNullOrWhiteSpace(payload.Email) ||
            !payload.EmailVerified)
        {
            return new GoogleAuthOperationResult(IsUnauthorized: true);
        }

        var linkedUser = await users.FindByLoginAsync(Provider, payload.Subject);
        if (linkedUser is not null)
            return Authenticated(await tokens.CreateAsync(linkedUser));

        var email = payload.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
            return new GoogleAuthOperationResult(IsConflict: true);

        var firstName = FirstNonEmpty(request.FirstName, payload.GivenName);
        var lastName = FirstNonEmpty(request.LastName, payload.FamilyName);
        var address = request.Address?.Trim();
        var errors = ValidateProfile(firstName, lastName, request.BirthDate, address);
        if (errors.Count > 0)
            return new GoogleAuthOperationResult(ValidationErrors: errors);

        if (firstName is null || lastName is null || request.BirthDate is null || address is null)
        {
            return new GoogleAuthOperationResult(new GoogleAuthResponse(
                RequiresProfileCompletion: true,
                Profile: new GoogleProfileCompletionDto(email, firstName, lastName)));
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            BirthDate = request.BirthDate.Value,
            Address = address
        };

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var createResult = await users.CreateAsync(user);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (createResult.Errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail"))
                return new GoogleAuthOperationResult(IsConflict: true);

            return new GoogleAuthOperationResult(ValidationErrors: IdentityErrors(createResult.Errors));
        }

        var roleResult = await users.AddToRoleAsync(user, nameof(AppRole.Client));
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GoogleAuthOperationResult(ValidationErrors: IdentityErrors(roleResult.Errors));
        }

        var loginResult = await users.AddLoginAsync(user,
            new UserLoginInfo(Provider, payload.Subject, "Google"));
        if (!loginResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new GoogleAuthOperationResult(ValidationErrors: IdentityErrors(loginResult.Errors));
        }

        await transaction.CommitAsync(cancellationToken);
        return Authenticated(await tokens.CreateAsync(user));
    }

    private static GoogleAuthOperationResult Authenticated(AuthResponse response) =>
        new(new GoogleAuthResponse(RequiresProfileCompletion: false, Authentication: response));

    private static string? FirstNonEmpty(string? supplied, string? googleClaim)
    {
        var value = string.IsNullOrWhiteSpace(supplied) ? googleClaim : supplied;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static Dictionary<string, string[]> ValidateProfile(
        string? firstName,
        string? lastName,
        DateOnly? birthDate,
        string? address)
    {
        var errors = new Dictionary<string, string[]>();
        if (firstName is { Length: > 100 })
            errors["firstName"] = ["Le prénom ne peut pas dépasser 100 caractères."];
        if (lastName is { Length: > 100 })
            errors["lastName"] = ["Le nom ne peut pas dépasser 100 caractères."];
        if (address is not null && address.Length is < 5 or > 300)
            errors["address"] = ["L’adresse doit contenir entre 5 et 300 caractères."];
        if (birthDate > DateOnly.FromDateTime(DateTime.UtcNow))
            errors["birthDate"] = ["La date de naissance ne peut pas être dans le futur."];
        return errors;
    }

    private static Dictionary<string, string[]> IdentityErrors(IEnumerable<IdentityError> identityErrors) =>
        identityErrors
            .GroupBy(error => string.IsNullOrWhiteSpace(error.Code) ? "account" : error.Code)
            .ToDictionary(group => group.Key,
                group => group.Select(error => error.Description).ToArray());
}
