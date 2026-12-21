using TaskTrack.Domain.Common;
using TaskTrack.Identity.Api.Errors;

namespace TaskTrack.Identity.Api.Tests.Errors;

public class ErrorMapperTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    public void ToProblemDetails_KnownErrorType_ReturnsMatchingStatus(ErrorType type, int expectedStatus)
    {
        var problem = new Error("Some.Code", "Some message.", type).ToProblemDetails();

        Assert.Equal(expectedStatus, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
    }

    [Fact]
    public void ToProblemDetails_AnyError_ExposesMessageAndCode()
    {
        var problem = Error.Conflict("User.EmailAlreadyRegistered", "Email is already registered.").ToProblemDetails();

        Assert.Equal("Email is already registered.", problem.Detail);
        Assert.Equal("User.EmailAlreadyRegistered", problem.Extensions["code"]);
    }

    [Fact]
    public void ToProblemDetails_EveryDeclaredErrorType_IsMapped()
    {
        Assert.All(
            Enum.GetValues<ErrorType>(),
            type => Assert.InRange(new Error("Code", "Message", type).ToProblemDetails().Status!.Value, 400, 499));
    }

    [Fact]
    public void ToProblemDetails_UnknownErrorType_ReturnsInternalServerError()
    {
        var problem = new Error("Code", "Message", (ErrorType)999).ToProblemDetails();

        Assert.Equal(500, problem.Status);
    }
}
