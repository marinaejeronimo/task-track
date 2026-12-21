using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace TaskTrack.Identity.Api;

internal static class ClaimsPrincipalExtensions
{
    /// <summary>Reads the user id from the token's "sub" claim, or null when it is missing or invalid.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId) ? userId : null;
}
