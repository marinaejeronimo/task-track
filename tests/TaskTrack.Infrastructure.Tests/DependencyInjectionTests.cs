using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;
using TaskTrack.Infrastructure.Security;

namespace TaskTrack.Infrastructure.Tests;

public class DependencyInjectionTests
{
    private const string Key = "unit-test-signing-key-with-32-bytes-or-more";

    [Theory]
    [InlineData(typeof(IUserRepository))]
    [InlineData(typeof(ITaskRepository))]
    [InlineData(typeof(IPasswordHasher))]
    [InlineData(typeof(ITokenService))]
    [InlineData(typeof(IDatabaseInitializer))]
    public void AddInfrastructure_ValidConfiguration_ResolvesService(Type serviceType)
    {
        using var provider = BuildProvider(Key);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService(serviceType));
    }

    [Theory]
    [InlineData("")]
    [InlineData("shorter-than-32-bytes")]
    public void AddInfrastructure_MissingOrShortJwtKey_FailsOptionsValidation(string key)
    {
        using var provider = BuildProvider(key);

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<JwtOptions>>().Value);
    }

    [Fact]
    public async Task AddJwtAuthentication_TokenFromTokenService_IsAcceptedWithSubClaim()
    {
        using var provider = BuildProvider(Key);
        var user = CreateUser();

        var result = await ValidateAsync(provider, CreateToken(provider, user));

        Assert.True(result.IsValid);
        Assert.Equal(user.Id.ToString(), result.ClaimsIdentity.FindFirst("sub")?.Value);
    }

    [Fact]
    public async Task AddJwtAuthentication_TokenSignedWithAnotherKey_IsRejected()
    {
        using var provider = BuildProvider(Key);
        using var other = BuildProvider("another-signing-key-with-32-bytes-or-more");

        var result = await ValidateAsync(provider, CreateToken(other, CreateUser()));

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task AddJwtAuthentication_ExpiredToken_IsRejected()
    {
        using var provider = BuildProvider(Key);
        using var past = BuildProvider(
            Key, new FakeTimeProvider(new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        var result = await ValidateAsync(provider, CreateToken(past, CreateUser()));

        Assert.False(result.IsValid);
        Assert.IsType<SecurityTokenExpiredException>(result.Exception);
    }

    private static User CreateUser() => User.Create("jane@example.com", "Jane Doe", "hash").Value;

    private static string CreateToken(IServiceProvider provider, User user) =>
        provider.GetRequiredService<ITokenService>().CreateToken(user).Token;

    private static Task<TokenValidationResult> ValidateAsync(IServiceProvider provider, string token)
    {
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        return new JsonWebTokenHandler { MapInboundClaims = options.MapInboundClaims }
            .ValidateTokenAsync(token, options.TokenValidationParameters);
    }

    private static ServiceProvider BuildProvider(string jwtKey, TimeProvider? timeProvider = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TaskTrack"] = "Server=db.local;Database=TaskTrack;Integrated Security=true",
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:Key"] = jwtKey,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddInfrastructure(configuration);
        services.AddJwtAuthentication(configuration);
        if (timeProvider is not null)
        {
            services.Replace(ServiceDescriptor.Singleton(timeProvider));
        }

        return services.BuildServiceProvider(validateScopes: true);
    }
}
