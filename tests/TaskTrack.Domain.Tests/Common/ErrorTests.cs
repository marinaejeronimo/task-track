using TaskTrack.Domain.Common;

namespace TaskTrack.Domain.Tests.Common;

public class ErrorTests
{
    [Fact]
    public void Validation_WithCodeAndMessage_ReturnsValidationError()
    {
        var error = Error.Validation("User.InvalidEmail", "Email is invalid.");

        Assert.Equal("User.InvalidEmail", error.Code);
        Assert.Equal("Email is invalid.", error.Message);
        Assert.Equal(ErrorType.Validation, error.Type);
    }

    [Fact]
    public void NotFound_WithCodeAndMessage_ReturnsNotFoundError()
    {
        var error = Error.NotFound("Task.NotFound", "Task was not found.");

        Assert.Equal("Task.NotFound", error.Code);
        Assert.Equal("Task was not found.", error.Message);
        Assert.Equal(ErrorType.NotFound, error.Type);
    }

    [Fact]
    public void Conflict_WithCodeAndMessage_ReturnsConflictError()
    {
        var error = Error.Conflict("User.DuplicateEmail", "Email is already registered.");

        Assert.Equal("User.DuplicateEmail", error.Code);
        Assert.Equal("Email is already registered.", error.Message);
        Assert.Equal(ErrorType.Conflict, error.Type);
    }

    [Fact]
    public void Unauthorized_WithCodeAndMessage_ReturnsUnauthorizedError()
    {
        var error = Error.Unauthorized("Auth.InvalidCredentials", "Invalid credentials.");

        Assert.Equal("Auth.InvalidCredentials", error.Code);
        Assert.Equal("Invalid credentials.", error.Message);
        Assert.Equal(ErrorType.Unauthorized, error.Type);
    }

    [Fact]
    public void Equals_SameCodeMessageAndType_ReturnsTrue()
    {
        var first = Error.NotFound("Task.NotFound", "Task was not found.");
        var second = Error.NotFound("Task.NotFound", "Task was not found.");

        Assert.Equal(first, second);
    }
}
