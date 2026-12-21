using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TaskTrack.Application.Auth;
using TaskTrack.Domain.Common;
using TaskTrack.Identity.Api.Controllers;

namespace TaskTrack.Identity.Api.Tests.Controllers;

public class AuthControllerTests
{
    private static readonly UserResponse Jane = new(Guid.NewGuid(), "jane@example.com", "Jane Doe");
    private static readonly RegisterRequest Registration = new("jane@example.com", "Jane Doe", "Secret@123");
    private static readonly LoginRequest Credentials = new("jane@example.com", "Secret@123");

    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly AuthController _sut;

    public AuthControllerTests()
    {
        _sut = new AuthController(_authService)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    [Fact]
    public async Task RegisterAsync_ServiceSucceeds_ReturnsCreatedWithUser()
    {
        _authService.RegisterAsync(Registration, _cancellation.Token).Returns(Result<UserResponse>.Success(Jane));

        var response = await _sut.RegisterAsync(Registration, _cancellation.Token);

        var created = Assert.IsType<CreatedResult>(response);
        Assert.Equal(Jane, created.Value);
    }

    [Fact]
    public async Task RegisterAsync_ServiceFails_ReturnsProblemWithMappedStatus()
    {
        var error = Error.Conflict("User.EmailAlreadyRegistered", "Email is already registered.");
        _authService.RegisterAsync(Registration, _cancellation.Token).Returns(Result<UserResponse>.Failure(error));

        AssertProblem(await _sut.RegisterAsync(Registration, _cancellation.Token), 409, error);
    }

    [Fact]
    public async Task LoginAsync_ServiceSucceeds_ReturnsOkWithToken()
    {
        var auth = new AuthResponse("jwt-token", DateTimeOffset.UnixEpoch);
        _authService.LoginAsync(Credentials, _cancellation.Token).Returns(Result<AuthResponse>.Success(auth));

        var response = await _sut.LoginAsync(Credentials, _cancellation.Token);

        Assert.Equal(auth, Assert.IsType<OkObjectResult>(response).Value);
    }

    [Fact]
    public async Task LoginAsync_ServiceFails_ReturnsProblemWithMappedStatus()
    {
        var error = Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");
        _authService.LoginAsync(Credentials, _cancellation.Token).Returns(Result<AuthResponse>.Failure(error));

        AssertProblem(await _sut.LoginAsync(Credentials, _cancellation.Token), 401, error);
    }

    [Fact]
    public async Task GetMeAsync_SubClaimPresent_ReturnsThatUser()
    {
        SignInWithSub(Jane.Id.ToString());
        _authService.GetUserAsync(Jane.Id, _cancellation.Token).Returns(Result<UserResponse>.Success(Jane));

        var response = await _sut.GetMeAsync(_cancellation.Token);

        Assert.Equal(Jane, Assert.IsType<OkObjectResult>(response).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task GetMeAsync_MissingOrInvalidSubClaim_ReturnsUnauthorizedWithoutCallingService(string? sub)
    {
        SignInWithSub(sub);

        var response = await _sut.GetMeAsync(_cancellation.Token);

        Assert.Equal(401, Assert.IsType<ObjectResult>(response).StatusCode);
        await _authService.DidNotReceive().GetUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private static void AssertProblem(IActionResult response, int expectedStatus, Error expectedError)
    {
        var result = Assert.IsType<ObjectResult>(response);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(expectedStatus, result.StatusCode);
        Assert.Equal(expectedStatus, problem.Status);
        Assert.Equal(expectedError.Message, problem.Detail);
        Assert.Equal(expectedError.Code, problem.Extensions["code"]);
    }

    private void SignInWithSub(string? sub)
    {
        Claim[] claims = sub is null ? [] : [new Claim("sub", sub)];
        _sut.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }
}
