using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Kineline.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Kineline.Api.Auth;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/register", async (RegisterRequest request, UserManager<ApplicationUser> users,
            JwtTokenService tokens) =>
        {
            var errors = Validate(request);
            if (request.Password != request.ConfirmPassword)
                errors["confirmPassword"] = ["La confirmation du mot de passe ne correspond pas."];
            if (request.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow))
                errors["birthDate"] = ["La date de naissance ne peut pas être dans le futur."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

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
                    return Results.Conflict(new { message = "Un compte existe déjà pour cette adresse e-mail." });
                return Results.ValidationProblem(result.Errors
                    .GroupBy(error => string.IsNullOrWhiteSpace(error.Code) ? "account" : error.Code)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray()));
            }

            await users.AddToRoleAsync(user, "Client");
            return Results.Created("/api/auth/me", await tokens.CreateAsync(user));
        });

        auth.MapPost("/login", async (LoginRequest request, SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> users, JwtTokenService tokens) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var user = await users.FindByEmailAsync(request.Email.Trim());
            if (user is null) return Results.Unauthorized();
            var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
            if (!result.Succeeded) return Results.Unauthorized();
            return Results.Ok(await tokens.CreateAsync(user));
        });

        auth.MapGet("/me", async (ClaimsPrincipal principal, UserManager<ApplicationUser> users) =>
        {
            var userId = users.GetUserId(principal);
            var user = userId is null ? null : await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var roles = await users.GetRolesAsync(user);
            return Results.Ok(new AuthUserDto(user.Id, user.FirstName, user.LastName,
                user.Email ?? "", roles.FirstOrDefault() ?? "Client"));
        }).RequireAuthorization();
    }

    public static async Task EnsureRolesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in new[] { "Client", "Gestionnaire" })
        {
            if (await roles.RoleExistsAsync(name)) continue;
            var result = await roles.CreateAsync(new IdentityRole(name));
            if (!result.Succeeded) throw new InvalidOperationException($"Impossible d’initialiser le rôle {name}.");
        }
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
