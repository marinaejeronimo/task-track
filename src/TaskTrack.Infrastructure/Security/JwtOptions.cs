using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace TaskTrack.Infrastructure.Security;

internal sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int KeyMinBytes = 32;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public int ExpirationMinutes { get; set; } = 60;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(Key));

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Issuer)
        && !string.IsNullOrWhiteSpace(Audience)
        && Encoding.UTF8.GetByteCount(Key) >= KeyMinBytes
        && ExpirationMinutes > 0;
}
