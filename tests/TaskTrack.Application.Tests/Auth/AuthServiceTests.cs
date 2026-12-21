using NSubstitute;
using TaskTrack.Application.Abstractions;
using TaskTrack.Application.Auth;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Tests.Auth;

public class AuthServiceTests
{
    private const string Email = "jane@example.com";
    private const string Name = "Jane Doe";
    private const string Password = "Secret@123";
    private const string PasswordHash = "hashed-password";

    private static readonly DateTimeOffset ExpiresAt = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _users.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);
        _users.AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _passwordHasher.Hash(Arg.Any<string>()).Returns(PasswordHash);
        _sut = new AuthService(_users, _passwordHasher, _tokenService);
    }

    [Fact]
    public async Task RegisterAsync_NewEmail_ReturnsUser()
    {
        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, Password), _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(Email, result.Value.Email);
        Assert.Equal(Name, result.Value.Name);
    }

    [Fact]
    public async Task RegisterAsync_NewEmail_SavesUserWithHashedPassword()
    {
        _passwordHasher.Hash(Password).Returns("hash-of-secret");

        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, Password), _cancellation.Token);

        await _users.Received(1).AddAsync(
            Arg.Is<User>(user =>
                user.Id == result.Value.Id
                && user.Email == Email
                && user.Name == Name
                && user.PasswordHash == "hash-of-secret"),
            _cancellation.Token);
    }

    [Fact]
    public async Task RegisterAsync_RepositoryReportsConflict_ReturnsConflict()
    {
        var conflict = Error.Conflict("User.EmailAlreadyRegistered", "Email is already registered.");
        _users.AddAsync(Arg.Any<User>(), _cancellation.Token).Returns(Result.Failure(conflict));

        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, Password), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal(conflict, result.Error);
    }

    [Theory]
    [InlineData("jane@example.com")]
    [InlineData("  Jane@Example.COM  ")]
    public async Task RegisterAsync_DuplicateEmail_ReturnsConflictAndDoesNotSave(string email)
    {
        _users.GetByEmailAsync(Email, _cancellation.Token).Returns(CreateUser());

        var result = await _sut.RegisterAsync(new RegisterRequest(email, Name, Password), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal("User.EmailAlreadyRegistered", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234567")]
    public async Task RegisterAsync_PasswordShorterThan8Characters_ReturnsValidationErrorAndDoesNotSave(string? password)
    {
        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, password!), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal("User.PasswordTooShort", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await AssertNothingSavedAsync();
    }

    // Login rejects blank passwords, so this account could never be used.
    [Fact]
    public async Task RegisterAsync_PasswordOfOnlySpaces_ReturnsValidationErrorAndDoesNotSave()
    {
        var password = new string(' ', 8);

        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, password), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal("User.PasswordRequired", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task RegisterAsync_PasswordWithExactly8Characters_ReturnsSuccess()
    {
        var result = await _sut.RegisterAsync(new RegisterRequest(Email, Name, "12345678"), _cancellation.Token);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("not-an-email", Name, "User.InvalidEmail")]
    [InlineData(Email, "", "User.NameRequired")]
    public async Task RegisterAsync_InvalidUserData_ReturnsDomainErrorAndDoesNotSave(
        string email, string name, string expectedCode)
    {
        var result = await _sut.RegisterAsync(new RegisterRequest(email, name, Password), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData("jane@example.com")]
    [InlineData("  Jane@Example.COM  ")]
    public async Task LoginAsync_CorrectCredentials_ReturnsTokenAndExpiry(string email)
    {
        var user = CreateUser();
        _users.GetByEmailAsync(Email, _cancellation.Token).Returns(user);
        _passwordHasher.Verify(Password, PasswordHash).Returns(true);
        _tokenService.CreateToken(user).Returns(new AccessToken("jwt-token", ExpiresAt));

        var result = await _sut.LoginAsync(new LoginRequest(email, Password), _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("jwt-token", result.Value.Token);
        Assert.Equal(ExpiresAt, result.Value.ExpiresAt);
    }

    [Fact]
    public async Task LoginAsync_UnknownEmail_ReturnsUnauthorized()
    {
        var result = await _sut.LoginAsync(new LoginRequest("unknown@example.com", Password), _cancellation.Token);

        AssertInvalidCredentials(result);
    }

    [Fact]
    public async Task LoginAsync_UnknownEmail_VerifiesDummyHashAndStillReturnsUnauthorized()
    {
        _passwordHasher.DummyHash.Returns("dummy-hash");
        _passwordHasher.Verify(Password, "dummy-hash").Returns(true);

        var result = await _sut.LoginAsync(new LoginRequest("unknown@example.com", Password), _cancellation.Token);

        AssertInvalidCredentials(result);
        _passwordHasher.Received(1).Verify(Password, "dummy-hash");
    }

    [Fact]
    public async Task LoginAsync_WrongPassword_ReturnsUnauthorized()
    {
        _users.GetByEmailAsync(Email, _cancellation.Token).Returns(CreateUser());
        _passwordHasher.Verify("wrong-password", PasswordHash).Returns(false);

        var result = await _sut.LoginAsync(new LoginRequest(Email, "wrong-password"), _cancellation.Token);

        AssertInvalidCredentials(result);
    }

    [Fact]
    public async Task LoginAsync_UnknownEmailAndWrongPassword_ReturnSameError()
    {
        _users.GetByEmailAsync(Email, _cancellation.Token).Returns(CreateUser());
        _passwordHasher.Verify("wrong-password", PasswordHash).Returns(false);

        var unknownEmail = await _sut.LoginAsync(
            new LoginRequest("unknown@example.com", Password), _cancellation.Token);
        var wrongPassword = await _sut.LoginAsync(
            new LoginRequest(Email, "wrong-password"), _cancellation.Token);

        Assert.NotNull(unknownEmail.Error);
        Assert.Equal(unknownEmail.Error, wrongPassword.Error);
    }

    [Fact]
    public async Task GetUserAsync_ExistingUser_ReturnsUser()
    {
        var user = CreateUser();
        _users.GetByIdAsync(user.Id, _cancellation.Token).Returns(user);

        var result = await _sut.GetUserAsync(user.Id, _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new UserResponse(user.Id, Email, Name), result.Value);
    }

    [Fact]
    public async Task GetUserAsync_UserNoLongerExists_ReturnsUnauthorized()
    {
        _users.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await _sut.GetUserAsync(Guid.NewGuid(), _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.NotAuthenticated", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    private static User CreateUser() => User.Create(Email, Name, PasswordHash).Value;

    private void AssertInvalidCredentials(Result<AuthResponse> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCredentials", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        _tokenService.DidNotReceive().CreateToken(Arg.Any<User>());
    }

    private Task AssertNothingSavedAsync() =>
        _users.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
}
