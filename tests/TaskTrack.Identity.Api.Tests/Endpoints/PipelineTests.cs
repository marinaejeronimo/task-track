using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaskTrack.Application.Auth;
using TaskTrack.Tests.Shared;

namespace TaskTrack.Identity.Api.Tests.Endpoints;

public sealed class PipelineTests : IDisposable
{
    private readonly IdentityApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_Anonymous_Returns200()
    {
        var response = await _factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Startup_Always_RunsDatabaseInitializerOnce()
    {
        _factory.CreateClient();

        await _factory.DatabaseInitializer.Received(1).InitializeAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task AnyEndpoint_UnhandledException_Returns500ProblemWithoutInternalDetails(string environment)
    {
        var authService = Substitute.For<IAuthService>();
        authService.LoginAsync(Arg.Any<LoginRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("secret internal detail"));
        using var factory = _factory.WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(authService))));

        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/auth/login", new LoginRequest("jane@example.com", "Secret@123"));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("secret internal detail", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(400)]
    [InlineData(413)]
    public async Task AnyEndpoint_BadHttpRequestException_ReturnsItsStatusAndDoesNotLogError(int status)
    {
        using var logs = new RecordingLoggerProvider();
        using var factory = CreateFactoryThatThrows(
            new BadHttpRequestException("secret internal detail", status), logs);

        var response = await LoginAsync(factory);

        await ProblemAssert.IsProblemAsync(response, (HttpStatusCode)status);
        Assert.DoesNotContain("secret internal detail", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(logs.Levels, level => level >= LogLevel.Error);
    }

    [Fact]
    public async Task AnyEndpoint_UnhandledException_IsLoggedAsError()
    {
        using var logs = new RecordingLoggerProvider();
        using var factory = CreateFactoryThatThrows(new InvalidOperationException("unexpected"), logs);

        await LoginAsync(factory);

        Assert.Contains(LogLevel.Error, logs.Levels);
    }

    [Fact]
    public async Task Startup_MissingJwtKey_FailsWithoutTouchingTheDatabase()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("Jwt:Key", string.Empty));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        await _factory.DatabaseInitializer.DidNotReceive().InitializeAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("http://evil.example", false)]
    public async Task Preflight_FromOrigin_IsAllowedOnlyForTheFrontend(string origin, bool allowed)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/me");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(origins!));
        }
    }

    [Theory]
    [InlineData("Development", "/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("Development", "/scalar", HttpStatusCode.OK)]
    [InlineData("Production", "/openapi/v1.json", HttpStatusCode.NotFound)]
    [InlineData("Production", "/scalar", HttpStatusCode.NotFound)]
    public async Task ApiDocumentation_ByEnvironment_IsOnlyAvailableInDevelopment(
        string environment, string url, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));

        var response = await factory.CreateClient(new WebApplicationFactoryClientOptions()).GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
    }

    private static Task<HttpResponseMessage> LoginAsync(WebApplicationFactory<Program> factory) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("jane@example.com", "Secret@123"));

    private WebApplicationFactory<Program> CreateFactoryThatThrows(Exception exception, ILoggerProvider logs)
    {
        var authService = Substitute.For<IAuthService>();
        authService.LoginAsync(Arg.Any<LoginRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);

        return _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton(authService));
            services.AddSingleton(logs);
        }));
    }
}
