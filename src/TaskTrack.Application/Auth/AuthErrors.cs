using TaskTrack.Domain.Common;

namespace TaskTrack.Application.Auth;

public static class AuthErrors
{
    public const int PasswordMinLength = 8;

    public static readonly Error PasswordTooShort =
        Error.Validation("User.PasswordTooShort", $"Password must be at least {PasswordMinLength} characters.");

    public static readonly Error PasswordRequired =
        Error.Validation("User.PasswordRequired", "Password is required.");

    public static readonly Error EmailAlreadyRegistered =
        Error.Conflict("User.EmailAlreadyRegistered", "Email is already registered.");

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");

    public static readonly Error NotAuthenticated =
        Error.Unauthorized("Auth.NotAuthenticated", "Authentication is required.");
}
