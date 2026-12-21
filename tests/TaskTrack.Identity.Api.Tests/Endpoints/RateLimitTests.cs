using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using TaskTrack.Application.Auth;
using TaskTrack.Tests.Shared;

namespace TaskTrack.Identity.Api.Tests.Endpoints;

public sealed class RateLimitTests : IDisposable
{
    private const string LoginUrl = "/api/auth/login";
    private const string RegisterUrl = "/api/auth/register";
    private const string PermitLimitSetting = "RateLimiting:Auth:PermitLimit";
    private const string WindowSetting = "RateLimiting:Auth:WindowSeconds";
    private const int PermitLimit = 3;
    private const string ClientIp = "203.0.113.10";
    private const string OtherClientIp = "203.0.113.20";

    private readonly IdentityApiFactory _identityApi = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public RateLimitTests()
    {
        _factory = _identityApi.WithWebHostBuilder(builder => builder
            .UseSetting(PermitLimitSetting, PermitLimit.ToString())
            .UseSetting(WindowSetting, "60")
            .ConfigureTestServices(services => services.AddTransient<IStartupFilter, ClientIpStartupFilter>()));
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _identityApi.Dispose();
    }

    [Fact]
    public async Task Login_AttemptsOverTheLimit_Returns429ProblemEvenWithCorrectPassword()
    {
        await RegisterAsync("jane@example.com", OtherClientIp);
        for (var attempt = 0; attempt < PermitLimit; attempt++)
        {
            var allowed = await LoginAsync("wrong-password", ClientIp);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var response = await LoginAsync("Secret@123", ClientIp);

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.TooManyRequests);
        Assert.InRange(response.Headers.RetryAfter?.Delta ?? TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task Register_AttemptsOverTheLimit_Returns429ProblemAndDoesNotRegister()
    {
        for (var attempt = 0; attempt < PermitLimit; attempt++)
        {
            var allowed = await RegisterAsync($"user{attempt}@example.com", ClientIp);
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        }

        var response = await RegisterAsync("one-too-many@example.com", ClientIp);

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.TooManyRequests);
        Assert.Null(await _identityApi.Users.GetByEmailAsync("one-too-many@example.com", CancellationToken.None));
    }

    [Fact]
    public async Task Login_AnotherClientOverTheLimit_IsStillAllowed()
    {
        await ExhaustLimitAsync(ClientIp);

        var response = await LoginAsync("wrong-password", OtherClientIp);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // The header is set by the client, so trusting it would let an attacker look like many clients.
    [Fact]
    public async Task Login_OverTheLimitWithForgedForwardedFor_Returns429Problem()
    {
        await ExhaustLimitAsync(ClientIp);

        var response = await LoginAsync("wrong-password", ClientIp, ("X-Forwarded-For", "198.51.100.7"));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.TooManyRequests);
    }

    // Without the CORS header the browser would hide the 429 from the frontend.
    [Fact]
    public async Task Login_OverTheLimitFromFrontend_Returns429WithCorsHeader()
    {
        await ExhaustLimitAsync(ClientIp);

        var response = await LoginAsync("wrong-password", ClientIp, ("Origin", "http://localhost:4200"));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(
            "http://localhost:4200", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Theory]
    [InlineData("/api/health", HttpStatusCode.OK)]
    [InlineData("/api/auth/me", HttpStatusCode.Unauthorized)]
    public async Task OtherEndpoints_ClientOverTheLimit_AreNotLimited(string url, HttpStatusCode expected)
    {
        await ExhaustLimitAsync(ClientIp);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(ClientIpStartupFilter.HeaderName, ClientIp);
        var response = await _client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(PermitLimitSetting)]
    [InlineData(WindowSetting)]
    public async Task Startup_LimitIsNotPositive_FailsWithoutTouchingTheDatabase(string setting)
    {
        using var identityApi = new IdentityApiFactory();
        using var factory = identityApi.WithWebHostBuilder(builder => builder.UseSetting(setting, "0"));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        await identityApi.DatabaseInitializer.DidNotReceive().InitializeAsync(Arg.Any<CancellationToken>());
    }

    private async Task ExhaustLimitAsync(string clientIp)
    {
        for (var attempt = 0; attempt < PermitLimit; attempt++)
        {
            await LoginAsync("wrong-password", clientIp);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync("wrong-password", clientIp)).StatusCode);
    }

    private Task<HttpResponseMessage> LoginAsync(
        string password, string clientIp, params (string Name, string Value)[] headers) =>
        PostAsync(LoginUrl, new LoginRequest("jane@example.com", password), clientIp, headers);

    private Task<HttpResponseMessage> RegisterAsync(string email, string clientIp) =>
        PostAsync(RegisterUrl, new RegisterRequest(email, "Jane Doe", "Secret@123"), clientIp);

    private async Task<HttpResponseMessage> PostAsync<T>(
        string url, T body, string clientIp, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(ClientIpStartupFilter.HeaderName, clientIp);
        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }

        return await _client.SendAsync(request);
    }
}
