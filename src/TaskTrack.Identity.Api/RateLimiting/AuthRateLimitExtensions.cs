using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace TaskTrack.Identity.Api.RateLimiting;

public static class AuthRateLimitExtensions
{
    public const string PolicyName = "auth";

    /// <summary>Limits how many login and register attempts, together, each client address can make.</summary>
    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthRateLimitOptions>()
            .Bind(configuration.GetSection(AuthRateLimitOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.Configure<RateLimiterOptions>(options => options.AddPolicy(PolicyName, CreatePartition));

        return services;
    }

    // Uses the connection address, not X-Forwarded-For, which the client can forge. Behind a proxy,
    // configure the forwarded headers middleware with the known proxies.
    private static RateLimitPartition<string> CreatePartition(HttpContext context)
    {
        var limit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value;

        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit.PermitLimit,
                Window = TimeSpan.FromSeconds(limit.WindowSeconds),
            });
    }
}
