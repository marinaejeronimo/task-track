using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TaskTrack.Tasks.Api.Tests;

/// <summary>Issues tokens like the Identity API does, with its issuer and audience written out on purpose.</summary>
public static class TestTokens
{
    public const string SigningKey = "api-test-signing-key-with-32-bytes-or-more";

    public static string Create(
        string? sub, string key = SigningKey, string issuer = "TaskTrack.Identity", int expiresInMinutes = 60)
    {
        var expires = TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(expiresInMinutes);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = "TaskTrack",
            Claims = sub is null ? [] : new Dictionary<string, object> { ["sub"] = sub },
            NotBefore = expires.AddHours(-2),
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
        });
    }
}
