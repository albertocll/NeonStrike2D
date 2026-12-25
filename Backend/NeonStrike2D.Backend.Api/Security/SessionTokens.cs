using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using NeonStrike2D.Backend.Api.Data;
using NeonStrike2D.Backend.Api.Models;

namespace NeonStrike2D.Backend.Api.Security;

// Token de sesión (JWT de 30 días) y su invalidación antes de que caduque (issue #326).
public static class SessionTokens
{
    // Versión de sesión del usuario al emitir el token. Los tokens anteriores a #326 no la llevan y cuentan como 0.
    public const string VersionClaim = "sv";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public static string Create(User user, IConfiguration config)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(VersionClaim, user.SessionVersion.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow + Lifetime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // Usuario del token si la cuenta sigue existiendo y el token es de su versión de sesión actual; si no, null.
    public static async Task<string?> CurrentUsernameAsync(ClaimsPrincipal principal, AppDbContext db)
    {
        if (!int.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return null;

        var version = 0;
        var claim = principal.FindFirst(VersionClaim)?.Value;
        if (claim != null && !int.TryParse(claim, out version)) return null;

        return await db.Users
            .Where(u => u.Id == userId && u.SessionVersion == version)
            .Select(u => u.Username)
            .FirstOrDefaultAsync();
    }
}
