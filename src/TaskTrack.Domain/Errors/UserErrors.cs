using TaskTrack.Domain.Common;

namespace TaskTrack.Domain.Errors;

public static class UserErrors
{
    public static readonly Error InvalidEmail =
        Error.Validation("User.InvalidEmail", "Email is not a valid email address.");

    public static readonly Error NameRequired =
        Error.Validation("User.NameRequired", "Name is required.");

    public static readonly Error NameTooLong =
        Error.Validation("User.NameTooLong", $"Name must be at most {Entities.User.NameMaxLength} characters.");
}
