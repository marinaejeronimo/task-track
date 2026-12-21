using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Domain.Tests.Entities;

public class UserTests
{
    private const string ValidEmail = "jane@example.com";
    private const string ValidName = "Jane Doe";
    private const string ValidPasswordHash = "hashed-password";

    [Fact]
    public void Create_ValidInput_ReturnsSuccessWithUser()
    {
        var result = User.Create(ValidEmail, ValidName, ValidPasswordHash);

        Assert.True(result.IsSuccess);
        var user = result.Value;
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal(ValidEmail, user.Email);
        Assert.Equal(ValidName, user.Name);
        Assert.Equal(ValidPasswordHash, user.PasswordHash);
    }

    [Fact]
    public void Create_TwoValidUsers_AssignsDifferentIds()
    {
        var first = User.Create(ValidEmail, ValidName, ValidPasswordHash).Value;
        var second = User.Create("john@example.com", "John Doe", ValidPasswordHash).Value;

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Create_EmailWithSpacesAndUpperCase_StoresTrimmedLowerCaseEmail()
    {
        var result = User.Create("  Jane.Doe@Example.COM  ", ValidName, ValidPasswordHash);

        Assert.True(result.IsSuccess);
        Assert.Equal("jane.doe@example.com", result.Value.Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("jane@")]
    [InlineData("@example.com")]
    [InlineData("jane@example")]
    [InlineData("jane doe@example.com")]
    [InlineData("jane@@example.com")]
    public void Create_InvalidEmail_ReturnsValidationError(string? email)
    {
        var result = User.Create(email!, ValidName, ValidPasswordHash);

        Assert.True(result.IsFailure);
        Assert.Equal("User.InvalidEmail", result.Error?.Code);
        Assert.Equal(ErrorType.Validation, result.Error?.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyName_ReturnsValidationError(string? name)
    {
        var result = User.Create(ValidEmail, name!, ValidPasswordHash);

        Assert.True(result.IsFailure);
        Assert.Equal("User.NameRequired", result.Error?.Code);
        Assert.Equal(ErrorType.Validation, result.Error?.Type);
    }

    [Fact]
    public void Create_NameWithExactly100Characters_ReturnsSuccess()
    {
        var name = new string('a', 100);

        var result = User.Create(ValidEmail, name, ValidPasswordHash);

        Assert.True(result.IsSuccess);
        Assert.Equal(name, result.Value.Name);
    }

    [Fact]
    public void Create_NameOver100Characters_ReturnsValidationError()
    {
        var result = User.Create(ValidEmail, new string('a', 101), ValidPasswordHash);

        Assert.True(result.IsFailure);
        Assert.Equal("User.NameTooLong", result.Error?.Code);
        Assert.Equal(ErrorType.Validation, result.Error?.Type);
    }

    [Fact]
    public void Create_EmailWithExactly254Characters_ReturnsSuccess()
    {
        var email = new string('a', 242) + "@example.com";

        var result = User.Create(email, ValidName, ValidPasswordHash);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_EmailOver254Characters_ReturnsValidationError()
    {
        var email = new string('a', 243) + "@example.com";

        var result = User.Create(email, ValidName, ValidPasswordHash);

        Assert.True(result.IsFailure);
        Assert.Equal("User.InvalidEmail", result.Error.Code);
    }

    [Fact]
    public void Restore_StoredValues_ReturnsUserWithSameValues()
    {
        var id = Guid.NewGuid();

        var user = User.Restore(id, ValidEmail, ValidName, ValidPasswordHash);

        Assert.Equal(id, user.Id);
        Assert.Equal(ValidEmail, user.Email);
        Assert.Equal(ValidName, user.Name);
        Assert.Equal(ValidPasswordHash, user.PasswordHash);
    }
}
