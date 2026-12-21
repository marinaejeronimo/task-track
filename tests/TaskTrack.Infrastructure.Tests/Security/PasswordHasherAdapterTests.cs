using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Security;

namespace TaskTrack.Infrastructure.Tests.Security;

public class PasswordHasherAdapterTests
{
    private const string Password = "Secret@123";

    private readonly PasswordHasherAdapter _sut = new(new PasswordHasher<User>());

    [Fact]
    public void Hash_Password_DoesNotReturnPlainPassword()
    {
        Assert.DoesNotContain(Password, _sut.Hash(Password));
    }

    [Fact]
    public void Hash_SamePasswordTwice_ReturnsDifferentHashes()
    {
        Assert.NotEqual(_sut.Hash(Password), _sut.Hash(Password));
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        Assert.True(_sut.Verify(Password, _sut.Hash(Password)));
    }

    [Theory]
    [InlineData("secret@123")]
    [InlineData("")]
    [InlineData(null)]
    public void Verify_WrongPassword_ReturnsFalse(string? password)
    {
        Assert.False(_sut.Verify(password!, _sut.Hash(Password)));
    }

    [Fact]
    public void Verify_CorrectPasswordWithOutdatedHashFormat_ReturnsTrue()
    {
        var oldHasher = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2,
        }));

        Assert.True(_sut.Verify(Password, new PasswordHasherAdapter(oldHasher).Hash(Password)));
    }

    [Fact]
    public void DummyHash_ComparedWithRealHash_UsesSameAlgorithmAndCost()
    {
        // Identity V3 format: marker (1 byte), PRF (4), iteration count (4), salt size (4).
        const int headerLength = 13;
        var dummy = Convert.FromBase64String(_sut.DummyHash);
        var real = Convert.FromBase64String(_sut.Hash(Password));

        Assert.Equal(real[..headerLength], dummy[..headerLength]);
        Assert.Equal(real.Length, dummy.Length);
    }
}
