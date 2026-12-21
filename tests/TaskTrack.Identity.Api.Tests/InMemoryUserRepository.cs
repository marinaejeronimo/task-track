using System.Collections.Concurrent;
using TaskTrack.Application.Abstractions;
using TaskTrack.Application.Auth;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Identity.Api.Tests;

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly ConcurrentDictionary<string, User> _usersByEmail = new(StringComparer.OrdinalIgnoreCase);

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(_usersByEmail.GetValueOrDefault(email));

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_usersByEmail.Values.SingleOrDefault(user => user.Id == id));

    public Task<Result> AddAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(_usersByEmail.TryAdd(user.Email, user)
            ? Result.Success()
            : Result.Failure(AuthErrors.EmailAlreadyRegistered));

    public void Clear() => _usersByEmail.Clear();
}
