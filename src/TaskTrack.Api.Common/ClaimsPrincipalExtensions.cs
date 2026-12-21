using System.Security.Claims;

namespace TaskTrack.Api.Common;

public static class ClaimsPrincipalExtensions
{
    private const string SubjectClaim = "sub";

    /// <summary>Reads the user id from the token's "sub" claim, or null when it is missing or invalid.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(SubjectClaim), out var userId) ? userId : null;
}
