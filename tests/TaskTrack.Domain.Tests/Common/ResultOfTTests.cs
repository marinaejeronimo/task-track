using TaskTrack.Domain.Common;

namespace TaskTrack.Domain.Tests.Common;

public class ResultOfTTests
{
    [Fact]
    public void Success_WithValue_ReturnsSuccessfulResultWithValue()
    {
        var result = Result<int>.Success(42);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Failure_WithError_ReturnsFailedResultWithThatError()
    {
        var error = Error.Validation("Task.TitleRequired", "Title is required.");

        var result = Result<int>.Failure(error);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Failure_WithNullError_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Result<int>.Failure(null!));
    }

    [Fact]
    public void Value_OnFailedResult_ThrowsInvalidOperationException()
    {
        var result = Result<int>.Failure(Error.NotFound("Task.NotFound", "Task was not found."));

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
