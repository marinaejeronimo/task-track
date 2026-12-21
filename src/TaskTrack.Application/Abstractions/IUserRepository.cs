using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> AddAsync(User user, CancellationToken cancellationToken);
}
