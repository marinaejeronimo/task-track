using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;

namespace TaskTrack.Infrastructure.Tests.Persistence;

[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class UserRepositoryTests(SqlServerFixture fixture)
{
    private readonly UserRepository _sut = fixture.CreateRepository();

    [Fact]
    public async Task AddAsync_NewUser_CanBeReadBackById()
    {
        var user = CreateUser();

        var result = await _sut.AddAsync(user, CancellationToken.None);

        Assert.True(result.IsSuccess);
        AssertSameUser(user, await _sut.GetByIdAsync(user.Id, CancellationToken.None));
    }

    [Fact]
    public async Task AddAsync_ValuesWithSqlAndUnicode_AreStoredUnchanged()
    {
        var user = User.Restore(Guid.NewGuid(), UniqueEmail(), "José'); DROP TABLE dbo.Users;-- 日本", "hash");

        await _sut.AddAsync(user, CancellationToken.None);

        AssertSameUser(user, await _sut.GetByIdAsync(user.Id, CancellationToken.None));
    }

    [Fact]
    public async Task GetByEmailAsync_DifferentCase_ReturnsUser()
    {
        var user = CreateUser();
        await _sut.AddAsync(user, CancellationToken.None);

        var found = await _sut.GetByEmailAsync(user.Email.ToUpperInvariant(), CancellationToken.None);

        AssertSameUser(user, found);
    }

    [Fact]
    public async Task GetByEmailAsync_UnknownEmail_ReturnsNull()
    {
        Assert.Null(await _sut.GetByEmailAsync(UniqueEmail(), CancellationToken.None));
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.Null(await _sut.GetByIdAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddAsync_DuplicateEmail_ReturnsConflictAndKeepsFirstUser(bool upperCase)
    {
        var first = CreateUser();
        await _sut.AddAsync(first, CancellationToken.None);
        var email = upperCase ? first.Email.ToUpperInvariant() : first.Email;
        var second = User.Restore(Guid.NewGuid(), email, "Someone Else", "other-hash");

        var result = await _sut.AddAsync(second, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("User.EmailAlreadyRegistered", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        AssertSameUser(first, await _sut.GetByEmailAsync(first.Email, CancellationToken.None));
        Assert.Null(await _sut.GetByIdAsync(second.Id, CancellationToken.None));
    }

    private static string UniqueEmail() => $"{Guid.NewGuid():N}@example.com";

    private static User CreateUser() => User.Create(UniqueEmail(), "Jane Doe", "stored-hash").Value;

    private static void AssertSameUser(User expected, User? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Email, actual.Email);
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.PasswordHash, actual.PasswordHash);
    }
}
