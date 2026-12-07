using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace UsedMedicalDevicesMarketplace.Services;

/// <summary>Helpers to read the signed-in user's id from their JWT bearer claims.</summary>
public static class UserExtensions
{
    /// <summary>Returns the current user's id (the JWT "sub" claim, mapped by
    /// JwtBearer to ClaimTypes.NameIdentifier). Throws if absent/invalid.</summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (value is null || !int.TryParse(value, out var id))
            throw new UnauthorizedAccessException("Signed-in user id claim is missing.");
        return id;
    }

    /// <summary>Returns the current user's id, or null when not signed in.</summary>
    public static int? GetUserIdOrNull(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return value is not null && int.TryParse(value, out var id) ? id : null;
    }
}
