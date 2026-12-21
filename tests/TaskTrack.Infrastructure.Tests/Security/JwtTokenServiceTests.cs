using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Security;

namespace TaskTrack.Infrastructure.Tests.Security;

public class JwtTokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly User User = User.Create("jane@example.com", "Jane Doe", "hash").Value;

    [Fact]
    public void CreateToken_ValidUser_ContainsSubEmailAndNameClaims()
    {
        var token = Read(CreateSut().CreateToken(User).Token);

        Assert.Equal(User.Id.ToString(), token.GetClaim("sub").Value);
        Assert.Equal("jane@example.com", token.GetClaim("email").Value);
        Assert.Equal("Jane Doe", token.GetClaim("name").Value);
    }

    [Fact]
    public void CreateToken_ValidUser_DoesNotContainPasswordHash()
    {
        var token = Read(CreateSut().CreateToken(User).Token);

        Assert.DoesNotContain(token.Claims, claim => claim.Value == User.PasswordHash);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void CreateToken_ConfiguredExpiration_ExpiresAfterThatManyMinutes(int minutes)
    {
        var accessToken = CreateSut(minutes).CreateToken(User);

        Assert.Equal(Now.AddMinutes(minutes), accessToken.ExpiresAt);
        Assert.Equal(Now.AddMinutes(minutes).UtcDateTime, Read(accessToken.Token).ValidTo);
    }

    [Fact]
    public void CreateToken_ConfiguredIssuerAndAudience_AreInTheToken()
    {
        var token = Read(CreateSut().CreateToken(User).Token);

        Assert.Equal("test-issuer", token.Issuer);
        Assert.Equal("test-audience", Assert.Single(token.Audiences));
    }

    private static JsonWebToken Read(string token) => new(token);

    private static JwtTokenService CreateSut(int expirationMinutes = 60) =>
        new(
            Options.Create(new JwtOptions
            {
                Issuer = "test-issuer",
                Audience = "test-audience",
                Key = "unit-test-signing-key-with-32-bytes-or-more",
                ExpirationMinutes = expirationMinutes,
            }),
            new FakeTimeProvider(Now));
}
