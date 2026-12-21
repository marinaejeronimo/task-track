using System.Security.Claims;

namespace TaskTrack.Api.Common.Tests;

public class ClaimsPrincipalExtensionsTests
{
    private static readonly Guid UserId = Guid.Parse("6f1c0a52-3d0e-4a55-9a53-0b8f6f1f3c11");

    [Fact]
    public void GetRequiredUserId_ValidSubClaim_ReturnsUserId()
    {
        Assert.Equal(UserId, CreatePrincipal(UserId.ToString()).GetRequiredUserId());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public void GetRequiredUserId_MissingOrInvalidSubClaim_ThrowsInvalidOperationException(string? sub)
    {
        Assert.Throws<InvalidOperationException>(() => CreatePrincipal(sub).GetRequiredUserId());
    }

    private static ClaimsPrincipal CreatePrincipal(string? sub) =>
        new(new ClaimsIdentity(sub is null ? [] : [new Claim("sub", sub)], "Test"));
}
