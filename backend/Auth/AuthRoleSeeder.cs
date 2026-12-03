using Microsoft.AspNetCore.Identity;

namespace Kineline.Api.Auth;

public static class AuthRoleSeeder
{
    public static async Task EnsureRolesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in new[] { "Client", "Etudiant", "Gestionnaire" })
        {
            if (await roles.RoleExistsAsync(name)) continue;
            var result = await roles.CreateAsync(new IdentityRole(name));
            if (!result.Succeeded)
                throw new InvalidOperationException($"Impossible d’initialiser le rôle {name}.");
        }
    }
}
