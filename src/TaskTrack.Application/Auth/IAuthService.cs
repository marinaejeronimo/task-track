using TaskTrack.Domain.Common;

namespace TaskTrack.Application.Auth;

public interface IAuthService
{
    Task<Result<UserResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<Result<UserResponse>> GetUserAsync(Guid userId, CancellationToken cancellationToken);
}
