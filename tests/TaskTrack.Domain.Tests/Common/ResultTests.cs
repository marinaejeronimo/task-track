using TaskTrack.Domain.Common;

namespace TaskTrack.Domain.Tests.Common;

public class ResultTests
{
    [Fact]
    public void Success_WhenCalled_ReturnsSuccessfulResultWithoutError()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_WithError_ReturnsFailedResultWithThatError()
    {
        var error = Error.NotFound("Task.NotFound", "Task was not found.");

        var result = Result.Failure(error);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Failure_WithNullError_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Failure(null!));
    }
}
