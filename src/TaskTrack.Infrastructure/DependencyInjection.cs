using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskTrack.Application.Abstractions;
using TaskTrack.Domain.Entities;
using TaskTrack.Infrastructure.Persistence;
using TaskTrack.Infrastructure.Security;

namespace TaskTrack.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton(_ => new SqlConnectionFactory(configuration));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITaskRepository, TaskRepository>();
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();

        // Singleton, so the dummy hash is computed only once.
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();

        services.AddJwtOptions(configuration);
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }

    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddJwtOptions(configuration);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) => ConfigureBearer(bearer, jwt.Value));
        services.AddAuthorization();

        return services;
    }

    /// <summary>Creates the schema and the demo data when the application starts.</summary>
    public static IServiceCollection AddDatabaseInitialization(this IServiceCollection services) =>
        services.AddHostedService<DatabaseInitializerHostedService>();

    private static void AddJwtOptions(this IServiceCollection services, IConfiguration configuration) =>
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => options.IsValid(),
                $"'{JwtOptions.SectionName}' needs an Issuer, an Audience, a Key of at least "
                + $"{JwtOptions.KeyMinBytes} bytes and a positive ExpirationMinutes.")
            .ValidateOnStart();

    private static void ConfigureBearer(JwtBearerOptions bearer, JwtOptions jwt)
    {
        // Keep the original claim names, so the user id is read from "sub".
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.CreateSigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
        };
        bearer.Events = new JwtBearerEvents { OnTokenValidated = RejectTokenWithoutUserIdAsync };
    }

    // Endpoints that require authentication can then rely on the user id being there.
    private static Task RejectTokenWithoutUserIdAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out _))
        {
            context.Fail("The token has no valid user id.");
        }

        return Task.CompletedTask;
    }
}
