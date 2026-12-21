using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Auth;

public sealed class AuthService(IUserRepository users, IPasswordHasher passwordHasher, ITokenService tokenService)
    : IAuthService
{
    public async Task<Result<UserResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (request.Password is null || request.Password.Length < AuthErrors.PasswordMinLength)
        {
            return Result<UserResponse>.Failure(AuthErrors.PasswordTooShort);
        }

        // Login rejects blank passwords, so this account could never be used.
        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return Result<UserResponse>.Failure(AuthErrors.PasswordRequired);
        }

        var creation = User.Create(request.Email, request.Name, passwordHasher.Hash(request.Password));
        if (creation.IsFailure)
        {
            return Result<UserResponse>.Failure(creation.Error);
        }

        var user = creation.Value;
        if (await users.GetByEmailAsync(user.Email, cancellationToken) is not null)
        {
            return Result<UserResponse>.Failure(AuthErrors.EmailAlreadyRegistered);
        }

        // The unique constraint has the final word when two registrations race past the check above.
        var saved = await users.AddAsync(user, cancellationToken);
        if (saved.IsFailure)
        {
            return Result<UserResponse>.Failure(saved.Error);
        }

        return Result<UserResponse>.Success(ToResponse(user));
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // Always verify, even for an unknown email, so response time does not reveal which emails exist.
        var passwordMatches = passwordHasher.Verify(request.Password, user?.PasswordHash ?? passwordHasher.DummyHash);
        if (user is null || !passwordMatches)
        {
            return Result<AuthResponse>.Failure(AuthErrors.InvalidCredentials);
        }

        var accessToken = tokenService.CreateToken(user);

        return Result<AuthResponse>.Success(new AuthResponse(accessToken.Token, accessToken.ExpiresAt));
    }

    public async Task<Result<UserResponse>> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);

        return user is null
            ? Result<UserResponse>.Failure(AuthErrors.NotAuthenticated)
            : Result<UserResponse>.Success(ToResponse(user));
    }

    private static UserResponse ToResponse(User user) => new(user.Id, user.Email, user.Name);
}
