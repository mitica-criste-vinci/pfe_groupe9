using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Kineline.Api.Auth;
using Kineline.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Billing;

/// <summary>Création d’un compte client à l’accueil (ex. senior qui n’est pas passé par le site).</summary>
public sealed class DeskCreateClientRequest
{
    [Required, StringLength(100, MinimumLength = 1)] public string FirstName { get; init; } = "";
    [Required, StringLength(100, MinimumLength = 1)] public string LastName { get; init; } = "";
    [Required] public DateOnly? BirthDate { get; init; }
    [Required, StringLength(300, MinimumLength = 5)] public string Address { get; init; } = "";
    /// <summary>Obligatoire : tous les comptes sont identiques, qu’ils soient créés en ligne ou à l’accueil.</summary>
    [Required, EmailAddress, StringLength(256)] public string Email { get; init; } = "";
    [Phone, StringLength(30)] public string? Phone { get; init; }
}

/// <param name="TemporaryPassword">Donné une seule fois, à remettre au client.</param>
public sealed record DeskClientCreatedDto(DeskClientDto Client, string Login, string TemporaryPassword);

public interface IDeskAccountService
{
    Task<BillingResult<DeskClientCreatedDto>> CreateClient(DeskCreateClientRequest request, CancellationToken ct);
}

public sealed class DeskAccountService(ApplicationDbContext db, UserManager<ApplicationUser> users) : IDeskAccountService
{
    public async Task<BillingResult<DeskClientCreatedDto>> CreateClient(DeskCreateClientRequest request, CancellationToken ct)
    {
        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var birthDate = request.BirthDate!.Value;
        if (birthDate > DateOnly.FromDateTime(DateTime.UtcNow))
            return BillingResult<DeskClientCreatedDto>.Fail(BillingErrorCode.Invalid, "La date de naissance ne peut pas être dans le futur.");

        // Évite les doublons : même nom, même prénom, même date de naissance.
        var duplicate = await db.Users.AnyAsync(user => user.BirthDate == birthDate
            && user.FirstName.ToLower() == firstName.ToLower()
            && user.LastName.ToLower() == lastName.ToLower(), ct);
        if (duplicate)
            return BillingResult<DeskClientCreatedDto>.Fail(BillingErrorCode.Conflict,
                $"{firstName} {lastName}, né(e) le {birthDate:dd'/'MM'/'yyyy}, a déjà un compte. Recherchez-le plutôt par son nom.");

        // Même forme de compte qu’une inscription en ligne : l’e-mail sert d’identifiant.
        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            BirthDate = birthDate,
            Address = request.Address.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim()
        };

        var password = TemporaryPassword();
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail"))
                return BillingResult<DeskClientCreatedDto>.Fail(BillingErrorCode.Conflict,
                    "Cette adresse e-mail est déjà utilisée : le client a sans doute déjà un compte. Recherchez-le par son e-mail.");
            return BillingResult<DeskClientCreatedDto>.Fail(BillingErrorCode.Invalid,
                string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await users.AddToRoleAsync(user, nameof(AppRole.Client));
        var client = new DeskClientDto(user.Id, user.FirstName, user.LastName, email, []);
        return BillingResult<DeskClientCreatedDto>.Ok(new DeskClientCreatedDto(client, email, password));
    }

    /// <summary>12 caractères lisibles (sans 0/O, 1/l/I) respectant la politique : majuscule, minuscule, chiffre.</summary>
    private static string TemporaryPassword()
    {
        const string upper = "ABCDEFGHJKMNPQRSTUVWXYZ", lower = "abcdefghjkmnpqrstuvwxyz", digits = "23456789";
        const string all = upper + lower + digits;
        var chars = new char[12];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 3; i < chars.Length; i++) chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }
}

