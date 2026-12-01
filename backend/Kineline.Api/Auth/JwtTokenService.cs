using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Kineline.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Kineline.Api.Auth;

public sealed class JwtTokenService(IConfiguration configuration, UserManager<ApplicationUser> userManager)
{
    public async Task<AuthResponse> CreateAsync(ApplicationUser user)
    {
        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("La clé JWT n’est pas configurée.");
        var issuer = configuration["Jwt:Issuer"] ?? "Kineline.Api";
        var audience = configuration["Jwt:Audience"] ?? "Kineline.Web";
        var lifetime = configuration.GetValue<int>("Jwt:ExpiryMinutes", 20);
        var expiresAt = DateTime.UtcNow.AddMinutes(lifetime);
        var roles = await userManager.GetRolesAsync(user);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? "")
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer, audience, claims, DateTime.UtcNow, expiresAt, credentials);
        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        var primaryRole = roles.FirstOrDefault() ?? "Client";

        return new AuthResponse(accessToken, expiresAt,
            new AuthUserDto(user.Id, user.FirstName, user.LastName, user.Email ?? "", primaryRole));
    }
}
