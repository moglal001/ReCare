using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.Services;

/// <summary>Issues JWT bearer tokens for the API (replaces the old cookie auth).
/// Claims: sub = user Id, unique_name = FullName, email, one role claim per role.
/// Tokens expire after the configured Jwt:ExpiryMinutes (default 720 = 12h).</summary>
public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) GenerateToken(User user, IEnumerable<string> roles);
}

public class JwtTokenService : IJwtTokenService
{
    private const string DevKey = "dev-only-change-me-in-production-UsedMedicalDevices-2026!!";
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration) => _configuration = configuration;

    public (string Token, DateTime ExpiresAt) GenerateToken(User user, IEnumerable<string> roles)
    {
        var key = _configuration["Jwt:Key"] ?? DevKey;
        if (key.Length < 32)
            throw new InvalidOperationException("Jwt:Key must be at least 32 characters long.");
        var issuer = _configuration["Jwt:Issuer"] ?? "UsedMedicalDevicesMarketplace";
        var audience = _configuration["Jwt:Audience"] ?? "UsedMedicalDevicesMarketplace";
        var expiryMinutes = _configuration.GetValue<int?>("Jwt:ExpiryMinutes") ?? 720;

        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.FullName),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email)
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
