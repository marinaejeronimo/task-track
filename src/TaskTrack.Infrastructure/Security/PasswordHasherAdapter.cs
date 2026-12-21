using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;

namespace TaskTrack.Infrastructure.Security;

internal sealed class PasswordHasherAdapter : IPasswordHasher
{
    // ASP.NET Core's PasswordHasher never reads the user argument.
    private static readonly User NoUser = null!;

    private readonly IPasswordHasher<User> _passwordHasher;

    public PasswordHasherAdapter(IPasswordHasher<User> passwordHasher)
    {
        _passwordHasher = passwordHasher;
        DummyHash = Hash(RandomNumberGenerator.GetHexString(32));
    }

    public string DummyHash { get; }

    public string Hash(string password) => _passwordHasher.HashPassword(NoUser, password);

    public bool Verify(string password, string passwordHash) =>
        password is not null
        && _passwordHasher.VerifyHashedPassword(NoUser, passwordHash, password) != PasswordVerificationResult.Failed;
}
