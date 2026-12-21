using System.Text.RegularExpressions;
using TaskTrack.Domain.Common;
using TaskTrack.Domain.Errors;

namespace TaskTrack.Domain.Entities;

public sealed partial class User
{
    public const int EmailMaxLength = 254;

    public const int NameMaxLength = 100;

    private User(Guid id, string email, string name, string passwordHash)
    {
        Id = id;
        Email = email;
        Name = name;
        PasswordHash = passwordHash;
    }

    public Guid Id { get; }

    public string Email { get; }

    public string Name { get; }

    public string PasswordHash { get; }

    public static Result<User> Create(string email, string name, string passwordHash)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (normalizedEmail.Length > EmailMaxLength || !EmailPattern().IsMatch(normalizedEmail))
        {
            return Result<User>.Failure(UserErrors.InvalidEmail);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Result<User>.Failure(UserErrors.NameRequired);
        }

        if (name.Length > NameMaxLength)
        {
            return Result<User>.Failure(UserErrors.NameTooLong);
        }

        return Result<User>.Success(new User(Guid.NewGuid(), normalizedEmail, name, passwordHash));
    }

    /// <summary>Rebuilds a user already validated and stored. Use <see cref="Create"/> for new users.</summary>
    public static User Restore(Guid id, string email, string name, string passwordHash) =>
        new(id, email, name, passwordHash);

    public static string NormalizeEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    // One "@", no whitespace, and a dot inside the domain part.
    [GeneratedRegex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
