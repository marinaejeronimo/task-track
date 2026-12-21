using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using TaskTrack.Application.Auth;
using TaskTrack.Tests.Shared;

namespace TaskTrack.Identity.Api.Tests.Endpoints;

public sealed class AuthEndpointsTests : IDisposable
{
    private const string RegisterUrl = "/api/auth/register";
    private const string LoginUrl = "/api/auth/login";
    private const string MeUrl = "/api/auth/me";
    private const string Password = "Secret@123";

    private readonly IdentityApiFactory _factory = new();
    private readonly HttpClient _client;

    public AuthEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Register_NewEmail_Returns201WithUserAndNoPassword()
    {
        var response = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        var user = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(user);
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("jane@example.com", user.Email);
        Assert.Equal("Jane Doe", user.Name);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409Problem()
    {
        await RegisterAsync();

        var response = await RegisterAsync(email: "JANE@example.com");

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("User.EmailAlreadyRegistered", problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("jane@example.com", "1234567", "User.PasswordTooShort")]
    [InlineData("not-an-email", Password, "User.InvalidEmail")]
    public async Task Register_InvalidValue_Returns400ProblemWithCode(string email, string password, string code)
    {
        var response = await RegisterAsync(email, password);

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(RegisterUrl, "{}")]
    [InlineData(RegisterUrl, "{ not json")]
    [InlineData(LoginUrl, "{}")]
    [InlineData(LoginUrl, "{\"email\":\"jane@example.com\"}")]
    [InlineData(LoginUrl, "{\"email\":\"\",\"password\":\"\"}")]
    public async Task Post_MissingFieldsOrInvalidJson_Returns400Problem(string url, string json)
    {
        var response = await _client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_CorrectCredentials_Returns200WithTokenAndExpiry()
    {
        await RegisterAsync();

        var response = await LoginAsync("jane@example.com", Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.NotEmpty(auth.Token);
        Assert.True(auth.ExpiresAt > DateTimeOffset.UnixEpoch);
    }

    [Fact]
    public async Task Login_UnknownEmailOrWrongPassword_Returns401WithSameProblem()
    {
        await RegisterAsync();

        var unknownEmail = await ProblemAssert.IsProblemAsync(
            await LoginAsync("unknown@example.com", Password), HttpStatusCode.Unauthorized);
        var wrongPassword = await ProblemAssert.IsProblemAsync(
            await LoginAsync("jane@example.com", "wrong-password"), HttpStatusCode.Unauthorized);

        Assert.Equal("Auth.InvalidCredentials", unknownEmail.GetProperty("code").GetString());
        Assert.Equal(unknownEmail.GetProperty("detail").GetString(), wrongPassword.GetProperty("detail").GetString());
        Assert.Equal(unknownEmail.GetProperty("code").GetString(), wrongPassword.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401Problem()
    {
        await ProblemAssert.IsProblemAsync(await _client.GetAsync(MeUrl), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_InvalidToken_Returns401Problem()
    {
        await ProblemAssert.IsProblemAsync(await GetMeAsync("not.a.token"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_TokenFromLogin_Returns200WithCurrentUser()
    {
        var registered = await (await RegisterAsync()).Content.ReadFromJsonAsync<UserResponse>();

        var response = await GetMeAsync(await GetTokenAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(registered, await response.Content.ReadFromJsonAsync<UserResponse>());
    }

    [Fact]
    public async Task Me_UserNoLongerExists_Returns401Problem()
    {
        await RegisterAsync();
        var token = await GetTokenAsync();
        _factory.Users.Clear();

        await ProblemAssert.IsProblemAsync(await GetMeAsync(token), HttpStatusCode.Unauthorized);
    }

    private Task<HttpResponseMessage> RegisterAsync(string email = "jane@example.com", string password = Password) =>
        _client.PostAsJsonAsync(RegisterUrl, new RegisterRequest(email, "Jane Doe", password));

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync(LoginUrl, new LoginRequest(email, password));

    private async Task<string> GetTokenAsync()
    {
        var response = await LoginAsync("jane@example.com", Password);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!.Token;
    }

    private async Task<HttpResponseMessage> GetMeAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request);
    }
}
